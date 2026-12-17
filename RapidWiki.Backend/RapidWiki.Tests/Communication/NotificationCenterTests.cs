using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RapidWiki.Api.Authentication;
using RapidWiki.Api.Controllers;
using RapidWiki.Api.Notifications;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Services;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Communication;

public sealed class NotificationCenterTests(GmudMySqlFixture fixture) : IClassFixture<GmudMySqlFixture>
{
    private const string Route = "/app/v1/notifications";
    private const string Stamp = "notification-test-stamp";
    private static readonly CommunicationContent Content = new("Assunto sintético", new string('T', 270));

    [MySqlGmudFact]
    public async Task HistoryIsPrivatePaginatedAndRechecksAudienceAndResourceForEveryOperation()
    {
        var setup = await SeedAsync();
        await using var app = await StartAsync(setup.Policy);
        using var reader = await LoginAsync(app, setup.Reader);
        using var admin = await LoginAsync(app, setup.Admin);
        using var other = await LoginAsync(app, setup.Other);

        var allCriteria = new CommunicationAudience(setup.Reader, setup.Department.Id, setup.RoleId, "leitor");
        var earlier = await QueueAsync(app, allCriteria, channels: [CommunicationChannel.Internal, CommunicationChannel.Email]);
        var later = await QueueAsync(app, allCriteria);
        var unsafeLink = await QueueAsync(app, allCriteria, kind: "unsafe");
        var adminOnly = await QueueAsync(app, new(UserId: setup.Admin, RoleLevel: "admin"));
        var emailOnly = await QueueAsync(app, allCriteria, channels: [CommunicationChannel.Email]);
        var unknown = await QueueAsync(app, allCriteria, kind: "unknown");

        Assert.Empty((await ListAsync(reader)).Items);
        await DrainAsync(app);

        var newest = await ListAsync(reader, "?page=1&size=1");
        Assert.Equal(3, newest.UnreadCount);
        Assert.True(newest.HasNext);
        Assert.Equal(unsafeLink.Id, Assert.Single(newest.Items).Id);
        Assert.False(newest.Items[0].CanOpen);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.PutAsync($"{Route}/{unsafeLink.Id}/open", null)).StatusCode);
        var historic = await ListAsync(reader, "?page=3&size=1");
        var first = Assert.Single(historic.Items);
        Assert.Equal(earlier.Id, first.Id);
        Assert.Equal(240, first.Preview.Length);
        Assert.EndsWith("Z", first.CreatedAt.ToString("O"));
        Assert.False(historic.HasNext);
        Assert.Equal(HttpStatusCode.BadRequest, (await reader.GetAsync(Route + "?page=0&size=51")).StatusCode);

        var adminInbox = await ListAsync(admin);
        Assert.Equal([adminOnly.Id, unsafeLink.Id, later.Id, earlier.Id], adminInbox.Items.Select(item => item.Id));
        Assert.Empty((await ListAsync(other)).Items);
        await AssertInvisibleAsync(other, earlier.Id);
        await AssertInvisibleAsync(reader, emailOnly.Id);
        await AssertInvisibleAsync(admin, unknown.Id);

        using var open = await reader.PutAsync($"{Route}/{earlier.Id}/open", null);
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        Assert.Equal($"/test-resource/{earlier.Resource}", (await open.Content.ReadFromJsonAsync<NotificationOpenResult>())!.Path);
        Assert.Equal(2, (await ListAsync(reader)).UnreadCount);
        Assert.Equal(HttpStatusCode.NoContent, (await reader.PutAsync($"{Route}/{earlier.Id}/read", null)).StatusCode);
        Assert.Equal(2, (await ListAsync(reader)).UnreadCount);
        Assert.Equal(4, (await ListAsync(admin)).UnreadCount);

        setup.Policy.Hidden.TryAdd(later.Resource, 0);
        Assert.Equal([unsafeLink.Id, earlier.Id], (await ListAsync(reader)).Items.Select(item => item.Id));
        Assert.Equal(1, (await ListAsync(reader)).UnreadCount);
        await AssertInvisibleAsync(reader, later.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await reader.PutAsync(Route + "/read-all", null)).StatusCode);
        Assert.Equal(0, (await ListAsync(reader)).UnreadCount);

        await using var db = fixture.AbrirContexto();
        var deliveries = await db.Set<CommunicationDelivery>().AsNoTracking().ToListAsync();
        Assert.Single(deliveries, row => row.EventId == earlier.Id && row.UserId == setup.Reader &&
            row.Channel == CommunicationChannel.Internal && row.ReadAt is not null);
        Assert.Single(deliveries, row => row.EventId == adminOnly.Id && row.UserId == setup.Admin);
        Assert.DoesNotContain(deliveries, row => row.UserId == setup.Admin && row.Channel == CommunicationChannel.Email);
        Assert.DoesNotContain(deliveries, row => row.EventId == later.Id && row.ReadAt is not null);
        Assert.All(deliveries.Where(row => row.Channel == CommunicationChannel.Email), row => Assert.Null(row.ReadAt));

        setup.Policy.Hidden.TryRemove(later.Resource, out _);
        Assert.Equal(1, (await ListAsync(reader)).UnreadCount);
        var profile = await db.Usuarios.Include(user => user.Departamentos).SingleAsync(user => user.Id == setup.Reader);
        profile.Departamentos.Clear();
        await db.SaveChangesAsync();
        await AssertEmptyAndInvisibleAsync(reader, earlier.Id);
        Assert.Contains((await ListAsync(admin)).Items, item => item.Id == earlier.Id);

        profile.Departamentos.Add(await db.Departamentos.SingleAsync(department => department.Id == setup.Department.Id));
        await db.SaveChangesAsync();
        await db.RoleClaims.Where(claim => claim.RoleId == setup.RoleId && claim.ClaimType == Permissions.LevelClaim)
            .ExecuteUpdateAsync(update => update.SetProperty(claim => claim.ClaimValue, "editor"));
        await AssertEmptyAndInvisibleAsync(reader, earlier.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await reader.PutAsync(Route + "/read-all", null)).StatusCode);
        Assert.Null((await db.Set<CommunicationDelivery>().SingleAsync(row => row.EventId == later.Id &&
            row.UserId == setup.Reader && row.Channel == CommunicationChannel.Internal)).ReadAt);

        await db.RoleClaims.Where(claim => claim.RoleId == setup.RoleId &&
            claim.ClaimType == Permissions.Claim && claim.ClaimValue == Permissions.Comunicacao.MarcarNotificacoesLidas)
            .ExecuteDeleteAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PutAsync(Route + "/read-all", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PutAsync($"{Route}/{earlier.Id}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PutAsync($"{Route}/{earlier.Id}/open", null)).StatusCode);
    }

    [MySqlGmudFact]
    public async Task CounterAndHistoryRevalidateOnlyRelevantResourcesInALargeInbox()
    {
        var setup = await SeedAsync();
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var read = Enumerable.Range(0, 256)
            .Select(_ => new Queued(Guid.NewGuid(), Guid.NewGuid()))
            .OrderByDescending(row => row.Id).ToArray();
        var allowedUnread = Guid.NewGuid();
        var deniedUnread = Guid.NewGuid();
        setup.Policy.Hidden.TryAdd(deniedUnread, 0);

        await using (var db = fixture.AbrirContexto())
        {
            foreach (var row in read.Take(80))
                setup.Policy.Hidden.TryAdd(row.Resource, 0);
            foreach (var row in read)
                AddDelivery(db, row.Id, row.Resource, now, "test", setup.Reader, readAt: now);

            for (var i = 0; i < 3; i++)
                AddDelivery(db, Guid.NewGuid(), allowedUnread, now.AddMinutes(-1), "test", setup.Reader);
            for (var i = 0; i < 2; i++)
                AddDelivery(db, Guid.NewGuid(), deniedUnread, now.AddMinutes(-1), "test", setup.Reader);
            AddDelivery(db, Guid.NewGuid(), allowedUnread, now.AddMinutes(-1), "TEST", setup.Reader);
            AddDelivery(db, Guid.NewGuid(), allowedUnread, now.AddMinutes(-1), "test", setup.Other);
            await db.SaveChangesAsync();
        }

        await using var app = await StartAsync(setup.Policy);
        using var reader = await LoginAsync(app, setup.Reader);
        using var anonymous = Client(app, new CookieContainer());
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Route + "?size=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await reader.GetAsync(Route + "?page=2&size=0")).StatusCode);

        var badge = await ListAsync(reader, "?size=0");
        Assert.Empty(badge.Items);
        Assert.False(badge.HasNext);
        Assert.Equal(3, badge.UnreadCount);
        Assert.Equal(2, setup.Policy.Checks);

        var page = await ListAsync(reader, "?page=2&size=5");
        Assert.Equal(read.Skip(85).Take(5).Select(row => row.Id), page.Items.Select(row => row.Id));
        Assert.True(page.HasNext);
        Assert.Equal(3, page.UnreadCount);
        Assert.Equal(2 + 2 + 91, setup.Policy.Checks);

        setup.Policy.Hidden.TryAdd(allowedUnread, 0);
        Assert.Equal(0, (await ListAsync(reader, "?size=0")).UnreadCount);

        void AddDelivery(RapidWikiDbContext db, Guid eventId, Guid resourceId, DateTime date,
            string kind, Guid audience, DateTime? readAt = null)
        {
            db.Add(new OutboxEvent
            {
                Id = eventId, CreatedAt = date, Expanded = true, ResourceKind = kind,
                ResourceId = resourceId, UserId = audience, Internal = true,
                Subject = Content.Subject, Text = Content.Text
            });
            db.Add(new CommunicationDelivery
            {
                EventId = eventId, UserId = setup.Reader, Channel = CommunicationChannel.Internal,
                Status = DeliveryStatus.Delivered, NextAttemptAt = date, ReadAt = readAt
            });
        }
    }

    [MySqlGmudFact]
    public async Task HubSignalsAfterCommitAndRechecksConnectionAccessIncludingSignOutAndStamp()
    {
        var setup = await SeedAsync();
        await using var app = await StartAsync(setup.Policy);
        using var anonymous = Client(app, new CookieContainer());
        using var unauthenticated = await anonymous.PostAsync(NotificationHub.Path + "/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Route)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsync(Route + "/read-all", null)).StatusCode);

        var cookies = new CookieContainer();
        using var client = await LoginAsync(app, setup.Reader, cookies);
        var home = new Uri(app.Urls.Single());
        var originalCookie = Assert.Single(cookies.GetCookies(home).Cast<Cookie>());
        var copy = new CookieContainer();
        copy.Add(home, new Cookie(originalCookie.Name, originalCookie.Value));
        using var copiedClient = Client(app, copy);

        await using (var connected = await ConnectAsync(app, cookies, setup.Reader))
        {
            var offline = await QueueAsync(app, new(UserId: setup.Reader));
            await DrainAsync(app);
            await connected.ExpectChangedAsync();
            Assert.Contains((await ListAsync(client)).Items, item => item.Id == offline.Id);
        }

        var missed = await QueueAsync(app, new(UserId: setup.Reader));
        await DrainAsync(app);
        await using var reconnected = await ConnectAsync(app, cookies, setup.Reader);
        Assert.Contains((await ListAsync(client)).Items, item => item.Id == missed.Id);

        var targeted = await QueueAsync(app, new(UserId: setup.Reader, DepartmentId: setup.Department.Id));
        await DrainAsync(app);
        await reconnected.ExpectChangedAsync();

        // Put the resource back out of scope after it has been persisted as Delivered.
        setup.Policy.Hidden.TryAdd(targeted.Resource, 0);
        await SignalAsync(app, targeted, setup.Reader);
        await reconnected.ExpectQuietAsync();
        setup.Policy.Hidden.TryRemove(targeted.Resource, out _);

        await using var db = fixture.AbrirContexto();
        var profile = await db.Usuarios.Include(user => user.Departamentos).SingleAsync(user => user.Id == setup.Reader);
        profile.Departamentos.Clear();
        await db.SaveChangesAsync();
        await SignalAsync(app, targeted, setup.Reader);
        await reconnected.ExpectQuietAsync();

        await db.RoleClaims.Where(claim => claim.RoleId == setup.RoleId &&
            claim.ClaimType == Permissions.Claim && claim.ClaimValue == Permissions.Comunicacao.ReceberNotificacoes)
            .ExecuteDeleteAsync();
        await SignalAsync(app, missed, setup.Reader);
        await reconnected.ExpectQuietAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(NotificationHub.Path + "/negotiate", null)).StatusCode);
        Assert.Contains((await ListAsync(client)).Items, item => item.Id == missed.Id);

        AddPermission(db, setup.RoleId, Permissions.Comunicacao.ReceberNotificacoes);
        await db.SaveChangesAsync();
        await db.RoleClaims.Where(claim => claim.RoleId == setup.RoleId && claim.ClaimType == Permissions.Claim &&
            claim.ClaimValue == Permissions.Comunicacao.ConsultarNotificacoes).ExecuteDeleteAsync();
        await SignalAsync(app, missed, setup.Reader);
        await reconnected.ExpectQuietAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Route)).StatusCode);
        AddPermission(db, setup.RoleId, Permissions.Comunicacao.ConsultarNotificacoes);
        await db.SaveChangesAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/test/logout", null)).StatusCode);
        await SignalAsync(app, missed, setup.Reader);
        await reconnected.ExpectQuietAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await copiedClient.GetAsync(Route)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await copiedClient.PutAsync(Route + "/read-all", null)).StatusCode);

        var secondCookies = LegacyCookie(app, setup.Reader);
        using var second = Client(app, secondCookies);
        using var upgraded = await second.GetAsync(Route);
        Assert.Equal(HttpStatusCode.OK, upgraded.StatusCode);
        Assert.True(upgraded.Headers.Contains("Set-Cookie"));
        Assert.True(upgraded.Headers.CacheControl?.NoStore);
        using var background = await second.GetAsync(Route);
        Assert.Equal(HttpStatusCode.OK, background.StatusCode);
        Assert.False(background.Headers.Contains("Set-Cookie"));
        await using var secondConnection = await ConnectAsync(app, secondCookies, setup.Reader);
        await SignalAsync(app, missed, setup.Reader);
        await secondConnection.ExpectChangedAsync();
        await reconnected.ExpectQuietAsync();

        await db.Users.Where(user => user.Id == setup.Reader)
            .ExecuteUpdateAsync(update => update.SetProperty(user => user.SecurityStamp, "changed"));
        await SignalAsync(app, missed, setup.Reader);
        await secondConnection.ExpectQuietAsync();
        using var stale = await second.PostAsync(NotificationHub.Path + "/negotiate", null)
            .WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync(Route)).StatusCode);
    }

    private static async Task AssertInvisibleAsync(HttpClient client, Guid id)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsync($"{Route}/{id}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsync($"{Route}/{id}/open", null)).StatusCode);
    }

    private static async Task AssertEmptyAndInvisibleAsync(HttpClient client, Guid id)
    {
        var preview = await ListAsync(client, "?page=1&size=5");
        Assert.Empty(preview.Items);
        Assert.Equal(0, preview.UnreadCount);
        await AssertInvisibleAsync(client, id);
    }

    private async Task<Setup> SeedAsync()
    {
        await using var db = fixture.AbrirContexto();
        var department = new Departamento($"Equipe {Guid.NewGuid():N}");
        var readerRole = new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = $"Teste {Guid.NewGuid():N}" };
        readerRole.NormalizedName = readerRole.Name!.ToUpperInvariant();
        var adminRole = await db.Roles.SingleOrDefaultAsync(role => role.NormalizedName == "ADMIN");
        if (adminRole is null)
        {
            adminRole = new IdentityRole<Guid>("Admin") { Id = Guid.NewGuid(), NormalizedName = "ADMIN" };
            db.Add(adminRole);
            foreach (var permission in Permissions.Padrao("admin"))
                AddPermission(db, adminRole.Id, permission);
        }

        db.AddRange(department, readerRole, new IdentityRoleClaim<Guid>
        {
            RoleId = readerRole.Id, ClaimType = Permissions.LevelClaim, ClaimValue = "leitor"
        });
        foreach (var permission in Permissions.Padrao("leitor"))
            AddPermission(db, readerRole.Id, permission);
        var reader = AddUser(db, readerRole.Id, department);
        var other = AddUser(db, readerRole.Id, null);
        var admin = AddUser(db, adminRole.Id, null);
        await db.SaveChangesAsync();
        return new(reader, other, admin, readerRole.Id, department, new("test"));
    }

    private static void AddPermission(RapidWikiDbContext db, Guid roleId, string permission) =>
        db.Add(new IdentityRoleClaim<Guid> { RoleId = roleId, ClaimType = Permissions.Claim, ClaimValue = permission });

    private static Guid AddUser(RapidWikiDbContext db, Guid roleId, Departamento? department)
    {
        var id = Guid.NewGuid();
        var email = $"{id:N}@example.test";
        var profile = new Usuario(id, "Conta de teste");
        if (department is not null)
            profile.Departamentos.Add(department);
        db.AddRange(profile, new IdentityUser<Guid>
        {
            Id = id, EmailConfirmed = true, SecurityStamp = Stamp, Email = email, UserName = email
        }, new IdentityUserRole<Guid> { RoleId = roleId, UserId = id });
        return id;
    }

    private async Task<WebApplication> StartAsync(ResourcePolicy policy)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole().SetMinimumLevel(LogLevel.Warning);
        builder.Services.AddControllers().AddApplicationPart(typeof(NotificationsController).Assembly);
        builder.Services.AddDbContext<RapidWikiDbContext>(fixture.Configurar);
        builder.Services.AddIdentity<IdentityUser<Guid>, IdentityRole<Guid>>()
            .AddEntityFrameworkStores<RapidWikiDbContext>();
        builder.Services.AddRoleAccess();
        builder.Services.AddPermissionPolicies();
        builder.Services.AddSignalR();
        builder.Services.AddCommunication();
        builder.Services.AddScoped<IEmailService, TestEmail>();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddSingleton<ICommunicationResourceAccess>(policy);
        builder.Services.AddSingleton<ICommunicationResourceAccess>(new ResourcePolicy("unsafe"));
        NotificationSession.Register(builder.Services);
        // Control expansion and delivery in the tests, using the production processor and sender.
        var worker = builder.Services.Single(service => service.ImplementationType == typeof(CommunicationWorker));
        builder.Services.Remove(worker);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapHub<NotificationHub>(NotificationHub.Path, options => options.CloseOnAuthenticationExpiration = true);
        app.MapPost("/test/session/{id:guid}", async (Guid id, HttpContext http) =>
        {
            await http.SignInAsync(IdentityConstants.ApplicationScheme, Principal(id));
            return Results.NoContent();
        });
        app.MapPost("/test/logout", async (SignInManager<IdentityUser<Guid>> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization(Permissions.Sessao.Sair);
        await app.StartAsync();
        return app;
    }

    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(
    [
        new(ClaimTypes.NameIdentifier, id.ToString()), new("AspNet.Identity.SecurityStamp", Stamp)
    ], IdentityConstants.ApplicationScheme));

    private static CookieContainer LegacyCookie(WebApplication app, Guid id)
    {
        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var ticket = new AuthenticationTicket(Principal(id), new AuthenticationProperties
        {
            IssuedUtc = DateTimeOffset.UtcNow.AddMinutes(-5),
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(2)
        }, IdentityConstants.ApplicationScheme);
        var cookies = new CookieContainer();
        cookies.Add(new Uri(app.Urls.Single()), new Cookie(options.Cookie.Name!, options.TicketDataFormat.Protect(ticket)));
        return cookies;
    }

    private static async Task<HttpClient> LoginAsync(WebApplication app, Guid user, CookieContainer? cookies = null)
    {
        var client = Client(app, cookies ?? new CookieContainer());
        using var response = await client.PostAsync($"/test/session/{user}", null);
        response.EnsureSuccessStatusCode();
        return client;
    }

    private static HttpClient Client(WebApplication app, CookieContainer cookies) =>
        new(new HttpClientHandler { CookieContainer = cookies, AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(app.Urls.Single()),
            Timeout = TimeSpan.FromSeconds(10)
        };

    private static async Task<NotificationPage> ListAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<NotificationPage>(Route + query))!;

    private static async Task<Queued> QueueAsync(WebApplication app, CommunicationAudience audience,
        string kind = "test", CommunicationChannel[]? channels = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RapidWikiDbContext>();
        var resource = Guid.NewGuid();
        var id = scope.ServiceProvider.GetRequiredService<ICommunicationOutbox>()
            .Enqueue(new(kind, resource), audience, Content, channels ?? [CommunicationChannel.Internal]);
        await db.SaveChangesAsync();
        return new(id, resource);
    }

    private static async Task DrainAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetRequiredService<CommunicationProcessor>();
        while (await processor.ExpandAsync(default)) { }
        while (await processor.DeliverAsync(default)) { }
    }

    private static Task SignalAsync(WebApplication app, Queued notification, Guid user) =>
        app.Services.GetRequiredService<INotificationSignal>().DeliveredAsync(notification.Id, user, default);

    private static async Task<TestConnection> ConnectAsync(WebApplication app, CookieContainer cookies, Guid user)
    {
        var registered = app.Services.GetRequiredService<NotificationConnections>();
        var previous = registered.For(user).Select(entry => entry.Key).ToHashSet();
        var socket = new ClientWebSocket();
        socket.Options.Cookies = cookies;
        var address = new UriBuilder(app.Urls.Single()) { Scheme = "ws", Path = NotificationHub.Path };
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await socket.ConnectAsync(address.Uri, deadline.Token);
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"),
            WebSocketMessageType.Text, true, deadline.Token);
        var connection = new TestConnection(socket);
        Assert.Empty(await connection.Handshake.WaitAsync(deadline.Token));
        // The SignalR handshake is sent before the server runs OnConnectedAsync.
        while (!registered.For(user).Any(entry => !previous.Contains(entry.Key)))
            await Task.Delay(10, deadline.Token);
        return connection;
    }

    private sealed class TestConnection(ClientWebSocket socket) : IAsyncDisposable
    {
        private readonly System.Threading.Channels.Channel<string> _signals =
            System.Threading.Channels.Channel.CreateUnbounded<string>();
        private readonly TaskCompletionSource<string> _handshake = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Task? _receiving;
        public Task<string> Handshake
        {
            get
            {
                _receiving ??= ReceiveAsync();
                return _handshake.Task;
            }
        }

        public async Task ExpectChangedAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var json = await _signals.Reader.ReadAsync(timeout.Token);
            using var body = JsonDocument.Parse(json);
            Assert.Equal("NotificationsChanged", body.RootElement.GetProperty("target").GetString());
            Assert.Empty(body.RootElement.GetProperty("arguments").EnumerateArray());
        }

        public async Task ExpectQuietAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await _signals.Reader.ReadAsync(timeout.Token));
        }

        private async Task ReceiveAsync()
        {
            var buffer = new byte[4096];
            try
            {
                while (socket.State == WebSocketState.Open)
                {
                    using var frame = new MemoryStream();
                    ValueWebSocketReceiveResult result;
                    do
                    {
                        result = await socket.ReceiveAsync(buffer.AsMemory(), CancellationToken.None);
                        frame.Write(buffer, 0, result.Count);
                    } while (!result.EndOfMessage);
                    if (result.MessageType == WebSocketMessageType.Close)
                        break;
                    foreach (var message in Encoding.UTF8.GetString(frame.ToArray()).Split('\u001e',
                        StringSplitOptions.RemoveEmptyEntries))
                    {
                        using var body = JsonDocument.Parse(message);
                        if (!_handshake.Task.IsCompleted)
                            _handshake.TrySetResult(body.RootElement.TryGetProperty("error", out var error)
                                ? error.GetString()! : "");
                        else if (body.RootElement.TryGetProperty("target", out _))
                            await _signals.Writer.WriteAsync(message);
                    }
                }
            }
            catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
            {
                _handshake.TrySetException(exception);
            }
        }

        public async ValueTask DisposeAsync()
        {
            socket.Abort();
            if (_receiving is not null)
                await _receiving;
            socket.Dispose();
        }
    }

    private sealed record Setup(Guid Reader, Guid Other, Guid Admin, Guid RoleId, Departamento Department, ResourcePolicy Policy);
    private sealed record Queued(Guid Id, Guid Resource);

    private sealed class ResourcePolicy(string kind) : ICommunicationResourceAccess
    {
        private int _checks;
        public int Checks => Volatile.Read(ref _checks);
        public ConcurrentDictionary<Guid, byte> Hidden { get; } = new();
        public string ResourceKind => kind;
        public Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _checks);
            return Task.FromResult(!Hidden.ContainsKey(resourceId));
        }
        public string GetNotificationPath(Guid resourceId) =>
            kind == "unsafe" ? "//example.test" : $"/test-resource/{resourceId}";
    }

    private sealed class TestEmail : IEmailService
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
