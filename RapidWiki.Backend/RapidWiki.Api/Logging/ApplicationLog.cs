using Serilog;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Json;

namespace RapidWiki.Api.Logging;

internal static class ApplicationLog
{
    internal static LoggerConfiguration Configure(string? directory = null)
    {
        var formatter = new SafeJsonFormatter();
        var configuration = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .Filter.ByIncludingOnly(IsApplicationEvent)
            .WriteTo.Console(formatter);

        if (directory is not null)
            configuration.WriteTo.Sink(new DailyLogFile(directory, formatter, Console.Error, TimeProvider.System));

        return configuration;
    }

    internal static string GetDirectory(WebApplicationBuilder builder)
    {
        var directory = builder.Configuration["Logging:Directory"];
        if (string.IsNullOrWhiteSpace(directory))
            directory = builder.Environment.IsDevelopment() ? "logs" : "/var/lib/rapidwiki/logs";

        return Path.Combine(builder.Environment.ContentRootPath, directory);
    }

    private static bool IsApplicationEvent(LogEvent entry)
    {
        if (!entry.Properties.TryGetValue("SourceContext", out var source) ||
            source is not ScalarValue { Value: string category })
            return true; // Startup events from the host's Serilog logger.

        // Framework, database and transport diagnostics can contain raw request or provider data.
        return category.StartsWith("RapidWiki.", StringComparison.Ordinal) ||
            (category == "Microsoft.Hosting.Lifetime" && entry.MessageTemplate.Text is
                "Now listening on: {address}" or "Application is shutting down...") ||
            (category == "Microsoft.Extensions.Hosting.Internal.Host" &&
                entry.MessageTemplate.Text == "BackgroundService failed");
    }

    private sealed class SafeJsonFormatter : ITextFormatter
    {
        private readonly JsonFormatter _formatter = new(renderMessage: true);

        public void Format(LogEvent entry, TextWriter output)
        {
            // ASP.NET Core adds fields such as RequestPath through ambient scopes.
            var properties = entry.Properties
                .Where(property => property.Key is "SourceContext" or "CorrelationId" or "Method" or "Route"
                    or "StatusCode" or "ElapsedMs" or "ErrorType" or "Tipo"
                    or "EventId" or "Channel" or "Attempt" or "Status" or "address")
                .Select(property => new LogEventProperty(property.Key, property.Value));

            // Exception messages, inner exceptions and stack traces may contain secrets and paths.
            var safeEntry = new LogEvent(entry.Timestamp, entry.Level, null, entry.MessageTemplate, properties,
                entry.TraceId ?? default, entry.SpanId ?? default);
            if (entry.Exception is { } error)
                safeEntry.AddPropertyIfAbsent(new LogEventProperty("ErrorType", new ScalarValue(error.GetType().Name)));

            _formatter.Format(safeEntry, output);
        }
    }
}
