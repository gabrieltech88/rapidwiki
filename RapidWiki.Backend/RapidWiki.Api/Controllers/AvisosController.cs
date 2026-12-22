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

    [HttpPost("{id:guid}/versoes/{versao:int:min(1)}/visualizar")]
    public async Task<IActionResult> Visualizar(Guid id, int versao, CancellationToken ct) =>
        await sender.Send(new RegistrarCienciaAviso(id, versao, false, Origem()), ct) ? NoContent() : NotFound();

    [Authorize(Permissions.Comunicacao.ConfirmarCiencia)]
    [HttpPut("{id:guid}/versoes/{versao:int:min(1)}/ciencia")]
    public async Task<IActionResult> Confirmar(Guid id, int versao, CancellationToken ct) =>
        await sender.Send(new RegistrarCienciaAviso(id, versao, true, Origem()), ct) ? NoContent() : NotFound();

    [HttpGet("{id:guid}/versoes")]
    public async Task<ActionResult<IReadOnlyList<VersaoAvisoResumo>>> Versoes(Guid id, CancellationToken ct) =>
        await sender.Send(new ListarVersoesAviso(id), ct) is { } versoes ? Ok(versoes) : NotFound();

    [HttpGet("{id:guid}/versoes/{versao:int:min(1)}/indicadores")]
    public async Task<ActionResult<IndicadoresAviso>> Indicadores(Guid id, int versao, CancellationToken ct,
        [Range(1, 100000)] int pagina = 1) =>
        await sender.Send(new ObterIndicadoresAviso(id, versao, pagina), ct) is { } dados ? Ok(dados) : NotFound();

    [HttpGet("{id:guid}/destinatarios/{destinatario:guid}/historico")]
    public async Task<ActionResult<HistoricoCiencia>> Historico(Guid id, Guid destinatario, CancellationToken ct) =>
        await sender.Send(new ObterHistoricoCiencia(id, destinatario), ct) is { } dados ? Ok(dados) : NotFound();

    private OrigemCiencia Origem()
    {
        var ip = HttpContext.Connection.RemoteIpAddress;
        if (ip?.IsIPv4MappedToIPv6 == true)
            ip = ip.MapToIPv4();
        var endereco = ip?.ToString();
        var navegador = Request.Headers.UserAgent.ToString();
        return new(endereco is { Length: <= OrigemCiencia.MaxIp } ? endereco : null,
            navegador.Length == 0 ? null : navegador[..Math.Min(navegador.Length, OrigemCiencia.MaxUserAgent)]);
    }

    public sealed record FixacaoInput([Required] bool? Fixado);
}
