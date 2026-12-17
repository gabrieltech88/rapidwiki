using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Gmuds;
using RapidWiki.Domain.Enums;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Services;

namespace RapidWiki.Infrastructure.Communication;

internal sealed class GmudInitialValidationAccess(RapidWikiDbContext db, RoleAccess roles) : ICommunicationResourceAccess
{
    public string ResourceKind => GmudCommunication.ResourceKind;

    public async Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken cancellationToken) =>
        await roles.AllowsUserAsync(userId, Permissions.Gmuds.Consultar, cancellationToken) &&
        await db.Gmuds.AnyAsync(gmud => gmud.Id == resourceId && gmud.Status == StatusGmud.EmValidacao &&
            !gmud.Historico.Any(item => item.Acao == AcaoGmud.Devolvida || item.Acao == AcaoGmud.AlteradaAposAprovacao) &&
            gmud.Validadores.Any(validador => validador.UsuarioId == userId &&
                validador.StatusValidacao == StatusValidacao.Pendente), cancellationToken);

    public string GetEmailPath(Guid resourceId) => $"/gmuds/{resourceId}";
}
