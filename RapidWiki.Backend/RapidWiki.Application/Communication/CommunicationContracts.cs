namespace RapidWiki.Application.Communication;

public enum CommunicationChannel
{
    Internal,
    Email
}

public sealed record CommunicationAudience(Guid? UserId = null, Guid? DepartmentId = null,
    Guid? RoleId = null, string? RoleLevel = null);

public sealed record CommunicationResource(string Kind, Guid Id);

public sealed record CommunicationContent(string Subject, string Text);

public interface ICommunicationOutbox
{
    // Persists with the caller's unit of work.
    Guid Enqueue(CommunicationResource resource, CommunicationAudience audience,
        CommunicationContent content, params CommunicationChannel[] channels);

    void EnqueueInternal(CommunicationResource resource, CommunicationContent content, IEnumerable<Guid> recipients);
}

public interface ICommunicationResourceAccess
{
    string ResourceKind { get; }
    bool IncludeAdministrators => true;
    Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken cancellationToken);

    Task<bool> CanDeliverAsync(Guid userId, Guid resourceId, CommunicationChannel channel, CancellationToken cancellationToken) =>
        CanReadAsync(userId, resourceId, cancellationToken);

    // The SPA route for this kind, built from trusted route segments and the resource ID.
    // Used only after the current user's access to the resource is checked.
    string? GetNotificationPath(Guid resourceId) => null;

    // The SPA route to include in email for this kind, after the same access check.
    string? GetEmailPath(Guid resourceId) => null;
}

public interface ICommunicationReader
{
    Task<CommunicationContent?> ReadAsync(Guid eventId, CancellationToken cancellationToken);
}
