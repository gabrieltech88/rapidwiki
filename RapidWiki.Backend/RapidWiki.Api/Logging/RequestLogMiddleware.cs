using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;

namespace RapidWiki.Api.Logging;

internal sealed class RequestLogMiddleware(RequestDelegate next, ILogger<RequestLogMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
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
            var route = ((handled?.Endpoint ?? context.GetEndpoint()) as RouteEndpoint)?.RoutePattern.RawText;
            var method = context.Request.Method switch
            {
                "GET" or "HEAD" or "POST" or "PUT" or "DELETE" or "CONNECT" or "OPTIONS" or "TRACE" or "PATCH"
                    => context.Request.Method,
                _ => "OTHER"
            };
            var status = escapedException is not null && !context.Response.HasStarted
                ? StatusCodes.Status500InternalServerError
                : context.Response.StatusCode;

            logger.Log(status >= 500 ? LogLevel.Error : LogLevel.Information,
                "HTTP {Method} {Route} retornou {StatusCode} em {ElapsedMs:F2} ms ({ErrorType}).",
                method, route ?? "(sem rota)", status, Stopwatch.GetElapsedTime(start).TotalMilliseconds,
                (escapedException ?? handled?.Error)?.GetType().Name);
        }
    }
}
