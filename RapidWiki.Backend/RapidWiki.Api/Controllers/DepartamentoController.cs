using RapidWiki.Application.Common.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Api.Authentication;
using RapidWiki.Api.ExceptionHandlers;
using RapidWiki.Application.AdicionarDepartamentoFavorito;
using RapidWiki.Application.CreateDepartamento;
using RapidWiki.Application.DeleteDepartamento;
using RapidWiki.Application.GetAllDepartamentos;
using RapidWiki.Application.GetDepartamentosFavoritos;
using RapidWiki.Application.GetDepartamentosParaProcedimento;
using RapidWiki.Application.RemoverDepartamentoFavorito;
using RapidWiki.Application.UpdateDepartamento;


namespace RapidWiki.Api.Controllers;

[ApiController]
[Route("app/v1/departamento")]
public class DepartamentoController : ControllerBase
{
    private readonly ISender _sender;
    public DepartamentoController(ISender sender)
    {
        _sender = sender;
    }

    [Authorize(Permissions.Departamentos.Criar)]
    [HttpPost("create_departamento")]
    public async Task<IActionResult> CreateDepartamento([FromBody] CreateDepartamentoRequest request)
    {
        var result = await _sender.Send(request);
        return Created(string.Empty, result);
    }

    [Authorize(Permissions.Departamentos.Listar)]
    [HttpGet("get_all_departamentos")]
    public async Task<IActionResult> GetAllDepartamentos()
    {
        var request = new GetAllDepartamentosRequest();
        var result = await _sender.Send(request);
        return Ok(result);
    }

    [Authorize(Permissions.Departamentos.ListarFavoritos)]
    [HttpGet("favoritos")]
    public async Task<IActionResult> GetDepartamentosFavoritos(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetDepartamentosFavoritosRequest(), cancellationToken);
        return Ok(result);
    }

    [Authorize(Permissions.Departamentos.AdicionarFavorito)]
    [HttpPut("{id:guid}/favorito")]
    public async Task<IActionResult> AdicionarDepartamentoFavorito([FromRoute] Guid id, CancellationToken cancellationToken)
    {
        var adicionado = await _sender.Send(new AdicionarDepartamentoFavoritoRequest(id), cancellationToken);
        return adicionado ? NoContent() : NotFound();
    }

    [Authorize(Permissions.Departamentos.RemoverFavorito)]
    [HttpDelete("{id:guid}/favorito")]
    public async Task<IActionResult> RemoverDepartamentoFavorito([FromRoute] Guid id, CancellationToken cancellationToken)
    {
        await _sender.Send(new RemoverDepartamentoFavoritoRequest(id), cancellationToken);
        return NoContent();
    }

    [Authorize(Permissions.Departamentos.Atualizar)]
    [HttpPut("update_departamento")]
    public async Task<IActionResult> UpdateDepartamento(
        [FromBody] UpdateDepartamentoRequest request)
    {
        var result = await _sender.Send(request);
        return Ok(result);
    }

    [Authorize(Permissions.Departamentos.Excluir)]
    [MapaMentalExceptionFilter]
    [HttpDelete("delete_departamento/{id:guid}")]
    public async Task<IActionResult> DeleteDepartamento([FromRoute] Guid id)
    {
        await _sender.Send(new DeleteDepartamentoRequest(id));
        return NoContent();
    }

    [Authorize(Permissions.Departamentos.ListarParaProcedimento)]
    [HttpGet("get_departamentos_para_procedimento")]
    public async Task<IActionResult> GetDepartamentosParaProcedimento()
    {
        var result = await _sender.Send(new GetDepartamentosParaProcedimentoRequest());

        return Ok(result);
    }

}
