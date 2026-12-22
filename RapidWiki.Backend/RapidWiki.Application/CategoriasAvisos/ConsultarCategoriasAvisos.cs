using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.CategoriasAvisos;

public sealed record CategoriaAvisoDto(Guid Id, string Nome, bool Ativa)
{
    internal static CategoriaAvisoDto De(CategoriaAviso categoria) =>
        new(categoria.Id, categoria.Nome, categoria.Ativa);
}

public sealed record ListarCategoriasAvisosRequest : IRequest<IReadOnlyList<CategoriaAvisoDto>>;

public sealed class ListarCategoriasAvisosHandler(ICategoriaAvisoRepository repository)
    : IRequestHandler<ListarCategoriasAvisosRequest, IReadOnlyList<CategoriaAvisoDto>>
{
    public async Task<IReadOnlyList<CategoriaAvisoDto>> Handle(ListarCategoriasAvisosRequest request, CancellationToken ct) =>
        (await repository.ListarAsync(ct)).Select(CategoriaAvisoDto.De).ToArray();
}

public sealed record ObterCategoriaAvisoRequest(Guid Id) : IRequest<CategoriaAvisoDto?>;

public sealed class ObterCategoriaAvisoHandler(ICategoriaAvisoRepository repository)
    : IRequestHandler<ObterCategoriaAvisoRequest, CategoriaAvisoDto?>
{
    public async Task<CategoriaAvisoDto?> Handle(ObterCategoriaAvisoRequest request, CancellationToken ct)
    {
        var categoria = await repository.ObterAsync(request.Id, ct);
        return categoria is null ? null : CategoriaAvisoDto.De(categoria);
    }
}
