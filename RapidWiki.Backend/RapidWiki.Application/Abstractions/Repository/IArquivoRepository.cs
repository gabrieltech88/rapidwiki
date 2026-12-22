using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.GetArquivos;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Interfaces;

public interface IArquivoRepository : IRepository<Arquivo>
{
    Task<GetArquivosResult> GetPagedByUserAsync(ContentAccess acesso, int page, string? search, Guid? departamentoId, CancellationToken cancellationToken = default);
    Task<Arquivo?> GetAccessibleByIdAsync(Guid arquivoId, ContentAccess acesso, CancellationToken cancellationToken = default);
}