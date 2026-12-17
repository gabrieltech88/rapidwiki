using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;

namespace RapidWiki.Api.Controllers;

[ApiController]
[Route("app/v1/notifications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationsController(INotificationCenter center) : ControllerBase
{
    [Authorize(Permissions.Comunicacao.ConsultarNotificacoes)]
    [HttpGet]
    public async Task<ActionResult<NotificationPage>> List(int page = 1, int size = 20, CancellationToken ct = default)
    {
        if (page < 1 || size is < 0 or > 50 || (size == 0 && page != 1))
            return BadRequest();

        return Ok(await center.ListAsync(page, size, ct));
    }

    [Authorize(Permissions.Comunicacao.MarcarNotificacoesLidas)]
    [HttpPut("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct) =>
        await center.MarkReadAsync(id, ct) ? NoContent() : NotFound();

    [Authorize(Permissions.Comunicacao.MarcarNotificacoesLidas)]
    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await center.MarkAllReadAsync(ct);
        return NoContent();
    }

    [Authorize(Permissions.Comunicacao.ConsultarNotificacoes)]
    [Authorize(Permissions.Comunicacao.MarcarNotificacoesLidas)]
    [HttpPut("{id:guid}/open")]
    public async Task<ActionResult<NotificationOpenResult>> Open(Guid id, CancellationToken ct) =>
        await center.OpenAsync(id, ct) is { } result ? Ok(result) : NotFound();
}
