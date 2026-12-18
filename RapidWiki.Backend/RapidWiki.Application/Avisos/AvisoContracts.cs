using RapidWiki.Application.Common.Authorization;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Avisos;

public sealed record PublicoAviso(bool Geral, Guid[] Departamentos, Guid[] Cargos,
    Guid[] Incluidos, Guid[] Excluidos)
{
    public IEnumerable<Guid> Resolver(IEnumerable<Guid> filtrados, IEnumerable<Guid> ativos) =>
        filtrados.Union(Incluidos.Intersect(ativos)).Except(Excluidos);
}

public sealed record AvisoInput(string Titulo, string Conteudo, Guid CategoriaId, PrioridadeAviso Prioridade,
    PublicoAviso Publico, RecursoAviso? RecursoTipo, Guid? RecursoId, DateTimeOffset? AgendadoPara,
    bool RequerCiencia = false, int? Versao = null);

public enum AbaAvisos { Recentes, Historico, Gerenciar, Pendentes }
public sealed record ConsultaAvisos(AbaAvisos Aba, string? Busca, Guid? CategoriaId, PrioridadeAviso? Prioridade, int Pagina);

public sealed record OpcaoAviso(Guid Id, string Nome);
public sealed record PessoaAviso(Guid Id, string Nome, Guid[] Departamentos, Guid[] Cargos);
public sealed record OpcoesAviso(OpcaoAviso[] Categorias, OpcaoAviso[] Departamentos, OpcaoAviso[] Cargos, PessoaAviso[] Pessoas);
public sealed record AvisoResumo(Guid Id, string Titulo, Guid CategoriaId, string Categoria, PrioridadeAviso Prioridade,
    string Autor, DateTime CriadoEm, DateTime? PublicadoEm, DateTime? AgendadoPara, bool Geral, bool Fixado,
    bool PodeGerenciar, bool PodeFixar, string? FalhaAgendamento, int Versao, bool RequerCiencia, bool CienciaPendente);
public sealed record AvisoDetalhe(AvisoResumo Resumo, string Conteudo, string? RecursoPath, AvisoInput? Edicao,
    bool Destinatario, bool PodeConsultarIndicadores);
public sealed record PaginaAvisos(IReadOnlyList<AvisoResumo> Itens, bool TemProxima, IReadOnlyList<OpcaoAviso> Categorias);

public sealed class AvisoInvalidoException(string mensagem) : Exception(mensagem);

public interface IAvisoRepository
{
    Task<PaginaAvisos> ListarAsync(ContentAccess acesso, ConsultaAvisos consulta, bool podeGerenciar, CancellationToken ct);
    Task<AvisoDetalhe?> ObterAsync(ContentAccess acesso, Guid id, bool podeGerenciar, CancellationToken ct,
        bool podeConsultarIndicadores = false);
    Task<OpcoesAviso> OpcoesAsync(CancellationToken ct);
    Task<Guid?> SalvarAsync(ContentAccess acesso, Guid? id, AvisoInput input, CancellationToken ct);
    Task<bool> PublicarAsync(ContentAccess acesso, Guid id, CancellationToken ct);
    Task<bool> FixarAsync(ContentAccess acesso, Guid id, bool fixado, CancellationToken ct);
    Task<bool> ExcluirAsync(ContentAccess acesso, Guid id, CancellationToken ct);
    Task<bool> RegistrarCienciaAsync(Guid usuarioId, Guid id, int versao, bool confirmar, OrigemCiencia origem, CancellationToken ct);
    Task<IReadOnlyList<VersaoAvisoResumo>?> VersoesAsync(ContentAccess acesso, bool podeAuditar, Guid id, CancellationToken ct);
    Task<IndicadoresAviso?> IndicadoresAsync(ContentAccess acesso, bool podeAuditar, Guid id, int versao, int pagina, CancellationToken ct);
    Task<HistoricoCiencia?> HistoricoAsync(ContentAccess acesso, bool podeAuditar, Guid id, Guid destinatario, CancellationToken ct);
}
