using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Interfaces;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Infrastructure.Communication;

internal sealed class CommunicationStore(RapidWikiDbContext db, ICurrentUser currentUser,
    IEnumerable<ICommunicationResourceAccess> policies) : ICommunicationOutbox, ICommunicationReader
{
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

    internal IQueryable<Recipient> Recipients(OutboxEvent item, Guid? recipientId = null)
    {
        var legacyRole = item.RoleLevel switch
        {
            "leitor" => "USER",
            "editor" => "EDITOR",
            "admin" => "ADMIN",
            _ => null
        };

        var eligibleRoles =
            from role in db.Roles
            where (item.RoleId == null || role.Id == item.RoleId) &&
                (item.RoleLevel == null ||
                    db.RoleClaims.Any(claim => claim.RoleId == role.Id &&
                        EF.Functions.Collate(claim.ClaimType!, "utf8mb4_bin") == RoleLevelClaim &&
                        EF.Functions.Collate(claim.ClaimValue!, "utf8mb4_bin") == item.RoleLevel) ||
                    (legacyRole != null && role.NormalizedName == legacyRole &&
                        !db.RoleClaims.Any(claim => claim.RoleId == role.Id &&
                            EF.Functions.Collate(claim.ClaimType!, "utf8mb4_bin") == RoleLevelClaim)))
            select role.Id;

        return from user in db.Usuarios
               join account in db.Users on user.Id equals account.Id
               where account.EmailConfirmed &&
                   (recipientId == null || user.Id == recipientId) &&
                   (item.UserId == null || user.Id == item.UserId) &&
                   (item.DepartmentId == null || user.Departamentos.Any(d => d.Id == item.DepartmentId)) &&
                   ((item.RoleId == null && item.RoleLevel == null) ||
                       db.UserRoles.Any(link => link.UserId == user.Id && eligibleRoles.Contains(link.RoleId)))
               select new Recipient(user.Id, account.Email);
    }

    internal async Task<bool> CanReadAsync(OutboxEvent item, Guid userId, CancellationToken ct)
    {
        var policy = policies.SingleOrDefault(policy => policy.ResourceKind == item.ResourceKind);
        return policy is not null && await policy.CanReadAsync(userId, item.ResourceId, ct);
    }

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

        if (item is null || !await Recipients(item, userId).AnyAsync(cancellationToken) ||
            !await CanReadAsync(item, userId, cancellationToken))
            return null;

        return new CommunicationContent(item.Subject, item.Text);
    }

    internal sealed record Recipient(Guid Id, string? Email);
}
