using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RapidWiki.Api.Logging;
using RapidWiki.Api.Observability;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Json;
using Serilog.Parsing;

namespace RapidWiki.Tests.Logging;

public sealed class ApplicationLogTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("rapidwiki-log-tests-");

    [Fact]
    public async Task PipelineAndWorkersWriteStructuredEventsWithoutRequestDataOrExceptionMessages()
    {
        using var log = ApplicationLog.Configure(_directory.FullName).CreateLogger();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSerilog(log);
        builder.Services.AddSingleton(new ApiHealthMetrics(TimeProvider.System));
        builder.Services.AddHostedService<FailingWorker>();
        builder.Services.Configure<HostOptions>(options =>
            options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);

        await using var app = builder.Build();
        app.UseMiddleware<RequestLogMiddleware>();
        app.UseExceptionHandler(error => error.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            return Task.CompletedTask;
        }));
        app.UseRouting();

        app.MapPost("/items/{id}", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            var body = await reader.ReadToEndAsync();
            throw new InvalidOperationException(body);
        });

        await app.StartAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var request = new HttpRequestMessage(HttpMethod.Post, "/items/private-id?token=private-query")
            {
                Content = new StringContent("private-body")
            };
            request.Headers.Add("Cookie", "session=private-cookie");
            request.Headers.Add("Authorization", "Bearer private-token");

            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            using var missing = await client.GetAsync("/private-unmatched");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }

        var lines = _directory.GetFiles("*.log").SelectMany(file => File.ReadLines(file.FullName)).ToArray();
        Assert.DoesNotContain(lines, line => line.Contains("private-", StringComparison.Ordinal));
        var events = lines.Select(line => JsonSerializer.Deserialize<JsonElement>(line)).ToArray();
        var requests = events.Where(entry => entry.GetProperty("MessageTemplate").GetString()!.StartsWith("HTTP ")).ToArray();
        Assert.Equal(2, requests.Length);

        var handled = requests.Single(entry => entry.GetProperty("Properties").GetProperty("StatusCode").GetInt32() == 409)
            .GetProperty("Properties");
        Assert.Equal("POST", handled.GetProperty("Method").GetString());
        Assert.Equal("/items/{id}", handled.GetProperty("Route").GetString());
        Assert.False(string.IsNullOrWhiteSpace(handled.GetProperty("CorrelationId").GetString()));
        Assert.True(handled.GetProperty("ElapsedMs").GetDouble() >= 0);
        Assert.Equal("InvalidOperationException", handled.GetProperty("ErrorType").GetString());
        Assert.Contains(requests, entry => entry.GetProperty("Properties").GetProperty("Route").GetString() == "(sem rota)");
        Assert.Contains(events, entry => entry.GetProperty("MessageTemplate").GetString() == "Falha de entrega ({ErrorType}).");
        var failure = Assert.Single(events, entry => entry.GetProperty("MessageTemplate").GetString() == "BackgroundService failed");
        Assert.Equal("InvalidOperationException", failure.GetProperty("Properties").GetProperty("ErrorType").GetString());
    }

    [Fact]
    public void AppendsAcrossMidnightAndPreservesOldFiles()
    {
        var file = new DailyLogFile(_directory.FullName, new JsonFormatter(), TextWriter.Null, TimeProvider.System);
        var beforeMidnight = new DateTime(2026, 12, 17, 23, 59, 59, DateTimeKind.Local);
        var oldLog = Path.Combine(_directory.FullName, "rapidwiki-2025-01-01.log");
        File.WriteAllText(oldLog, "arquivo antigo");

        file.Emit(EventAt(beforeMidnight));
        file.Emit(EventAt(beforeMidnight.AddSeconds(1)));
        file.Emit(EventAt(beforeMidnight.AddSeconds(2)));

        var first = Path.Combine(_directory.FullName, "rapidwiki-2026-12-17.log");
        var second = Path.Combine(_directory.FullName, "rapidwiki-2026-12-18.log");
        Assert.Single(File.ReadLines(first));
        Assert.Equal(2, File.ReadLines(second).Count());
        Assert.Equal("arquivo antigo", File.ReadAllText(oldLog));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(second));
    }

    [Fact]
    public void ReportsWriteFailureAndResumesAfterDirectoryIsAvailable()
    {
        var directory = Path.Combine(_directory.FullName, "blocked");
        File.WriteAllText(directory, "");
        using var diagnostics = new StringWriter();
        var clock = new ManualClock();
        var entry = EventAt(new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Local));
        var file = new DailyLogFile(directory, new JsonFormatter(), diagnostics, clock);

        file.Emit(entry);
        file.Emit(entry);
        Assert.Single(diagnostics.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("falha na gravação", diagnostics.ToString());
        Assert.DoesNotContain(directory, diagnostics.ToString());

        File.Delete(directory);
        file.Emit(entry);
        Assert.False(Directory.Exists(directory));

        clock.Advance(TimeSpan.FromMinutes(1));
        file.Emit(entry);
        Assert.Single(File.ReadLines(Path.Combine(directory, "rapidwiki-2026-12-17.log")));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(directory));
    }

    public void Dispose() => _directory.Delete(recursive: true);

    private static LogEvent EventAt(DateTime localTime) =>
        new(localTime, LogEventLevel.Information, null, new MessageTemplateParser().Parse("Teste"), []);

    private sealed class ManualClock : TimeProvider
    {
        private long _timestamp;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _timestamp;
        public void Advance(TimeSpan by) => _timestamp += by.Ticks;
    }

    private sealed class FailingWorker(ILogger<FailingWorker> logger) : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.LogWarning("Falha de entrega ({ErrorType}).", nameof(InvalidOperationException));
            throw new InvalidOperationException("private-worker-error");
        }
    }
}
