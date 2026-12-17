using System.ComponentModel.DataAnnotations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Gmuds;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Api.Controllers;

[ApiController]
[Route("app/v1/administracao/gmud/{tipo}")]
[Authorize(Roles = "Admin")]
public sealed class GmudCatalogController(ISender sender, IAuthorizationService authorization) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(GmudCatalogKind tipo, CancellationToken ct)
    {
        if (!await PodeGerenciar(tipo)) return Forbid();
        var items = await sender.Send(new ListarCatalogoGmudRequest(tipo), ct);
        return Ok(tipo == GmudCatalogKind.Ambiente ? items.Ambientes : items.Impactos);
    }

    [HttpPost]
    public Task<IActionResult> Criar(GmudCatalogKind tipo, Opcao input, CancellationToken ct) =>
        Salvar(tipo, null, input, ct);

    [HttpPut("{id:guid}")]
    public Task<IActionResult> Atualizar(GmudCatalogKind tipo, Guid id, Opcao input, CancellationToken ct) =>
        Salvar(tipo, id, input, ct);

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> DefinirStatus(GmudCatalogKind tipo, Guid id, StatusOpcao input, CancellationToken ct)
    {
        if (!await PodeGerenciar(tipo)) return Forbid();
        var item = await sender.Send(new StatusOpcaoGmudRequest(tipo, id, input.Ativa.GetValueOrDefault()), ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(GmudCatalogKind tipo, Guid id, CancellationToken ct)
    {
        if (!await PodeGerenciar(tipo)) return Forbid();
        return await sender.Send(new ExcluirOpcaoGmudRequest(tipo, id), ct) ? NoContent() : NotFound();
    }

    private async Task<IActionResult> Salvar(GmudCatalogKind tipo, Guid? id, Opcao input, CancellationToken ct)
    {
        if (!await PodeGerenciar(tipo)) return Forbid();
        var item = await sender.Send(new SalvarOpcaoGmudRequest(tipo, id, input.Nome,
            input.HaveraIndisponibilidade, input.ImpactaClientes), ct);
        if (item is null) return NotFound();
        return id is null ? StatusCode(StatusCodes.Status201Created, item) : Ok(item);
    }

    private async Task<bool> PodeGerenciar(GmudCatalogKind tipo)
    {
        var policy = tipo switch
        {
            GmudCatalogKind.Ambiente => Permissions.Administracao.GerenciarAmbientesGmud,
            GmudCatalogKind.Impacto => Permissions.Administracao.GerenciarImpactosGmud,
            _ => null
        };
        return policy is not null && (await authorization.AuthorizeAsync(User, HttpContext, policy)).Succeeded;
    }

    public sealed record Opcao([Required, StringLength(GmudCatalogOption.NomeMaximo)] string Nome,
        bool HaveraIndisponibilidade, bool ImpactaClientes);
    public sealed record StatusOpcao([Required] bool? Ativa);
}
