using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using RapidWiki.Api.Controllers;
using RapidWiki.Api.Observability;

namespace RapidWiki.Api.Logging;

internal sealed class RequestLogMiddleware(RequestDelegate next, ILogger<RequestLogMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, ApiHealthMetrics metrics)
    {
        var start = Stopwatch.GetTimestamp();
        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = context.TraceIdentifier
        });
        Exception? escapedException = null;

        try
        {
            await next(context);
        }
        catch (Exception error)
        {
            escapedException = error;
            throw;
        }
        finally
        {
            var handled = context.Features.Get<IExceptionHandlerFeature>();
            var endpoint = (handled?.Endpoint ?? context.GetEndpoint()) as RouteEndpoint;
            var route = endpoint?.RoutePattern.RawText ?? "(sem rota)";
            var method = context.Request.Method switch
            {
                "GET" or "HEAD" or "POST" or "PUT" or "DELETE" or "CONNECT" or "OPTIONS" or "TRACE" or "PATCH"
                    => context.Request.Method,
                _ => "OTHER"
            };
            var status = escapedException is not null && !context.Response.HasStarted
                ? StatusCodes.Status500InternalServerError
                : context.Response.StatusCode;

            var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (route.TrimStart('/') != ApiHealthController.Path)
            {
                var longLivedHub = method is "GET" or "CONNECT" && endpoint?.Metadata.GetMetadata<HubMetadata>() is not null;
                metrics.RecordRequest(method, route, status, longLivedHub ? null : elapsedMs);
            }

            logger.Log(status >= 500 ? LogLevel.Error : LogLevel.Information,
                "HTTP {Method} {Route} retornou {StatusCode} em {ElapsedMs:F2} ms ({ErrorType}).",
                method, route, status, elapsedMs,
                (escapedException ?? handled?.Error)?.GetType().Name);
        }
    }
}
