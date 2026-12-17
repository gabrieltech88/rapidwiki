using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Api.Observability;

namespace RapidWiki.Api.Controllers;

[ApiController]
[Route(Path)]
[Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ApiHealthController(ApiHealthMetrics metrics) : ControllerBase
{
    internal const string Path = "app/v1/administracao/saude-api";

    [HttpGet]
    public ActionResult<ApiHealthSnapshot> Get([FromQuery] int hours = 1)
    {
        if (hours is not (1 or 24))
            return BadRequest();

        return Ok(metrics.Read(hours));
    }
}
