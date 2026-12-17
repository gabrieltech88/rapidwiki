using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.MapasMentais;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Interfaces;

public interface IMapaMentalRepository
{
    Task<MapaMental?> ConsultarPublicadoAsync(Guid id, ContentAccess acesso, CancellationToken ct);
    Task<MapaMental?> ConsultarParaEdicaoAsync(Guid id, ContentAccess acesso, bool rastrear, CancellationToken ct);
    Task<PaginaMapasMentais> ListarAsync(ListarMapasMentais filtro, ContentAccess acesso, CancellationToken ct);
    Task<IReadOnlyList<Departamento>> ObterDepartamentosAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<HashSet<Guid>> ObterDepartamentosDoUsuarioAsync(Guid usuarioId, CancellationToken ct);
    Task<HashSet<Guid>> ObterProcedimentosPublicadosAcessiveisAsync(ContentAccess acesso,
        IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task AdicionarAsync(MapaMental mapa, CancellationToken ct);
    void Excluir(MapaMental mapa);
    Task SalvarAsync(CancellationToken ct);
    Task<EditorColaborativo?> ObterEditorAsync(Guid usuarioId, CancellationToken ct);
    Task<MapaMentalOperacao?> ObterOperacaoAsync(Guid mapa, Guid revisao, Guid operacao, CancellationToken ct);
    void RegistrarOperacao(MapaMentalOperacao operacao);
}
