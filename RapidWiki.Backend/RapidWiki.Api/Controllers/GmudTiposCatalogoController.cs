using System.ComponentModel.DataAnnotations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Gmuds;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Api.Controllers;

[ApiController]
[Route("app/v1/administracao/gmud/tipos")]
[Authorize(Roles = "Admin")]
[Authorize(Permissions.Administracao.GerenciarTiposGmud)]
public sealed class GmudTiposCatalogoController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken ct) =>
        Ok(await sender.Send(new ListarTiposGmudRequest(), ct));

    [HttpPut("{id}")]
    public async Task<IActionResult> Atualizar(TipoGmud id, TipoInput input, CancellationToken ct)
    {
        var item = await sender.Send(new AtualizarTipoGmudRequest(id, input.Nome, input.Descricao), ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPut("{id}/status")]
    public async Task<IActionResult> DefinirStatus(TipoGmud id, GmudCatalogController.StatusOpcao input, CancellationToken ct)
    {
        var item = await sender.Send(new StatusTipoGmudRequest(id, input.Ativa.GetValueOrDefault()), ct);
        return item is null ? NotFound() : Ok(item);
    }

    public sealed record TipoInput([Required, StringLength(GmudTipoCatalogo.NomeMaximo)] string Nome,
        [StringLength(GmudTipoCatalogo.DescricaoMaxima)] string? Descricao);
}
