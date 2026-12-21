using MediatR;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.ProcedimentoAprovacoes;

public sealed record ConsultarAprovacaoProcedimento(Guid Id) : IRequest<EstadoAprovacaoProcedimento>;
public sealed record EnviarProcedimento(Guid Id, long Versao, EncaminhamentoRevisao? Encaminhamento) : IRequest<EstadoAprovacaoProcedimento>;
public sealed record DecidirAprovacaoProcedimento(Guid Id, long Versao, bool Aprovar, string? Parecer)
    : IRequest<EstadoAprovacaoProcedimento>;
public sealed record PublicarProcedimentoAprovado(Guid Id, long Versao) : IRequest;

public enum EncaminhamentoRevisao { Aprovacao, Autoaprovar, Admin }
public enum SituacaoAprovacaoProcedimento { SemRascunho, Rascunho, EmAprovacao, Aprovada, Reprovada }

public sealed record DepartamentoEmAprovacao(Guid Id, string Nome, bool Aprovado, bool AprovacaoAutomatica);
public sealed record EstadoAprovacaoProcedimento(long Versao, SituacaoAprovacaoProcedimento Situacao, string? Parecer,
    IReadOnlyList<DepartamentoEmAprovacao> Departamentos, bool PodeEnviar, bool PodeDecidir, bool PodePublicar,
    bool PodeAutoaprovar = false, bool PodeEncaminharAdmin = false, bool SomenteAdmin = false);

public sealed record GestorDaRevisao(Guid UsuarioId, Guid RoleId, string Selo, IReadOnlySet<Guid> Departamentos, bool Admin);

public interface IProcedimentoAprovacaoRepository
{
    Task<ProcedimentoAprovacao?> ObterAsync(Guid procedimentoId, long versao, CancellationToken ct);
    Task<IReadOnlyList<GestorDaRevisao>> GestoresAsync(IReadOnlyCollection<Guid> departamentos, CancellationToken ct);
    Task<ContentAccess?> AcessoAsync(Guid usuarioId, string permissao, CancellationToken ct);
    void Adicionar(ProcedimentoAprovacao aprovacao);
    Task<T> ExecutarAsync<T>(Guid id, Func<Task<T>> acao, CancellationToken ct);
}
