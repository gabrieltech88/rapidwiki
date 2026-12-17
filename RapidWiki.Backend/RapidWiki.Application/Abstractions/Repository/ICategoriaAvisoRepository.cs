using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Interfaces;

public interface ICategoriaAvisoRepository
{
    Task<IReadOnlyList<CategoriaAviso>> ListarAsync(CancellationToken ct);
    Task<CategoriaAviso?> ObterAsync(Guid id, CancellationToken ct);
    void Adicionar(CategoriaAviso categoria);
    void Remover(CategoriaAviso categoria);
    Task SalvarAsync();
}
