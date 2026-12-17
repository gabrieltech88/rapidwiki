using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace RapidWiki.Api.ExceptionHandlers;

public sealed class ConteudoExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        var status = context.Exception switch
        {
            KeyNotFoundException => StatusCodes.Status404NotFound,
            ArgumentException => StatusCodes.Status400BadRequest,
            _ => 0
        };
        if (status == 0) return;

        context.Result = new ObjectResult(new ProblemDetails { Status = status, Detail = context.Exception.Message })
        {
            StatusCode = status
        };
        context.ExceptionHandled = true;
    }
}
