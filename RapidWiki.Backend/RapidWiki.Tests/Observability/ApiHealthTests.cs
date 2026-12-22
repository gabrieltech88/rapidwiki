using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RapidWiki.Api.Controllers;
using RapidWiki.Api.Logging;
using RapidWiki.Api.Observability;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Tests.Observability;

public sealed class ApiHealthTests
{
    [Fact]
    public void RollingWindowsAggregateCountsLatenciesAndSamples()
    {
        var clock = new ManualClock();
        var metrics = new ApiHealthMetrics(clock);
        metrics.RecordRequest("GET", "items/{id}", 500, 500);
        metrics.RecordProcess(null, 100, false);
        clock.Advance(TimeSpan.FromHours(1));
        for (var index = 0; index < 19; index++)
            metrics.RecordRequest("GET", "items/{id}", 200, 20);

        metrics.RecordRequest("GET", "items/{id}", 404, 100);
        metrics.RecordRequest("GET", "hub", 101, null);
        metrics.RecordProcess(20, 140, true);
        metrics.RecordProcess(40, 160, false);

        var hour = metrics.Read(1);
        var day = metrics.Read(24);
        var items = Assert.Single(hour.Endpoints, item => item.Route == "items/{id}");
        Assert.Equal(21, hour.Traffic.Requests);
        Assert.Equal(22, day.Traffic.Requests);
        Assert.Equal(980d / 21, day.Traffic.AverageMs);
        Assert.Equal(24, items.Summary.AverageMs);
        Assert.Equal(20, hour.Traffic.P95Ms);
        Assert.Equal(100, day.Traffic.P95Ms);
        Assert.Equal(1, hour.Traffic.ClientErrors);
        Assert.Equal(0, hour.Traffic.ServerErrors);
        Assert.Equal(1, day.Traffic.ServerErrors);
        Assert.Equal(5, items.Summary.ClientErrorRate);
        Assert.Equal(19, items.StatusCodes[200]);
        Assert.Equal(1, items.StatusCodes[404]);
        Assert.Equal(40, day.Process.CpuPercent);
        Assert.Equal(30, day.Process.AverageCpuPercent);
        Assert.Equal(150, hour.Process.AverageMemoryMiB);
        Assert.Equal(400d / 3, day.Process.AverageMemoryMiB);
        Assert.False(day.Process.MySqlAvailable);
        Assert.Equal(3600, day.UptimeSeconds);
        Assert.Equal(12, hour.History.Length);
        Assert.Equal(hour.Traffic.Requests, hour.History.Sum(point => point.Requests));

        clock.Advance(TimeSpan.FromHours(23));
        Assert.Equal(21, metrics.Read(24).Traffic.Requests);
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Empty(metrics.Read(24).Endpoints);
        Assert.Empty(new ApiHealthMetrics(clock).Read(24).Endpoints);
    }

    [Fact]
    public void HistoryCombinesHistogramsAndLeavesGapsForMissingSamples()
    {
        var clock = new ManualClock();
        var metrics = new ApiHealthMetrics(clock);
        metrics.RecordProcess(null, 100, true);
        metrics.RecordProcess(0, 140, true);
        metrics.RecordProcess(40, 180, true);
        for (var index = 0; index < 19; index++)
            metrics.RecordRequest("GET", "fast", 200, 20);

        metrics.RecordRequest("GET", "slow", 200, 400);
        metrics.RecordRequest("GET", "hub", 101, null);

        clock.Advance(TimeSpan.FromMinutes(10));
        metrics.RecordRequest("GET", "hub", 101, null);

        foreach (var hours in new[] { 1, 24 })
        {
            var history = metrics.Read(hours).History;
            Assert.Equal(3, history.Length);
            Assert.Equal(20, history[0].AverageCpuPercent);
            Assert.Equal(140, history[0].AverageMemoryMiB);
            Assert.Equal(39, history[0].AverageMs);
            Assert.Equal(20, history[0].P95Ms);
            Assert.Equal(21, history[0].Requests);
            Assert.Equal(0, history[1].Requests);
            Assert.Null(history[1].AverageCpuPercent);
            Assert.Null(history[1].AverageMemoryMiB);
            Assert.Equal(1, history[2].Requests);
            Assert.Null(history[2].AverageMs);
            Assert.Null(history[2].P95Ms);
        }
    }

    [Fact]
    public void LimitsCardinalityAndPreservesTotalsWhenOverflowing()
    {
        var clock = new ManualClock();
        var metrics = new ApiHealthMetrics(clock);
        Parallel.For(0, 200, index => metrics.RecordRequest("GET", $"test-{index}", 500, 1));
        for (var code = 400; code < 450; code++)
            metrics.RecordRequest("GET", "overflow-test", code, 1);

        var snapshot = metrics.Read(24);
        Assert.Equal(ApiHealthMetrics.MaxEndpointsPerBucket, snapshot.Endpoints.Length);
        Assert.Equal(250, snapshot.Traffic.Requests);
        Assert.Equal(50, snapshot.Traffic.ClientErrors);
        Assert.Equal(200, snapshot.Traffic.ServerErrors);
        var overflow = Assert.Single(snapshot.Endpoints, item => item.Route == "(outras rotas)");
        Assert.True(overflow.StatusCodes.Count <= ApiHealthMetrics.MaxStatusCodesPerEndpoint);
        Assert.Equal(overflow.Summary.Requests, overflow.StatusCodes.Values.Sum());

        clock.Advance(TimeSpan.FromHours(24));
        metrics.RecordRequest("GET", "new", 200, 5);
        Assert.Equal("new", Assert.Single(metrics.Read(24).Endpoints).Route);
    }

    [Fact]
    public async Task HttpPipelineEnforcesAdminAndAggregatesTemplatesWithoutSignalRTransportLatency()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(new ApiHealthMetrics(TimeProvider.System));
        builder.Services.AddControllers().AddApplicationPart(typeof(ApiHealthController).Assembly);
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("Test", null);
        builder.Services.AddAuthorization();
        builder.Services.AddSignalR();
        await using var app = builder.Build();

        app.UseMiddleware<RequestLogMiddleware>();
        app.UseExceptionHandler(handler => handler.Run(context =>
        {
            context.Response.StatusCode = 500;
            return Task.CompletedTask;
        }));
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/test/{name}", (string name) => name == "private-first" ? Results.Ok() : throw new InvalidOperationException());
        app.MapHub<TestHub>("/transport");
        app.MapControllers();

        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var panel = "/" + ApiHealthController.Path;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(panel)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Role", "Editor");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(panel)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Role");
        client.DefaultRequestHeaders.Add("X-Test-Role", "Admin");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/test/private-first")).StatusCode);
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/test/private-second?token=private")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/transport")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(panel + "?hours=2")).StatusCode);
        using var response = await client.GetAsync(panel + "?hours=24");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var content = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("private", content);
        var snapshot = await response.Content.ReadFromJsonAsync<ApiHealthSnapshot>();
        Assert.NotNull(snapshot);
        Assert.Equal(3, snapshot.Traffic.Requests);
        var route = Assert.Single(snapshot.Endpoints, endpoint => endpoint.Route == "/test/{name}");
        Assert.Equal(1, route.StatusCodes[200]);
        Assert.Equal(1, route.StatusCodes[500]);
        var hub = Assert.Single(snapshot.Endpoints, endpoint => endpoint.Route == "/transport");
        Assert.Equal(400, Assert.Single(hub.StatusCodes).Key);
        Assert.Null(hub.Summary.AverageMs);
        Assert.Null(hub.Summary.P95Ms);
    }

    [Fact]
    public async Task MySqlProbeReportsUnavailableForRejectedLocalConnection()
    {
        using var socket = new System.Net.Sockets.Socket(
            System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)socket.LocalEndPoint!).Port;
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = $"Server=127.0.0.1;Port={port};User ID=test;Connection Timeout=1"
        }).Build();

        Assert.False(await new MySqlConnectivity(config).CheckAsync(CancellationToken.None));
    }

    private sealed class TestHub : Hub;

    private sealed class TestAuthentication(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Role", out var role))
                return Task.FromResult(AuthenticateResult.NoResult());

            Claim[] claims = [new(ClaimTypes.Role, role.ToString()), new("permission", "administracao.listar-usuarios")];
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name)));
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
        private long _timestamp;
        public override DateTimeOffset GetUtcNow() => _now;
        public override long GetTimestamp() => _timestamp;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public void Advance(TimeSpan elapsed)
        {
            _now += elapsed;
            _timestamp += elapsed.Ticks;
        }
    }
}
