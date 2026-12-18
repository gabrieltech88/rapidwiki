using System.ComponentModel.DataAnnotations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Application.Avisos;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Api.Controllers;

[ApiController]
[Authorize(Permissions.Comunicacao.ConsultarAvisos)]
[Route("app/v1/avisos")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AvisosController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PaginaAvisos>> Listar(CancellationToken ct, AbaAvisos aba = AbaAvisos.Recentes,
        [StringLength(200)] string? busca = null, Guid? categoriaId = null, PrioridadeAviso? prioridade = null,
        [Range(1, 100000)] int pagina = 1) =>
        Ok(await sender.Send(new ListarAvisos(new(aba, busca, categoriaId, prioridade, pagina)), ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AvisoDetalhe>> Obter(Guid id, CancellationToken ct) =>
        await sender.Send(new ObterAviso(id), ct) is { } item ? Ok(item) : NotFound();

    [HttpGet("opcoes")]
    public async Task<ActionResult<OpcoesAviso>> Opcoes(CancellationToken ct) =>
        Ok(await sender.Send(new ObterOpcoesAviso(), ct));

    [Authorize(Permissions.Comunicacao.CriarAviso)]
    [HttpPost]
    public async Task<IActionResult> Criar(AvisoInput input, CancellationToken ct)
    {
        try
        {
            var id = await sender.Send(new SalvarAviso(null, input), ct);
            return CreatedAtAction(nameof(Obter), new { id }, new { id });
        }
        catch (AvisoInvalidoException erro)
        {
            return Problem(detail: erro.Message, statusCode: 400);
        }
    }

    [Authorize(Permissions.Comunicacao.AtualizarAviso)]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, AvisoInput input, CancellationToken ct)
    {
        try
        {
            return await sender.Send(new SalvarAviso(id, input), ct) is null ? NotFound() : NoContent();
        }
        catch (AvisoInvalidoException erro)
        {
            return Problem(detail: erro.Message, statusCode: 400);
        }
    }

    [Authorize(Permissions.Comunicacao.PublicarAviso)]
    [HttpPost("{id:guid}/publicar")]
    public async Task<IActionResult> Publicar(Guid id, CancellationToken ct)
    {
        try
        {
            return await sender.Send(new PublicarAviso(id), ct) ? NoContent() : NotFound();
        }
        catch (AvisoInvalidoException erro)
        {
            return Problem(detail: erro.Message, statusCode: 400);
        }
    }

    [Authorize(Permissions.Comunicacao.FixarAviso)]
    [HttpPut("{id:guid}/fixacao")]
    public async Task<IActionResult> Fixar(Guid id, FixacaoInput input, CancellationToken ct) =>
        await sender.Send(new FixarAviso(id, input.Fixado!.Value), ct) ? NoContent() : NotFound();

    [Authorize(Permissions.Comunicacao.AtualizarAviso)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct) =>
        await sender.Send(new ExcluirAviso(id), ct) ? NoContent() : NotFound();

    public sealed record FixacaoInput([Required] bool? Fixado);
}
