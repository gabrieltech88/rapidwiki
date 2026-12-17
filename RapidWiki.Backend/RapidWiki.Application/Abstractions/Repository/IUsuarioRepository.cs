using RapidWiki.Application.Gmuds;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

public interface IUsuarioRepository : IRepository<Usuario>
{
    Task<Usuario?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);
    Task<(IReadOnlyCollection<Usuario> Items, int TotalItems)> GetPagedAsync(int page,string? search,int pageSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Usuários com login ativo, ordenados por nome, indicando quem tem perfil Editor ou Admin.
    /// </summary>
    Task<IReadOnlyList<UsuarioGmudDto>> GetAtivosGmudAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Dos IDs informados, devolve os que pertencem a usuários com login ativo.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetIdsAtivosAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Dos IDs informados, devolve os de usuários com login ativo e perfil Editor ou Admin.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetIdsGestoresAtivosAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Dos IDs informados, devolve os de usuários ativos cuja role tem nível Gestor.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetIdsNivelGestorAtivosAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
}
