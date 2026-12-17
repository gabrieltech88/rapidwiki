using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Infrastructure.Services;

namespace RapidWiki.Api.Notifications;

[Authorize(Permissions.Comunicacao.ReceberNotificacoes)]
[Authorize(Permissions.Comunicacao.ConsultarNotificacoes)]
public sealed class NotificationHub(IServiceProvider services) : Hub
{
    private readonly NotificationConnections _connections = services.GetRequiredService<NotificationConnections>();

    public const string Path = "/app/v1/hubs/notifications";

    public override async Task OnConnectedAsync()
    {
        var http = Context.GetHttpContext()!;
        if (!Guid.TryParse(Context.UserIdentifier, out var userId) ||
            await NotificationSession.FromHttpAsync(http) is not { } session)
        {
            Context.Abort();
            return;
        }

        _connections.Add(Context.ConnectionId, new(userId, Context.User!, session, Context.ConnectionAborted));
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _connections.Remove(Context.ConnectionId);
        return Task.CompletedTask;
    }
}

internal sealed record NotificationConnection(Guid UserId, ClaimsPrincipal Principal, NotificationSession Session,
    CancellationToken ConnectionAborted);

internal sealed class NotificationConnections
{
    private readonly ConcurrentDictionary<string, NotificationConnection> _connections = new();

    public void Add(string id, NotificationConnection connection) => _connections[id] = connection;
    public void Remove(string id) => _connections.TryRemove(id, out _);
    public IEnumerable<KeyValuePair<string, NotificationConnection>> For(Guid userId) =>
        _connections.Where(entry => entry.Value.UserId == userId && !entry.Value.ConnectionAborted.IsCancellationRequested);
}

internal sealed class NotificationSignal(IServiceScopeFactory scopes, NotificationConnections connections,
    IHubContext<NotificationHub> hub) : INotificationSignal
{
    public async Task DeliveredAsync(Guid eventId, Guid userId, CancellationToken ct)
    {
        foreach (var (connectionId, connection) in connections.For(userId))
        {
            await using var scope = scopes.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var access = services.GetRequiredService<RoleAccess>();
            if (await services.GetRequiredService<INotificationCenter>().IsVisibleAsync(eventId, userId, ct) &&
                await access.Allows(connection.Principal, Permissions.Comunicacao.ReceberNotificacoes, ct) &&
                await access.Allows(connection.Principal, Permissions.Comunicacao.ConsultarNotificacoes, ct) &&
                await connection.Session.IsCurrentAsync(services.GetRequiredService<NotificationSessionRevocations>(), ct) &&
                !connection.ConnectionAborted.IsCancellationRequested)
                await hub.Clients.Client(connectionId).SendAsync("NotificationsChanged", ct);
        }
    }
}
