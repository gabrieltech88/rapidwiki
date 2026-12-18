using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Services;

namespace RapidWiki.Infrastructure.Avisos;

internal class AvisoNotificationAccess(RapidWikiDbContext db, RoleAccess roles) : ICommunicationResourceAccess
{
    internal const string Kind = "AvisoManual";
    public virtual string ResourceKind => Kind;
    public virtual bool IncludeAdministrators => true;

    public async Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken ct) =>
        await roles.AllowsUserAsync(userId, Permissions.Comunicacao.ConsultarAvisos, ct) &&
        await db.Set<Aviso>().AnyAsync(item => item.Id == resourceId && item.PublicadoEm != null &&
            (item.Destinatarios.Any(dest => dest.UsuarioId == userId) ||
             IncludeAdministrators && db.UserRoles.Any(vinculo => vinculo.UserId == userId &&
                 db.Roles.Any(role => role.Id == vinculo.RoleId && role.NormalizedName == "ADMIN"))), ct);

    public string GetNotificationPath(Guid resourceId) => $"/avisos/{resourceId}";
}

internal sealed class AvisoRevisaoNotificationAccess(RapidWikiDbContext db, RoleAccess roles)
    : AvisoNotificationAccess(db, roles)
{
    internal const string Revisao = "AvisoManualRevisao";
    public override string ResourceKind => Revisao;
    public override bool IncludeAdministrators => false;
}
