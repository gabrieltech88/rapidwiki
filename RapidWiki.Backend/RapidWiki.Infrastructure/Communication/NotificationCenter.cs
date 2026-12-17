using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Interfaces;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Infrastructure.Communication;

internal sealed class NotificationCenter(RapidWikiDbContext db, CommunicationStore store, ICurrentUser currentUser)
    : INotificationCenter
{
    public async Task<NotificationPage> ListAsync(int page, int size, CancellationToken ct)
    {
        var userId = currentUser.Id;
        var candidates = Candidates(userId);
        var resourceAccess = new Dictionary<(string Kind, Guid ResourceId), bool>();

        async Task<bool> IsAllowedAsync(string kind, Guid resourceId)
        {
            var resource = (kind, resourceId);
            if (!resourceAccess.TryGetValue(resource, out var allowed))
            {
                allowed = await store.CanReadAsync(kind, resourceId, userId, ct);
                resourceAccess.Add(resource, allowed);
            }

            return allowed;
        }

        var unreadByResource = await candidates.Where(row => row.ReadAt == null)
            // Match resource kinds exactly, as CommunicationStore does in .NET.
            .GroupBy(row => new { Kind = EF.Functions.Collate(row.Kind, "utf8mb4_0900_bin"), row.ResourceId })
            .Select(group => new { group.Key.Kind, group.Key.ResourceId, Count = group.Count() })
            .ToListAsync(ct);
        var unread = 0;
        foreach (var resource in unreadByResource)
        {
            if (await IsAllowedAsync(resource.Kind, resource.ResourceId))
                unread += resource.Count;
        }

        if (size == 0)
            return new([], unread, false);

        var skip = ((long)page - 1) * size;
        var pageRows = new List<Candidate>(size);
        var sorted = candidates.OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id);
        Candidate? cursor = null;
        var hasNext = false;
        // Policies can query the same DbContext. Finish each batch before invoking them.
        const int batchSize = 64;
        while (!hasNext)
        {
            var batch = await (cursor is null ? sorted : sorted.Where(row =>
                    row.CreatedAt < cursor.CreatedAt ||
                    (row.CreatedAt == cursor.CreatedAt && row.Id.CompareTo(cursor.Id) < 0)))
                .Take(batchSize).ToListAsync(ct);
            foreach (var row in batch)
            {
                if (!await IsAllowedAsync(row.Kind, row.ResourceId))
                    continue;

                if (skip > 0)
                {
                    skip--;
                    continue;
                }

                if (pageRows.Count == size)
                {
                    hasNext = true;
                    break;
                }

                pageRows.Add(row);
            }

            if (batch.Count < batchSize)
                break;

            cursor = batch[^1];
        }

        if (pageRows.Count == 0)
            return new([], unread, false);

        // Load content only for resources authorized on this page.
        var ids = pageRows.Select(row => row.Id).ToArray();
        var contents = await db.Set<OutboxEvent>().Where(item => ids.Contains(item.Id))
            .Select(item => new { item.Id, item.Subject, Preview = item.Text.Substring(0, 240) })
            .ToDictionaryAsync(item => item.Id, ct);
        var items = pageRows.Where(row => contents.ContainsKey(row.Id)).Select(row => new NotificationItem(
            row.Id, DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc), contents[row.Id].Subject,
            contents[row.Id].Preview, row.ReadAt is not null, store.NotificationPath(row.Kind, row.ResourceId) is not null))
            .ToArray();

        return new(items, unread, hasNext);
    }

    public async Task<bool> MarkReadAsync(Guid eventId, CancellationToken ct)
    {
        if (await FindVisibleAsync(eventId, currentUser.Id, ct) is null)
            return false;

        await MarkReadAsync(Deliveries(currentUser.Id).Where(row => row.EventId == eventId), DateTime.UtcNow, ct);
        return true;
    }

    public async Task MarkAllReadAsync(CancellationToken ct)
    {
        var candidates = await Candidates(currentUser.Id).Where(row => row.ReadAt == null).ToListAsync(ct);
        var ids = new List<Guid>();
        foreach (var row in candidates)
        {
            if (await CanReadAsync(row, currentUser.Id, ct))
                ids.Add(row.Id);
        }

        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var batch in ids.Chunk(500))
            await MarkReadAsync(Deliveries(currentUser.Id).Where(row => batch.Contains(row.EventId)), now, ct);
        await transaction.CommitAsync(ct);
    }

    public async Task<NotificationOpenResult?> OpenAsync(Guid eventId, CancellationToken ct)
    {
        var row = await FindVisibleAsync(eventId, currentUser.Id, ct);
        if (row is null || store.NotificationPath(row.Kind, row.ResourceId) is not { } path)
            return null;

        await MarkReadAsync(Deliveries(currentUser.Id).Where(row => row.EventId == eventId), DateTime.UtcNow, ct);
        return new(path);
    }

    public async Task<bool> IsVisibleAsync(Guid eventId, Guid userId, CancellationToken ct) =>
        await FindVisibleAsync(eventId, userId, ct) is not null;

    private async Task<Candidate?> FindVisibleAsync(Guid eventId, Guid userId, CancellationToken ct)
    {
        var row = await Candidates(userId).SingleOrDefaultAsync(candidate => candidate.Id == eventId, ct);
        return row is not null && await CanReadAsync(row, userId, ct) ? row : null;
    }

    private Task<bool> CanReadAsync(Candidate row, Guid userId, CancellationToken ct) =>
        store.CanReadAsync(row.Kind, row.ResourceId, userId, ct);

    private IQueryable<CommunicationDelivery> Deliveries(Guid userId) =>
        db.Set<CommunicationDelivery>().Where(row => row.UserId == userId &&
            row.Channel == CommunicationChannel.Internal && row.Status == DeliveryStatus.Delivered);

    private IQueryable<Candidate> Candidates(Guid userId)
    {
        var audience = store.Recipients(db.Set<OutboxEvent>(), CommunicationChannel.Internal, userId);
        return from delivery in Deliveries(userId)
               join item in db.Set<OutboxEvent>() on delivery.EventId equals item.Id
               where audience.Any(recipient => recipient.EventId == item.Id)
               select new Candidate
               {
                   Id = item.Id,
                   CreatedAt = item.CreatedAt,
                   Kind = item.ResourceKind,
                   ResourceId = item.ResourceId,
                   ReadAt = delivery.ReadAt
               };
    }

    private static Task<int> MarkReadAsync(IQueryable<CommunicationDelivery> rows, DateTime now, CancellationToken ct) =>
        rows.Where(row => row.ReadAt == null).ExecuteUpdateAsync(set => set.SetProperty(row => row.ReadAt, now), ct);

    private sealed class Candidate
    {
        public Guid Id { get; init; }
        public DateTime CreatedAt { get; init; }
        public required string Kind { get; init; }
        public Guid ResourceId { get; init; }
        public DateTime? ReadAt { get; init; }
    }
}
