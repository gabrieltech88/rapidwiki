using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Gmuds;
using RapidWiki.Domain.Enums;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Services;

namespace RapidWiki.Infrastructure.Communication;

internal class GmudNotificationAccess(RapidWikiDbContext db, RoleAccess roles) : ICommunicationResourceAccess
{
    protected RapidWikiDbContext Db { get; } = db;

    public virtual string ResourceKind => GmudCommunication.NotificationKind;

    public async Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken ct) =>
        await roles.AllowsUserAsync(userId, Permissions.Gmuds.Consultar, ct) &&
        await Db.Gmuds.AnyAsync(gmud => gmud.Id == resourceId, ct);

    public virtual Task<bool> CanDeliverAsync(Guid userId, Guid resourceId, CommunicationChannel channel, CancellationToken ct) =>
        CanReadAsync(userId, resourceId, ct);

    public string GetNotificationPath(Guid resourceId) => $"/gmuds/{resourceId}";
    public string GetEmailPath(Guid resourceId) => GetNotificationPath(resourceId);
}

internal sealed class GmudReminderAccess(RapidWikiDbContext db, RoleAccess roles) : GmudNotificationAccess(db, roles)
{
    public override string ResourceKind => GmudCommunication.ReminderKind;
}

internal sealed class GmudValidationAccess(RapidWikiDbContext db, RoleAccess roles) : GmudNotificationAccess(db, roles)
{
    public override string ResourceKind => GmudCommunication.ValidationKind;

    public override async Task<bool> CanDeliverAsync(Guid userId, Guid resourceId, CommunicationChannel channel, CancellationToken ct) =>
        await CanReadAsync(userId, resourceId, ct) &&
        (channel == CommunicationChannel.Internal ||
            await Db.Gmuds.AnyAsync(gmud => gmud.Id == resourceId && gmud.Status == StatusGmud.EmValidacao &&
                (gmud.GestoresEnvolvidos.Any(gestor => gestor.UsuarioId == userId) ||
                 gmud.SolicitanteId == userId ||
                 gmud.Validadores.Any(validador => validador.UsuarioId == userId &&
                     validador.StatusValidacao == StatusValidacao.Pendente)), ct));
}

internal sealed class GmudFinalValidationAccess(RapidWikiDbContext db, RoleAccess roles) : GmudNotificationAccess(db, roles)
{
    public override string ResourceKind => GmudCommunication.FinalValidationKind;

    public override async Task<bool> CanDeliverAsync(Guid userId, Guid resourceId, CommunicationChannel channel, CancellationToken ct) =>
        await CanReadAsync(userId, resourceId, ct) &&
        (channel == CommunicationChannel.Internal ||
            await Db.Gmuds.AnyAsync(gmud => gmud.Id == resourceId && gmud.Status == StatusGmud.ValidacaoExecucao &&
                gmud.Validadores.Any(validador => validador.UsuarioId == userId &&
                    validador.StatusAvaliacao == StatusAvaliacao.Pendente), ct));
}
