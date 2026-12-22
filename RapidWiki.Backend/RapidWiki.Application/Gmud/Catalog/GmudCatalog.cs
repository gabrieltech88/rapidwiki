using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.Gmuds;

public sealed record GmudCatalogOptionDto(Guid Id, string Nome, bool Ativa, bool HaveraIndisponibilidade, bool ImpactaClientes)
{
    public static GmudCatalogOptionDto De(GmudCatalogOption item) =>
        new(item.Id, item.Nome, item.Ativa, item.HaveraIndisponibilidade, item.ImpactaClientes);
}

public sealed record GmudCatalogDto(GmudCatalogOptionDto[] Ambientes, GmudCatalogOptionDto[] Impactos,
    IReadOnlyList<GmudTipoCatalogoDto> Tipos, IReadOnlyList<GmudDepartamentoDto> Departamentos);
public sealed record GmudDepartamentoDto(Guid Id, string Nome);
public sealed record GmudEnvironmentDto(Guid Id, string Nome);
public sealed record GmudCatalogSelection(IReadOnlyList<Guid>? AmbienteIds, Guid? ImpactoId,
    bool ImpactoInformado, IReadOnlyList<string> Nomes, bool HaveraIndisponibilidade, bool ImpactaClientes);

public interface IGmudCatalogRepository
{
    Task<IReadOnlyList<GmudTipoCatalogoDto>> ListarTiposAsync(CancellationToken ct);
    Task<GmudTipoCatalogo?> ObterTipoAsync(TipoGmud id, CancellationToken ct);
    Task<IReadOnlyList<GmudDepartamentoDto>> ListarDepartamentosAsync(CancellationToken ct);
    Task<IReadOnlyList<GmudCatalogOption>> ListarAsync(GmudCatalogKind? tipo, bool apenasAtivos, CancellationToken ct);
    Task<IReadOnlyList<string>> ListarNomesAmbientesAsync(bool historico, CancellationToken ct);
    Task<GmudCatalogOption?> ObterAsync(GmudCatalogKind tipo, Guid id, CancellationToken ct);
    void Adicionar(GmudCatalogOption item);
    void Remover(GmudCatalogOption item);
    Task SalvarAsync(CancellationToken ct);
}

public sealed record ListarCatalogoGmudRequest(GmudCatalogKind? Tipo = null) : IRequest<GmudCatalogDto>;
public sealed class ListarCatalogoGmudHandler(IGmudCatalogRepository repository)
    : IRequestHandler<ListarCatalogoGmudRequest, GmudCatalogDto>
{
    public async Task<GmudCatalogDto> Handle(ListarCatalogoGmudRequest request, CancellationToken ct)
    {
        var items = await repository.ListarAsync(request.Tipo, request.Tipo is null, ct);
        GmudCatalogOptionDto[] DoTipo(GmudCatalogKind tipo) =>
            items.Where(item => item.Tipo == tipo).Select(GmudCatalogOptionDto.De).ToArray();
        return new(DoTipo(GmudCatalogKind.Ambiente), DoTipo(GmudCatalogKind.Impacto),
            request.Tipo is null ? await repository.ListarTiposAsync(ct) : [],
            request.Tipo is null ? await repository.ListarDepartamentosAsync(ct) : []);
    }
}

public sealed record SalvarOpcaoGmudRequest(GmudCatalogKind Tipo, Guid? Id, string Nome,
    bool HaveraIndisponibilidade, bool ImpactaClientes) : IRequest<GmudCatalogOptionDto?>;
public sealed class SalvarOpcaoGmudHandler(IGmudCatalogRepository repository)
    : IRequestHandler<SalvarOpcaoGmudRequest, GmudCatalogOptionDto?>
{
    public async Task<GmudCatalogOptionDto?> Handle(SalvarOpcaoGmudRequest request, CancellationToken ct)
    {
        GmudCatalogOption item;
        if (request.Id is { } id)
        {
            var atual = await repository.ObterAsync(request.Tipo, id, ct);
            if (atual is null)
                return null;
            atual.Atualizar(request.Nome, request.HaveraIndisponibilidade, request.ImpactaClientes);
            item = atual;
        }
        else
        {
            item = new(request.Tipo, request.Nome, request.HaveraIndisponibilidade, request.ImpactaClientes);
            repository.Adicionar(item);
        }
        await repository.SalvarAsync(ct);
        return GmudCatalogOptionDto.De(item);
    }
}

public sealed record StatusOpcaoGmudRequest(GmudCatalogKind Tipo, Guid Id, bool Ativa) : IRequest<GmudCatalogOptionDto?>;
public sealed class StatusOpcaoGmudHandler(IGmudCatalogRepository repository)
    : IRequestHandler<StatusOpcaoGmudRequest, GmudCatalogOptionDto?>
{
    public async Task<GmudCatalogOptionDto?> Handle(StatusOpcaoGmudRequest request, CancellationToken ct)
    {
        var item = await repository.ObterAsync(request.Tipo, request.Id, ct);
        if (item is null)
            return null;
        item.DefinirStatus(request.Ativa);
        await repository.SalvarAsync(ct);
        return GmudCatalogOptionDto.De(item);
    }
}

public sealed record ExcluirOpcaoGmudRequest(GmudCatalogKind Tipo, Guid Id) : IRequest<bool>;
public sealed class ExcluirOpcaoGmudHandler(IGmudCatalogRepository repository)
    : IRequestHandler<ExcluirOpcaoGmudRequest, bool>
{
    public async Task<bool> Handle(ExcluirOpcaoGmudRequest request, CancellationToken ct)
    {
        var item = await repository.ObterAsync(request.Tipo, request.Id, ct);
        if (item is null)
            return false;
        repository.Remover(item);
        await repository.SalvarAsync(ct);
        return true;
    }
}
