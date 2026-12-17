using System.Data;
using System.Text.Encodings.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.Gmuds;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Services.PasswordRecovery;

namespace RapidWiki.Infrastructure.Communication;

internal sealed class CommunicationWorker(IServiceScopeFactory scopes, ILogger<CommunicationWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<CommunicationProcessor>();
                var expanded = await processor.ExpandAsync(stoppingToken);
                var delivered = await processor.DeliverAsync(stoppingToken);
                if (expanded || delivered)
                    continue;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Provider exceptions may contain recipient addresses or connection details.
                logger.LogError("Falha no processamento da outbox ({ErrorType}).", exception.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }
}

internal sealed class CommunicationProcessor(RapidWikiDbContext db, CommunicationStore store,
    IEmailService email, ILogger<CommunicationProcessor> logger, IOptions<PasswordRecoveryOptions> frontend,
    INotificationSignal? signal = null)
{
    public async Task<bool> ExpandAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var now = DateTime.UtcNow;
        var rows = await db.Set<OutboxEvent>().FromSqlInterpolated($"""
            SELECT * FROM CommunicationOutbox
            WHERE Expanded = FALSE AND (Cancelled = FALSE OR ResourceKind = {GmudCommunication.ValidationKind})
              AND (AvailableAt IS NULL OR AvailableAt <= {now})
              AND (ExpiresAt IS NULL OR ExpiresAt > {now})
            ORDER BY CreatedAt, Id LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);

        if (rows.SingleOrDefault() is not { } item)
            return false;

        if (item.Internal)
            await AddDeliveriesAsync(item, CommunicationChannel.Internal, ct);
        if (item.Email)
            await AddDeliveriesAsync(item, CommunicationChannel.Email, ct);

        item.Expanded = true;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private async Task AddDeliveriesAsync(OutboxEvent item, CommunicationChannel channel, CancellationToken ct)
    {
        var recipients = await store.Recipients(store.Events(item.Id), channel)
            .Select(recipient => recipient.Id).ToListAsync(ct);

        foreach (var userId in recipients)
        {
            db.Set<CommunicationDelivery>().Add(new CommunicationDelivery
            {
                EventId = item.Id,
                UserId = userId,
                Channel = channel,
                NextAttemptAt = item.CreatedAt
            });
        }
    }

    public async Task<bool> DeliverAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var now = DateTime.UtcNow;
        var rows = await db.Set<CommunicationDelivery>().FromSqlInterpolated($"""
            SELECT * FROM CommunicationDeliveries WHERE Status = {(int)DeliveryStatus.Pending} AND NextAttemptAt <= {now}
            ORDER BY NextAttemptAt, EventId, UserId, Channel LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);

        if (rows.SingleOrDefault() is not { } delivery)
            return false;

        // Serialize cancellation with delivery while allowing different recipients of the same event.
        var events = await db.Set<OutboxEvent>().FromSqlInterpolated(
            $"SELECT * FROM CommunicationOutbox WHERE Id = {delivery.EventId} FOR SHARE").AsNoTracking().ToListAsync(ct);
        var item = events.Single();
        delivery.Attempts++;
        try
        {
            delivery.Status = await DeliverAsync(item, delivery, ct);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            if (delivery.Attempts >= 8)
                delivery.Status = DeliveryStatus.Failed;

            delivery.NextAttemptAt = DateTime.UtcNow.AddMinutes(Math.Pow(2, delivery.Attempts - 1));
            logger.LogWarning(
                "Falha de entrega do evento {EventId} pelo canal {Channel}. Tentativa {Attempt}, status {Status}, erro {ErrorType}.",
                item.Id, delivery.Channel, delivery.Attempts, delivery.Status, exception.GetType().Name);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        if (signal is not null && delivery.Channel == CommunicationChannel.Internal &&
            delivery.Status == DeliveryStatus.Delivered)
        {
            try
            {
                await signal.DeliveredAsync(delivery.EventId, delivery.UserId, ct);
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Falha ao sinalizar alteração da central ({ErrorType}).", exception.GetType().Name);
            }
        }
        return true;
    }

    private async Task<DeliveryStatus> DeliverAsync(OutboxEvent item, CommunicationDelivery delivery, CancellationToken ct)
    {
        if (!await store.CanDeliverAsync(item, delivery.UserId, delivery.Channel, ct))
            return DeliveryStatus.Suppressed;

        var recipient = await store.Recipients(store.Events(item.Id), delivery.Channel, delivery.UserId).SingleOrDefaultAsync(ct);
        if (recipient is null)
            return DeliveryStatus.Suppressed;

        if (delivery.Channel == CommunicationChannel.Email)
        {
            if (!MimeKit.MailboxAddress.TryParse(recipient.Email, out var address))
                return DeliveryStatus.Suppressed;

            var text = item.Text;
            var html = "<pre>" + HtmlEncoder.Default.Encode(text) + "</pre>";
            if (store.EmailPath(item.ResourceKind, item.ResourceId) is { } path)
            {
                if (frontend.Value.FrontendUrl is not { } origin)
                    throw new InvalidOperationException("A origem pública da RapidWiki ainda não foi configurada.");

                var link = new Uri(new Uri(origin), path).AbsoluteUri;
                text += $"\n\nAcessar na RapidWiki: {link}";
                html += $"<p><a href=\"{HtmlEncoder.Default.Encode(link)}\">Acessar na RapidWiki</a></p>";
            }

            await email.SendAsync(new EmailMessage(address.Address, item.Subject, text, html), ct);
        }

        return DeliveryStatus.Delivered;
    }
}
