using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.GetProcedimentosRequest;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.Interfaces;

public interface IProcedimentoRepository : IRepository<Procedimento>
{
    Task<GetProcedimentosResult> GetPagedByUserAsync(ContentAccess acesso, int page, string? search, Guid? departamentoId, StatusProcedimento? status, CancellationToken cancellationToken = default);
    Task<Procedimento?> GetByIdByUserAsync(Guid procedimentoId, ContentAccess acesso, CancellationToken cancellationToken = default);
    Task<Procedimento?> GetByIdForUpdateAsync(Guid procedimentoId, ContentAccess acesso, CancellationToken cancellationToken = default);
}