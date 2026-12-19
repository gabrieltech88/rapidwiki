using RapidWiki.Application.Common.Authorization;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Avisos;

public interface IAvisoAutomatico
{
    Task RegistrarAsync(RecursoAviso tipo, Guid recursoId, IConteudoDepartamental conteudo,
        ContentAccess publicador, bool revisao, CancellationToken ct);
}
