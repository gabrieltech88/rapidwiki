using Microsoft.EntityFrameworkCore;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Infrastructure.Services;

public sealed class NotificationSessionRevocations(RapidWikiDbContext db)
{
    public Task<bool> ContainsAsync(Guid sessionId, CancellationToken ct) =>
        db.Set<RevokedNotificationSession>().AnyAsync(row => row.Id == sessionId, ct);

    public async Task RevokeAsync(Guid sessionId, DateTime expiresAt, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO NotificationSessionRevocations (Id, ExpiresAt) VALUES ({sessionId}, {expiresAt})
            ON DUPLICATE KEY UPDATE ExpiresAt = GREATEST(ExpiresAt, {expiresAt})
            """, ct);

        var now = DateTime.UtcNow;
        await db.Set<RevokedNotificationSession>().Where(row => row.ExpiresAt < now).ExecuteDeleteAsync(ct);
    }
}

internal sealed class RevokedNotificationSession
{
    public Guid Id { get; set; }
    public DateTime ExpiresAt { get; set; }
}
