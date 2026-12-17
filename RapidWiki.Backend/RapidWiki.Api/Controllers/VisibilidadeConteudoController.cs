using System.ComponentModel.DataAnnotations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Api.Collaboration;
using RapidWiki.Application.Common.Authorization;

namespace RapidWiki.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("app/v1/conteudo/{tipo}/{id:guid}/visibilidade")]
public sealed class VisibilidadeConteudoController(ISender sender, IAuthorizationService authorization,
    MindMapRooms rooms) : ControllerBase
{
    [HttpGet]
    public Task<ActionResult<VisibilidadeConteudo>> Consultar(string tipo, Guid id, CancellationToken ct) =>
        Executar(tipo, id, null, ct);

    [HttpPut]
    public Task<ActionResult<VisibilidadeConteudo>> Alterar(string tipo, Guid id, AlteracaoVisibilidade dados,
        CancellationToken ct) => Executar(tipo, id, dados.NivelMinimo!.Value, ct);

    private async Task<ActionResult<VisibilidadeConteudo>> Executar(string tipo, Guid id, int? nivel, CancellationToken ct)
    {
        var permissao = tipo switch
        {
            "procedimentos" => Permissions.Procedimentos.Atualizar,
            "mapas-mentais" => Permissions.MapasMentais.AtualizarRevisao,
            "arquivos" => Permissions.Arquivos.Enviar,
            _ => null
        };
        if (permissao is null) return NotFound();
        if (!(await authorization.AuthorizeAsync(User, HttpContext, permissao)).Succeeded) return Forbid();

        using var gate = nivel.HasValue && tipo == "mapas-mentais" ? await rooms.EntrarAsync(id, ct) : null;
        try
        {
            return await sender.Send(new ConsultarVisibilidadeConteudo(tipo, id, nivel), ct);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    public sealed record AlteracaoVisibilidade([Required, Range(0, 3)] int? NivelMinimo);
}
