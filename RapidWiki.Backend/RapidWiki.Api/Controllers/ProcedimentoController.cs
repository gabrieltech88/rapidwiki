using RapidWiki.Application.Atividades;
using RapidWiki.Application.Versoes;
using System.ComponentModel.DataAnnotations;
using RapidWiki.Application.ProcedimentoAprovacoes;
using RapidWiki.Api.ExceptionHandlers;
using RapidWiki.Application.Common.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Api.Authentication;
using RapidWiki.Application.CreateProcedimento;
using RapidWiki.Application.DeleteProcedimento;
using RapidWiki.Application.DeleteRascunho;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.ExportarProcedimentoPdf;
using RapidWiki.Application.GetProcedimentoById;
using RapidWiki.Application.GetProcedimentoForEdit;
using RapidWiki.Application.GetProcedimentosRequest;
using RapidWiki.Application.GetRascunhos;
using RapidWiki.Application.UpdateProcedimento;

namespace RapidWiki.Api.Controllers;

[ApiController]
[ConteudoExceptionFilter]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("app/v1/procedimento")]
public class ProcedimentoController : ControllerBase
{
    private readonly ISender _sender;

    public ProcedimentoController(ISender sender)
    {
        _sender = sender;
    }

    [Authorize]
    [HttpGet("{id:guid}/atividades")]
    public async Task<PaginaAtividades> ListarAtividades(Guid id, CancellationToken ct,
        [FromServices] IAuthorizationService authorization, [Range(1, long.MaxValue)] long? antesDe = null)
    {
        var podeConsultar = (await authorization.AuthorizeAsync(User, HttpContext, Permissions.Procedimentos.Consultar)).Succeeded;
        var podeConsultarEdicao = (await authorization.AuthorizeAsync(User, HttpContext,
            Permissions.Procedimentos.ConsultarEdicao)).Succeeded;
        var podeAprovar = podeConsultarEdicao &&
            (await authorization.AuthorizeAsync(User, HttpContext, Permissions.Procedimentos.Aprovar)).Succeeded;
        return await _sender.Send(new ListarAtividades(TipoPublicacao.Procedimento, id, antesDe,
            podeConsultar, podeConsultarEdicao, podeAprovar), ct);
    }

    [Authorize(Permissions.Procedimentos.Consultar)]
    [HttpGet("{id:guid}/versoes")]
    public Task<IReadOnlyList<ResumoVersao>> ListarVersoes(Guid id, CancellationToken ct, long? antesDe = null) =>
        _sender.Send(new ListarVersoes(TipoPublicacao.Procedimento, id, antesDe), ct);

    [Authorize(Permissions.Procedimentos.Consultar)]
    [HttpGet("{id:guid}/versoes/{numero:long}")]
    public Task<DetalheVersao> ConsultarVersao(Guid id, long numero, CancellationToken ct) =>
        _sender.Send(new ConsultarVersao(TipoPublicacao.Procedimento, id, numero), ct);

    [Authorize(Permissions.Procedimentos.Criar)]
    [HttpPost("create_procedimento")]
    public async Task<IActionResult> CreateProcedimento([FromBody] CreateProcedimentoRequest request)
    {
        var result = await _sender.Send(request);
        return Created(string.Empty, result);
    }

    [Authorize(Permissions.Procedimentos.Listar)]
    [HttpGet("get_procedimentos")]
    public async Task<IActionResult> GetProcedimentos([FromQuery] GetProcedimentosRequest request)
    {
        var result = await _sender.Send(request);
        return Ok(result);
    }

    [Authorize(Permissions.Procedimentos.Consultar)]
    [HttpGet("get_procedimento_by_id/{id:guid}")]
    public async Task<IActionResult> GetProcedimentoById(Guid id)
    {
        var result = await _sender.Send(new GetProcedimentoByIdRequest(id));
        return Ok(result);
    }

    [Authorize(Permissions.Procedimentos.ExportarPdf)]
    [HttpGet("{id:guid}/pdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ExportarProcedimentoPdf(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var requestOrigin = UriHelper.BuildAbsolute(Request.Scheme, Request.Host);
            var result = await _sender.Send(new ExportarProcedimentoPdfRequest(id, requestOrigin), cancellationToken);
            return File(result.Content, "application/pdf", result.FileName);
        }
        catch (KeyNotFoundException)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Procedimento não encontrado.");
        }
        catch (ProcedurePdfUnavailableException exception)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: exception.Message);
        }
    }

    [Authorize(Permissions.Procedimentos.ConsultarEdicao)]
    [HttpGet("get_procedimento_for_edit/{id:guid}")]
    public async Task<IActionResult> GetProcedimentoForEdit(Guid id)
    {
        var result = await _sender.Send(new GetProcedimentoForEditRequest(id));
        return Ok(result);
    }

    [Authorize(Permissions.Procedimentos.ListarRascunhos)]
    [HttpGet("get_rascunhos")]
    public async Task<IActionResult> GetRascunhos([FromQuery] GetRascunhosRequest request)
    {
        var result = await _sender.Send(request);
        return Ok(result);
    }

    [Authorize(Permissions.Procedimentos.Atualizar)]
    [HttpPut("update_procedimento")]
    public async Task<IActionResult> UpdateProcedimento([FromBody] UpdateProcedimentoRequest request)
    {
        var result = await _sender.Send(request);
        return Ok(result);
    }

    [Authorize(Permissions.Procedimentos.Excluir)]
    [HttpDelete("delete_procedimento/{id:guid}")]
    public async Task<IActionResult> DeleteProcedimento(Guid id)
    {
        await _sender.Send(new DeleteProcedimentoRequest(id));
        return NoContent();
    }

    [Authorize(Permissions.Procedimentos.ExcluirRascunho)]
    [HttpDelete("delete_rascunho/{id:guid}")]
    public async Task<IActionResult> DeleteRascunho(Guid id)
    {
        await _sender.Send(new DeleteRascunhoRequest(id));
        return NoContent();
    }

    [Authorize(Permissions.Procedimentos.ConsultarEdicao)]
    [HttpGet("{id:guid}/aprovacao")]
    public Task<EstadoAprovacaoProcedimento> ConsultarAprovacao(Guid id, CancellationToken ct) =>
        _sender.Send(new ConsultarAprovacaoProcedimento(id), ct);

    [Authorize(Permissions.Procedimentos.Atualizar)]
    [HttpPost("{id:guid}/aprovacao/enviar")]
    public Task<EstadoAprovacaoProcedimento> Enviar(Guid id, EnvioProcedimento dados, CancellationToken ct) =>
        _sender.Send(new EnviarProcedimento(id, dados.Versao!.Value, dados.Encaminhamento), ct);

    [Authorize(Permissions.Procedimentos.Aprovar)]
    [HttpPost("{id:guid}/aprovacao/decisao")]
    public Task<EstadoAprovacaoProcedimento> Decidir(Guid id, DecisaoProcedimento dados, CancellationToken ct) =>
        _sender.Send(new DecidirAprovacaoProcedimento(id, dados.Versao!.Value, dados.Aprovar!.Value, dados.Parecer), ct);

    [Authorize(Permissions.Procedimentos.Atualizar)]
    [HttpPost("{id:guid}/aprovacao/publicar")]
    public async Task<IActionResult> Publicar(Guid id, VersaoProcedimento dados, CancellationToken ct)
    {
        await _sender.Send(new PublicarProcedimentoAprovado(id, dados.Versao!.Value), ct);
        return NoContent();
    }

    public sealed record EnvioProcedimento([Required, Range(0, long.MaxValue)] long? Versao,
        EncaminhamentoRevisao? Encaminhamento);
    public sealed record VersaoProcedimento([Required, Range(0, long.MaxValue)] long? Versao);
    public sealed record DecisaoProcedimento([Required, Range(0, long.MaxValue)] long? Versao,
        [Required] bool? Aprovar, [StringLength(2000)] string? Parecer);
}
