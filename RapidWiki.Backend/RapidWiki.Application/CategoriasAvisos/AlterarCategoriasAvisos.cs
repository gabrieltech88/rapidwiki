using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.CategoriasAvisos;

public sealed record CriarCategoriaAvisoRequest(string Nome) : IRequest<CategoriaAvisoDto>;

public sealed class CriarCategoriaAvisoHandler(ICategoriaAvisoRepository repository)
    : IRequestHandler<CriarCategoriaAvisoRequest, CategoriaAvisoDto>
{
    public async Task<CategoriaAvisoDto> Handle(CriarCategoriaAvisoRequest request, CancellationToken ct)
    {
        var categoria = new CategoriaAviso(request.Nome);
        repository.Adicionar(categoria);
        await repository.SalvarAsync();
        return CategoriaAvisoDto.De(categoria);
    }
}

public sealed record RenomearCategoriaAvisoRequest(Guid Id, string Nome) : IRequest<CategoriaAvisoDto?>;

public sealed class RenomearCategoriaAvisoHandler(ICategoriaAvisoRepository repository)
    : IRequestHandler<RenomearCategoriaAvisoRequest, CategoriaAvisoDto?>
{
    public async Task<CategoriaAvisoDto?> Handle(RenomearCategoriaAvisoRequest request, CancellationToken ct)
    {
        var categoria = await repository.ObterAsync(request.Id, ct);
        if (categoria is null)
            return null;

        categoria.Renomear(request.Nome);
        await repository.SalvarAsync();
        return CategoriaAvisoDto.De(categoria);
    }
}

public sealed record DefinirStatusCategoriaAvisoRequest(Guid Id, bool Ativa) : IRequest<CategoriaAvisoDto?>;

public sealed class DefinirStatusCategoriaAvisoHandler(ICategoriaAvisoRepository repository)
    : IRequestHandler<DefinirStatusCategoriaAvisoRequest, CategoriaAvisoDto?>
{
    public async Task<CategoriaAvisoDto?> Handle(DefinirStatusCategoriaAvisoRequest request, CancellationToken ct)
    {
        var categoria = await repository.ObterAsync(request.Id, ct);
        if (categoria is null)
            return null;

        categoria.DefinirStatus(request.Ativa);
        await repository.SalvarAsync();
        return CategoriaAvisoDto.De(categoria);
    }
}

public sealed record ExcluirCategoriaAvisoRequest(Guid Id) : IRequest<bool>;

public sealed class ExcluirCategoriaAvisoHandler(ICategoriaAvisoRepository repository)
    : IRequestHandler<ExcluirCategoriaAvisoRequest, bool>
{
    public async Task<bool> Handle(ExcluirCategoriaAvisoRequest request, CancellationToken ct)
    {
        var categoria = await repository.ObterAsync(request.Id, ct);
        if (categoria is null)
            return false;

        repository.Remover(categoria);
        await repository.SalvarAsync();
        return true;
    }
}
