using RapidWiki.Application.Common.Authorization;
using System.ComponentModel.DataAnnotations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Api.Authentication;
using RapidWiki.Application.AprovarEmergencialGmud;
using RapidWiki.Application.CancelarGmud;
using RapidWiki.Application.CreateGmud;
using RapidWiki.Application.DeleteGmud;
using RapidWiki.Application.EncerrarExecucaoGmud;
using RapidWiki.Application.EnviarGmud;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.ExportarGmudPdf;
using RapidWiki.Application.GetAmbientesGmud;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.GetGmudById;
using RapidWiki.Application.GetGmuds;
using RapidWiki.Application.GetUsuariosGmud;
using RapidWiki.Application.IniciarExecucaoGmud;
using RapidWiki.Application.RegistrarAvaliacaoGmud;
using RapidWiki.Application.RegistrarComunicacaoGmud;
using RapidWiki.Application.RegistrarOcorrenciaGmud;
using RapidWiki.Application.RegistrarPassoGmud;
using RapidWiki.Application.RegistrarValidacaoGmud;
using RapidWiki.Application.UpdateGmud;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Api.Controllers;

/// <summary>
/// GMUD (gestão de mudanças). Criar, editar, enviar e cancelar exigem Editor ou Admin. Validação, execução,
/// aprovação da emergencial e ocorrências ficam abertas a qualquer sessão: o domínio confere perfil,
/// marca de gerente, vínculo com a GMUD (validador, responsável técnico, executor) e prazos.
/// </summary>
[ApiController]
[Route("app/v1/gmud")]
public class GmudController : ControllerBase
{

    private readonly ISender _sender;

    public GmudController(ISender sender)
    {
        _sender = sender;
    }

    [Authorize(Permissions.Gmuds.Listar)]
    [HttpGet("get_gmuds")]
    public async Task<IActionResult> GetGmuds([FromQuery] GetGmudsRequest request)
    {
        return Ok(await _sender.Send(request));
    }

    [Authorize(Permissions.Gmuds.Consultar)]
    [HttpGet("get_gmud_by_id/{id:guid}")]
    public async Task<IActionResult> GetGmudById(Guid id)
    {
        return Ok(await _sender.Send(new GetGmudByIdRequest(id)));
    }

    [Authorize(Permissions.Gmuds.ExportarPdf)]
    [HttpGet("{id:guid}/pdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ExportarPdf(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _sender.Send(new ExportarGmudPdfRequest(id), cancellationToken);
            return File(result.Content, "application/pdf", result.FileName);
        }
        catch (ProcedurePdfUnavailableException exception)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: exception.Message);
        }
    }

    [Authorize(Permissions.Gmuds.ListarParticipantes)]
    [HttpGet("get_usuarios")]
    public async Task<IActionResult> GetUsuarios()
    {
        return Ok(await _sender.Send(new GetUsuariosGmudRequest()));
    }

    [Authorize(Permissions.Gmuds.ListarAmbientes)]
    [HttpGet("get_ambientes")]
    public async Task<IActionResult> GetAmbientes([FromQuery] bool historico = false)
    {
        return Ok(await _sender.Send(new GetAmbientesGmudRequest(historico)));
    }

    [Authorize(Permissions.Gmuds.ListarAmbientes)]
    [HttpGet("catalogos")]
    public async Task<IActionResult> GetCatalogos(CancellationToken ct) =>
        Ok(await _sender.Send(new ListarCatalogoGmudRequest(), ct));

    [Authorize(Permissions.Gmuds.Criar)]
    [HttpPost("create_gmud")]
    public async Task<IActionResult> CreateGmud([FromBody] CreateGmudRequest request)
    {
        var id = await _sender.Send(request);
        return Created(string.Empty, id);
    }

    [Authorize(Permissions.Gmuds.Atualizar)]
    [HttpPut("update_gmud")]
    public async Task<IActionResult> UpdateGmud([FromBody] UpdateGmudRequest request)
    {
        return Ok(await _sender.Send(request));
    }

    [Authorize(Permissions.Gmuds.Excluir)]
    [HttpDelete("delete_gmud/{id:guid}")]
    public async Task<IActionResult> DeleteGmud(Guid id)
    {
        await _sender.Send(new DeleteGmudRequest(id));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.Enviar)]
    [HttpPost("{id:guid}/enviar")]
    public async Task<IActionResult> Enviar(Guid id)
    {
        await _sender.Send(new EnviarGmudRequest(id));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.AprovarEmergencial)]
    [HttpPost("{id:guid}/aprovar")]
    public async Task<IActionResult> AprovarEmergencial(Guid id, [FromBody] ParecerBody body)
    {
        await _sender.Send(new AprovarEmergencialGmudRequest(id, body.Parecer));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.Cancelar)]
    [HttpPost("{id:guid}/cancelar")]
    public async Task<IActionResult> Cancelar(Guid id, [FromBody] MotivoBody body)
    {
        await _sender.Send(new CancelarGmudRequest(id, body.Motivo));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.IniciarExecucao)]
    [HttpPost("{id:guid}/iniciar_execucao")]
    public async Task<IActionResult> IniciarExecucao(Guid id)
    {
        await _sender.Send(new IniciarExecucaoGmudRequest(id));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.RegistrarPasso)]
    [HttpPut("{id:guid}/passos/{passoId:guid}")]
    public async Task<IActionResult> RegistrarPasso(Guid id, Guid passoId, [FromBody] StatusPassoBody body)
    {
        await _sender.Send(new RegistrarPassoGmudRequest(id, passoId, body.Status));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.RegistrarComunicacao)]
    [HttpPut("{id:guid}/comunicacoes/{comunicacaoId:guid}")]
    public async Task<IActionResult> RegistrarComunicacao(Guid id, Guid comunicacaoId, [FromBody] ComunicacaoBody body)
    {
        await _sender.Send(new RegistrarComunicacaoGmudRequest(id, comunicacaoId, body.Enviada));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.RegistrarValidacao)]
    [HttpPut("{id:guid}/validacao")]
    public async Task<IActionResult> RegistrarValidacao(Guid id, [FromBody] ValidacaoBody body)
    {
        await _sender.Send(new RegistrarValidacaoGmudRequest(id, body.Status, body.Observacao));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.EncerrarExecucao)]
    [HttpPost("{id:guid}/encerrar_execucao")]
    public async Task<IActionResult> EncerrarExecucao(Guid id, [FromBody] EncerramentoBody body)
    {
        await _sender.Send(new EncerrarExecucaoGmudRequest(id, body.FimReal, body.Resultado, body.Observacoes));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.RegistrarAvaliacao)]
    [HttpPut("{id:guid}/avaliacao")]
    public async Task<IActionResult> RegistrarAvaliacao(Guid id, [FromBody] AvaliacaoBody body)
    {
        await _sender.Send(new RegistrarAvaliacaoGmudRequest(id, body.Status, body.Comentario));
        return NoContent();
    }

    [Authorize(Permissions.Gmuds.RegistrarOcorrencia)]
    [HttpPost("{id:guid}/ocorrencias")]
    public async Task<IActionResult> RegistrarOcorrencia(Guid id, [FromBody] OcorrenciaBody body)
    {
        var ocorrenciaId = await _sender.Send(new RegistrarOcorrenciaGmudRequest(id, body.Tipo, body.Descricao, body.DepartamentoId));
        return Created(string.Empty, ocorrenciaId);
    }

    public record ParecerBody(string? Parecer);

    public record MotivoBody(string? Motivo);

    public record StatusPassoBody([EnumDataType(typeof(StatusPassoGmud))] StatusPassoGmud Status);

    public record ComunicacaoBody(bool Enviada);

    public record ValidacaoBody([EnumDataType(typeof(StatusValidacao))] StatusValidacao Status, string? Observacao);

    public record OcorrenciaBody([EnumDataType(typeof(TipoOcorrencia))] TipoOcorrencia Tipo, string? Descricao, Guid? DepartamentoId);

    public record AvaliacaoBody([EnumDataType(typeof(StatusAvaliacao))] StatusAvaliacao Status, string? Comentario);

    public record EncerramentoBody(
        DateTime? FimReal,
        [EnumDataType(typeof(ResultadoGmud))] ResultadoGmud? Resultado,
        string? Observacoes);
}
