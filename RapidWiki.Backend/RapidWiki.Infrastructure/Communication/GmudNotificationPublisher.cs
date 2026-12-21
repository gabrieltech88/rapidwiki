using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Gmuds;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Infrastructure.Communication;

internal static class GmudNotificationPublisher
{
    internal static async Task StageAsync(RapidWikiDbContext db, Gmud gmud, GmudNotificationChange change,
        bool sending, CancellationToken ct)
    {
        var requesterIsManager = sending && await (
            from membership in db.UserRoles
            join claim in db.RoleClaims on membership.RoleId equals claim.RoleId
            where membership.UserId == gmud.SolicitanteId && claim.ClaimType == Permissions.LevelClaim &&
                claim.ClaimValue == "gestor"
            select membership.UserId).AnyAsync(ct);

        var now = DateTime.UtcNow;
        var plan = change.Plan(gmud, now, requesterIsManager);
        if (plan.CancelValidation || plan.CancelReminders)
        {
            await db.Set<OutboxEvent>()
                .Where(item => item.ResourceId == gmud.Id && !item.Cancelled &&
                    ((plan.CancelValidation && item.ResourceKind == GmudCommunication.ValidationKind) ||
                     (plan.CancelReminders && item.ResourceKind == GmudCommunication.ReminderKind)))
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.Cancelled, true), ct);
        }

        var departamentos = plan.Events.SelectMany(item => item.DepartamentoIds).Distinct().ToArray();
        var membros = departamentos.Length == 0
            ? []
            : await db.Departamentos.Where(item => departamentos.Contains(item.Id))
                .SelectMany(item => item.Usuarios.Select(usuario => new { DepartamentoId = item.Id, UsuarioId = usuario.Id }))
                .ToListAsync(ct);
        var porDepartamento = membros.ToLookup(item => item.DepartamentoId, item => item.UsuarioId);

        foreach (var item in plan.Events)
        {
            var destinatarios = item.Recipients.Concat(item.DepartamentoIds.SelectMany(id => porDepartamento[id]));
            CommunicationStore.EnqueueExplicit(db, new(item.Kind, gmud.Id), item.Content, destinatarios,
                now, item.AvailableAt, item.ExpiresAt);
        }
    }
}
