using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Communication;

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

internal sealed class AvisoAutomaticoNotificationAccess(RapidWikiDbContext db, RoleAccess roles,
    ProcedimentoPublicacaoAccess procedimentos, MapaPublicadoAccess mapas, ArquivoDisponivelAccess arquivos)
    : ICommunicationResourceAccess
{
    internal const string Kind = "AvisoAutomatico";
    public string ResourceKind => Kind;

    public async Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken ct)
    {
        if (!await roles.AllowsUserAsync(userId, Permissions.Comunicacao.ConsultarAvisos, ct))
            return false;

        var aviso = await db.Set<Aviso>().Where(item => item.Id == resourceId && item.Automatico &&
                item.PublicadoEm != null && item.Destinatarios.Any(dest => dest.UsuarioId == userId))
            .Select(item => new { item.RecursoTipo, item.RecursoId }).SingleOrDefaultAsync(ct);
        if (aviso?.RecursoId is not { } id)
            return false;

        ICommunicationResourceAccess? politica = aviso.RecursoTipo switch
        {
            RecursoAviso.Procedimento => procedimentos,
            RecursoAviso.MapaMental => mapas,
            RecursoAviso.Arquivo => arquivos,
            _ => null
        };
        return politica is not null && await politica.CanReadAsync(userId, id, ct);
    }

    public string GetNotificationPath(Guid resourceId) => $"/avisos/{resourceId}";
}
