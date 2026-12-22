using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.Gmuds;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Infrastructure.Communication;

internal sealed class CommunicationStore(RapidWikiDbContext db, ICurrentUser currentUser,
    IEnumerable<ICommunicationResourceAccess> policies) : ICommunicationOutbox, ICommunicationReader
{
    private readonly string[] _withoutAdminBroadcast = policies.Where(policy => !policy.IncludeAdministrators)
        .Select(policy => policy.ResourceKind).ToArray();

    internal const string RoleLevelClaim = "rapidwiki:role-level";

    public Guid Enqueue(CommunicationResource resource, CommunicationAudience audience,
        CommunicationContent content, params CommunicationChannel[] channels)
    {
        if (string.IsNullOrWhiteSpace(resource.Kind) || resource.Kind.Length > 100 || resource.Id == Guid.Empty)
            throw new ArgumentException("Informe um recurso válido.", nameof(resource));

        if (audience is { UserId: null, DepartmentId: null, RoleId: null, RoleLevel: null } ||
            audience.UserId == Guid.Empty || audience.DepartmentId == Guid.Empty || audience.RoleId == Guid.Empty ||
            audience.RoleLevel is not (null or "leitor" or "editor" or "gestor" or "admin"))
            throw new ArgumentException("Informe um público válido.", nameof(audience));

        if (string.IsNullOrWhiteSpace(content.Subject) || content.Subject.Length > 250 ||
            content.Subject.Contains('\r') || content.Subject.Contains('\n') || string.IsNullOrWhiteSpace(content.Text))
            throw new ArgumentException("Informe assunto e texto válidos.", nameof(content));

        if (channels.Length == 0 || channels.Any(channel => !Enum.IsDefined(channel)))
            throw new ArgumentException("Informe pelo menos um canal válido.", nameof(channels));

        var item = new OutboxEvent
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            ResourceKind = resource.Kind,
            ResourceId = resource.Id,
            UserId = audience.UserId,
            DepartmentId = audience.DepartmentId,
            RoleId = audience.RoleId,
            RoleLevel = audience.RoleLevel,
            Subject = content.Subject,
            Text = content.Text,
            Internal = channels.Contains(CommunicationChannel.Internal),
            Email = channels.Contains(CommunicationChannel.Email)
        };
        db.Set<OutboxEvent>().Add(item);
        return item.Id;
    }

    internal IQueryable<Recipient> Recipients(IQueryable<OutboxEvent> events, CommunicationChannel channel,
        Guid? recipientId = null)
    {
        return from item in events
               from user in db.Usuarios
               join account in db.Users on user.Id equals account.Id
               where account.EmailConfirmed && (recipientId == null || user.Id == recipientId) &&
                   ((channel == CommunicationChannel.Internal && !_withoutAdminBroadcast.Contains(item.ResourceKind) &&
                       db.UserRoles.Any(link => link.UserId == user.Id &&
                           db.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == "ADMIN"))) ||
                    (item.ExplicitAudience
                        ? item.Targets.Any(target => target.UserId == user.Id)
                        : (item.UserId == null || user.Id == item.UserId) &&
                     (item.DepartmentId == null || user.Departamentos.Any(d => d.Id == item.DepartmentId)) &&
                     ((item.RoleId == null && item.RoleLevel == null) ||
                      (from link in db.UserRoles
                       join role in db.Roles on link.RoleId equals role.Id
                       where link.UserId == user.Id && (item.RoleId == null || role.Id == item.RoleId) &&
                           (item.RoleLevel == null ||
                            db.RoleClaims.Any(claim => claim.RoleId == role.Id &&
                                EF.Functions.Collate(claim.ClaimType!, "utf8mb4_bin") == RoleLevelClaim &&
                                EF.Functions.Collate(claim.ClaimValue!, "utf8mb4_bin") == item.RoleLevel) ||
                            (((item.RoleLevel == "leitor" && role.NormalizedName == "USER") ||
                              (item.RoleLevel == "editor" && role.NormalizedName == "EDITOR") ||
                              (item.RoleLevel == "admin" && role.NormalizedName == "ADMIN")) &&
                             !db.RoleClaims.Any(claim => claim.RoleId == role.Id &&
                                 EF.Functions.Collate(claim.ClaimType!, "utf8mb4_bin") == RoleLevelClaim)))
                       select role.Id).Any())))
               select new Recipient { EventId = item.Id, Id = user.Id, Email = account.Email };
    }

    public void EnqueueInternal(CommunicationResource resource, CommunicationContent content, IEnumerable<Guid> recipients) =>
        EnqueueExplicit(db, resource, content, recipients, DateTime.UtcNow, email: false);

    internal static void EnqueueExplicit(RapidWikiDbContext db, CommunicationResource resource,
        CommunicationContent content, IEnumerable<Guid> targets, DateTime createdAt,
        DateTime? availableAt = null, DateTime? expiresAt = null, bool email = true)
    {
        db.Set<OutboxEvent>().Add(new OutboxEvent
        {
            Id = Guid.NewGuid(),
            CreatedAt = createdAt,
            AvailableAt = availableAt,
            ExpiresAt = expiresAt,
            ResourceKind = resource.Kind,
            ResourceId = resource.Id,
            Subject = content.Subject,
            Text = content.Text,
            ExplicitAudience = true,
            Internal = true,
            Email = email,
            Targets = targets.Distinct().Select(id => new CommunicationTarget { UserId = id }).ToList()
        });
    }

    internal Task<bool> CanDeliverAsync(OutboxEvent item, Guid userId, CommunicationChannel channel, CancellationToken ct) =>
        (item.Cancelled && (item.ResourceKind != GmudCommunication.ValidationKind || channel == CommunicationChannel.Email)) ||
            item.ExpiresAt <= DateTime.UtcNow
            ? Task.FromResult(false)
            : FindPolicy(item.ResourceKind)?.CanDeliverAsync(userId, item.ResourceId, channel, ct) ?? Task.FromResult(false);

    internal Task<bool> CanReadAsync(OutboxEvent item, Guid userId, CancellationToken ct) =>
        CanReadAsync(item.ResourceKind, item.ResourceId, userId, ct);

    internal Task<bool> CanReadAsync(string kind, Guid resourceId, Guid userId, CancellationToken ct) =>
        FindPolicy(kind)?.CanReadAsync(userId, resourceId, ct) ?? Task.FromResult(false);

    internal string? NotificationPath(string kind, Guid resourceId) =>
        TrustedPath(FindPolicy(kind)?.GetNotificationPath(resourceId));

    internal string? EmailPath(string kind, Guid resourceId) =>
        TrustedPath(FindPolicy(kind)?.GetEmailPath(resourceId));

    private static string? TrustedPath(string? path) =>
        path is { Length: > 1 } && path[0] == '/' && path[1] != '/' &&
            !path.Contains('\\') && !path.Any(char.IsControl) &&
            Uri.TryCreate(path, UriKind.Relative, out _) ? path : null;

    private ICommunicationResourceAccess? FindPolicy(string kind) =>
        policies.SingleOrDefault(policy => policy.ResourceKind == kind);

    internal IQueryable<OutboxEvent> Events(Guid id) => db.Set<OutboxEvent>().Where(item => item.Id == id);

    public async Task<CommunicationContent?> ReadAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var userId = currentUser.Id;
        if (userId == Guid.Empty)
            return null;

        var item = await (
            from delivery in db.Set<CommunicationDelivery>()
            join message in db.Set<OutboxEvent>() on delivery.EventId equals message.Id
            where delivery.EventId == eventId && delivery.UserId == userId &&
                delivery.Channel == CommunicationChannel.Internal && delivery.Status == DeliveryStatus.Delivered
            select message).AsNoTracking().SingleOrDefaultAsync(cancellationToken);

        if (item is null || !await Recipients(Events(eventId), CommunicationChannel.Internal, userId).AnyAsync(cancellationToken) ||
            !await CanReadAsync(item, userId, cancellationToken))
            return null;

        return new CommunicationContent(item.Subject, item.Text);
    }

    internal sealed class Recipient
    {
        public Guid EventId { get; init; }
        public Guid Id { get; init; }
        public string? Email { get; init; }
    }
}
