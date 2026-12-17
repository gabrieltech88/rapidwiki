using System.ComponentModel.DataAnnotations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Application.CategoriasAvisos;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Api.Controllers;

[ApiController]
[Route("app/v1/administracao/categorias-avisos")]
[Authorize(Permissions.Administracao.GerenciarCategoriasAvisos)]
public sealed class CategoriasAvisosController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoriaAvisoDto>>> Listar(CancellationToken ct) =>
        Ok(await sender.Send(new ListarCategoriasAvisosRequest(), ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CategoriaAvisoDto>> Obter(Guid id, CancellationToken ct)
    {
        var categoria = await sender.Send(new ObterCategoriaAvisoRequest(id), ct);
        return categoria is null ? NotFound() : Ok(categoria);
    }

    [HttpPost]
    public async Task<ActionResult<CategoriaAvisoDto>> Criar(NomeCategoria input, CancellationToken ct)
    {
        var categoria = await sender.Send(new CriarCategoriaAvisoRequest(input.Nome), ct);
        return CreatedAtAction(nameof(Obter), new { id = categoria.Id }, categoria);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CategoriaAvisoDto>> Renomear(Guid id, NomeCategoria input, CancellationToken ct)
    {
        var categoria = await sender.Send(new RenomearCategoriaAvisoRequest(id, input.Nome), ct);
        return categoria is null ? NotFound() : Ok(categoria);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<CategoriaAvisoDto>> DefinirStatus(Guid id, StatusCategoria input, CancellationToken ct)
    {
        var categoria = await sender.Send(new DefinirStatusCategoriaAvisoRequest(id, input.Ativa.GetValueOrDefault()), ct);
        return categoria is null ? NotFound() : Ok(categoria);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct) =>
        await sender.Send(new ExcluirCategoriaAvisoRequest(id), ct) ? NoContent() : NotFound();

    public sealed record NomeCategoria([Required, StringLength(CategoriaAviso.TamanhoMaximoNome)] string Nome);
    public sealed record StatusCategoria([Required] bool? Ativa);
}
