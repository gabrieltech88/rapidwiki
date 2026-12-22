using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.GetRascunhos;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Interfaces;

public interface IProcedimentoRascunhoRepository
{
    Task<ProcedimentoRascunho?> GetByProcedimentoIdAsync(Guid procedimentoId, CancellationToken cancellationToken = default);
    Task<ProcedimentoRascunho?> GetByProcedimentoIdByUserAsync(Guid procedimentoId, ContentAccess acesso, CancellationToken cancellationToken = default);
    Task<ProcedimentoRascunho?> ObterParaAprovacaoAsync(Guid id, ContentAccess acesso, CancellationToken ct);
    Task CreateAsync(ProcedimentoRascunho rascunho, CancellationToken cancellationToken = default);
    Task<GetRascunhosResult> GetPagedAsync(ContentAccess acesso, int page, string? search, CancellationToken cancellationToken = default);
    void Delete(ProcedimentoRascunho rascunho);
}
