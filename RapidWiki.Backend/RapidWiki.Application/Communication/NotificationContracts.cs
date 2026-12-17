namespace RapidWiki.Application.Communication;

public sealed record NotificationItem(Guid Id, DateTime CreatedAt, string Subject, string Preview,
    bool IsRead, bool CanOpen);

public sealed record NotificationPage(IReadOnlyList<NotificationItem> Items, int UnreadCount, bool HasNext);

public sealed record NotificationOpenResult(string Path);

public interface INotificationCenter
{
    Task<NotificationPage> ListAsync(int page, int size, CancellationToken ct);
    Task<bool> MarkReadAsync(Guid eventId, CancellationToken ct);
    Task MarkAllReadAsync(CancellationToken ct);
    Task<NotificationOpenResult?> OpenAsync(Guid eventId, CancellationToken ct);
    Task<bool> IsVisibleAsync(Guid eventId, Guid userId, CancellationToken ct);
}

public interface INotificationSignal
{
    Task DeliveredAsync(Guid eventId, Guid userId, CancellationToken ct);
}
