using System.ComponentModel.DataAnnotations;
using RapidWiki.Application.Atividades;
using RapidWiki.Application.Versoes;
using RapidWiki.Application.Common.Authorization;
using MediatR;
using RapidWiki.Api.Authentication;
using RapidWiki.Application.Exceptions;
using Microsoft.AspNetCore.SignalR;
using RapidWiki.Api.Collaboration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Api.ExceptionHandlers;
using RapidWiki.Application.MapasMentais;

namespace RapidWiki.Api.Controllers;

[ApiController]
[ConteudoExceptionFilter]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("app/v1/mapamental")]
[MapaMentalExceptionFilter]
public sealed class MapaMentalController(ISender sender, MindMapRooms rooms, IHubContext<MindMapHub> hub) : ControllerBase
{
    private const int LimiteRequisicao = 1024 * 1024;

    [Authorize]
    [HttpGet("{id:guid}/atividades")]
    public async Task<PaginaAtividades> ListarAtividades(Guid id, CancellationToken ct,
        [FromServices] IAuthorizationService authorization, [Range(1, long.MaxValue)] long? antesDe = null)
    {
        var podeConsultar = (await authorization.AuthorizeAsync(User, HttpContext, Permissions.MapasMentais.Consultar)).Succeeded;
        var podeConsultarEdicao = (await authorization.AuthorizeAsync(User, HttpContext,
            Permissions.MapasMentais.ConsultarEdicao)).Succeeded;
        return await sender.Send(new ListarAtividades(TipoPublicacao.MapaMental, id, antesDe,
            podeConsultar, podeConsultarEdicao), ct);
    }

    [Authorize(Permissions.MapasMentais.Consultar)]
    [HttpGet("{id:guid}/versoes")]
    public Task<IReadOnlyList<ResumoVersao>> ListarVersoes(Guid id, CancellationToken ct, long? antesDe = null) =>
        sender.Send(new ListarVersoes(TipoPublicacao.MapaMental, id, antesDe), ct);

    [Authorize(Permissions.MapasMentais.Consultar)]
    [HttpGet("{id:guid}/versoes/{numero:long}")]
    public Task<DetalheVersao> ConsultarVersao(Guid id, long numero, CancellationToken ct) =>
        sender.Send(new ConsultarVersao(TipoPublicacao.MapaMental, id, numero), ct);

    [Authorize(Permissions.MapasMentais.Listar)]
    [HttpGet]
    public Task<PaginaMapasMentais> Listar(CancellationToken ct, int page = 1, string? search = null,
        Guid? departamentoId = null, bool rascunhos = false) =>
        sender.Send(new ListarMapasMentais(page, search, departamentoId, rascunhos), ct);

    [Authorize(Permissions.MapasMentais.Consultar)]
    [HttpGet("{id:guid}")]
    public Task<MapaMentalPublicado> Consultar(Guid id, CancellationToken ct) =>
        sender.Send(new ConsultarMapaMental(id), ct);

    [Authorize(Permissions.MapasMentais.ExportarPdf)]
    [HttpGet("{id:guid}/pdf")]
    public Task<IActionResult> ExportarPdf(Guid id, CancellationToken ct, Guid? revisaoId = null, long? versao = null,
        string papel = "a4", string orientacao = "auto") =>
        Exportar(new(id, revisaoId, versao, "pdf", papel, orientacao), ct);

    [Authorize(Permissions.MapasMentais.ExportarSvg)]
    [HttpGet("{id:guid}/svg")]
    public Task<IActionResult> ExportarSvg(Guid id, CancellationToken ct, Guid? revisaoId = null, long? versao = null,
        string fundo = "branco") => Exportar(new(id, revisaoId, versao, "svg", Fundo: fundo), ct);

    private async Task<IActionResult> Exportar(ExportarMapaMental request, CancellationToken ct)
    {
        try
        {
            var arquivo = await sender.Send(request, ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(arquivo.Conteudo, arquivo.Tipo, arquivo.Nome);
        }
        catch (ProcedurePdfUnavailableException)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "A exportação está temporariamente indisponível.");
        }
    }

    [Authorize(Permissions.MapasMentais.ConsultarEdicao)]
    [HttpGet("{id:guid}/edicao")]
    public Task<MapaMentalEmEdicao> ConsultarParaEdicao(Guid id, CancellationToken ct) =>
        sender.Send(new ConsultarMapaMentalParaEdicao(id), ct);

    [Authorize(Permissions.MapasMentais.Criar)]
    [RequestSizeLimit(LimiteRequisicao)]
    [HttpPost]
    public async Task<ActionResult<MapaMentalEmEdicao>> Criar(DadosMapaMental dados, CancellationToken ct)
    {
        var mapa = await sender.Send(new CriarMapaMental(dados), ct);
        return CreatedAtAction(nameof(ConsultarParaEdicao), new { id = mapa.Id }, mapa);
    }

    [Authorize(Permissions.MapasMentais.IniciarRevisao)]
    [HttpPost("{id:guid}/revisao")]
    public Task<MapaMentalEmEdicao> IniciarRevisao(Guid id, [FromQuery] long versao, CancellationToken ct) =>
        sender.Send(new IniciarRevisaoMapaMental(id, versao), ct);

    [Authorize(Permissions.MapasMentais.AtualizarRevisao)]
    [RequestSizeLimit(LimiteRequisicao)]
    [HttpPut("{id:guid}/revisao")]
    public async Task<MapaMentalEmEdicao> AtualizarRascunho(Guid id, AlteracaoMapaMental alteracao, CancellationToken ct)
    {
        using var gate = await rooms.EntrarAsync(id, ct);
        await sender.Send(new ConsultarMapaMentalParaEdicao(id), ct);
        if (rooms.Ativos(id).Length > 0)
            throw new MapaMentalException(FalhaMapaMental.Conflito, "A revisão está em edição colaborativa.");
        return await sender.Send(new AtualizarRascunhoMapaMental(id, alteracao), ct);
    }

    [Authorize(Permissions.MapasMentais.Publicar)]
    [HttpPost("{id:guid}/publicacao")]
    public async Task<MapaMentalEmEdicao> Publicar(Guid id, VersaoRevisao revisao, [FromQuery] string? sessao, CancellationToken ct)
    {
        using var gate = await rooms.EntrarAsync(id, ct);
        await sender.Send(new ConsultarMapaMentalParaEdicao(id), ct);
        ExigirSalaEstavel(id, sessao);
        var result = await sender.Send(new PublicarMapaMental(id, revisao), ct);
        await Encerrar(id);
        return result;
    }

    [Authorize(Permissions.MapasMentais.DescartarRevisao)]
    [HttpDelete("{id:guid}/revisao/{revisaoId:guid}")]
    public async Task<IActionResult> DescartarRevisao(Guid id, Guid revisaoId, [FromQuery] long versao,
        [FromQuery] string? sessao, CancellationToken ct)
    {
        using var gate = await rooms.EntrarAsync(id, ct);
        await sender.Send(new ConsultarMapaMentalParaEdicao(id), ct);
        ExigirSalaEstavel(id, sessao);
        await sender.Send(new DescartarRevisaoMapaMental(id, new VersaoRevisao(revisaoId, versao)), ct);
        await Encerrar(id);
        return NoContent();
    }

    [Authorize(Permissions.MapasMentais.Excluir)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, [FromQuery] long versao, [FromQuery] string? sessao, CancellationToken ct)
    {
        using var gate = await rooms.EntrarAsync(id, ct);
        await sender.Send(new ConsultarMapaMentalParaEdicao(id), ct);
        ExigirSalaEstavel(id, sessao);
        await sender.Send(new ExcluirMapaMental(id, versao), ct);
        await Encerrar(id);
        return NoContent();
    }

    private void ExigirSalaEstavel(Guid mapa, string? sessao)
    {
        var id = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var proprio = sessao is not null && rooms.Obter(sessao) is { } membro &&
            membro.Mapa == mapa && membro.Usuario.ToString() == id ? sessao : null;
        if (rooms.TemTrabalhoPendente(mapa, proprio))
            throw new MapaMentalException(FalhaMapaMental.SalaPendente, "Aguarde os colaboradores confirmarem as alterações.");
    }

    private Task Encerrar(Guid mapa) => Task.WhenAll(rooms.Encerrar(mapa)
        .Select(membro => hub.Clients.Client(membro.Conexao).SendAsync("Closed", "encerrada")));
}
