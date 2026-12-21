using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using RapidWiki.Application.MapasMentais;

namespace RapidWiki.Api.ExceptionHandlers;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class MapaMentalExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not MapaMentalException falha) return;

        var status = falha.Falha switch
        {
            FalhaMapaMental.Invalido => StatusCodes.Status400BadRequest,
            FalhaMapaMental.Proibido => StatusCodes.Status403Forbidden,
            FalhaMapaMental.NaoEncontrado => StatusCodes.Status404NotFound,
            FalhaMapaMental.Conflito or FalhaMapaMental.SalaPendente => StatusCodes.Status409Conflict,
            _ => throw new ArgumentOutOfRangeException(nameof(falha))
        };

        var problem = new ProblemDetails { Status = status, Title = falha.Message };
        if (falha.Falha == FalhaMapaMental.SalaPendente)
            problem.Type = "urn:rapidwiki:mind-map-room-pending";

        context.Result = new ObjectResult(problem)
        {
            StatusCode = status
        };
        context.ExceptionHandled = true;
    }
}
