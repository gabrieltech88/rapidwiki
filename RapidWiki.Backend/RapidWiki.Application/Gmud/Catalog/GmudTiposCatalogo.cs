using MediatR;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.Gmuds;

public sealed record GmudTipoCatalogoDto(TipoGmud Id, string Nome, string Descricao, bool Ativa)
{
    public static GmudTipoCatalogoDto De(GmudTipoCatalogo item) => new(item.Id, item.Nome, item.Descricao, item.Ativa);
}

public sealed record ListarTiposGmudRequest : IRequest<IReadOnlyList<GmudTipoCatalogoDto>>;
public sealed class ListarTiposGmudHandler(IGmudCatalogRepository repository)
    : IRequestHandler<ListarTiposGmudRequest, IReadOnlyList<GmudTipoCatalogoDto>>
{
    public Task<IReadOnlyList<GmudTipoCatalogoDto>> Handle(ListarTiposGmudRequest request, CancellationToken ct) =>
        repository.ListarTiposAsync(ct);
}

public sealed record AtualizarTipoGmudRequest(TipoGmud Id, string Nome, string? Descricao)
    : IRequest<GmudTipoCatalogoDto?>;
public sealed class AtualizarTipoGmudHandler(IGmudCatalogRepository repository)
    : IRequestHandler<AtualizarTipoGmudRequest, GmudTipoCatalogoDto?>
{
    public async Task<GmudTipoCatalogoDto?> Handle(AtualizarTipoGmudRequest request, CancellationToken ct)
    {
        var item = await repository.ObterTipoAsync(request.Id, ct);
        if (item is null)
            return null;

        item.Atualizar(request.Nome, request.Descricao);
        await repository.SalvarAsync(ct);
        return GmudTipoCatalogoDto.De(item);
    }
}

public sealed record StatusTipoGmudRequest(TipoGmud Id, bool Ativa) : IRequest<GmudTipoCatalogoDto?>;
public sealed class StatusTipoGmudHandler(IGmudCatalogRepository repository)
    : IRequestHandler<StatusTipoGmudRequest, GmudTipoCatalogoDto?>
{
    public async Task<GmudTipoCatalogoDto?> Handle(StatusTipoGmudRequest request, CancellationToken ct)
    {
        var item = await repository.ObterTipoAsync(request.Id, ct);
        if (item is null)
            return null;

        item.DefinirStatus(request.Ativa);
        await repository.SalvarAsync(ct);
        return GmudTipoCatalogoDto.De(item);
    }
}
