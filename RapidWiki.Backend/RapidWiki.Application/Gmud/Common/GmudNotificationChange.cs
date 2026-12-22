using System.Globalization;
using RapidWiki.Application.Communication;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.Gmuds;

public sealed record GmudNotification(
    string Kind, CommunicationContent Content, IEnumerable<Guid> Recipients,
    Guid[] DepartamentoIds, DateTime? AvailableAt = null, DateTime? ExpiresAt = null);

public sealed record GmudNotificationPlan(GmudNotification[] Events, bool CancelValidation, bool CancelReminders);

public sealed class GmudNotificationChange(Gmud before)
{
    private readonly HashSet<Guid> _history = before.Historico.Select(item => item.Id).ToHashSet();
    private readonly Guid[] _departamentos = before.DepartamentosImpactados.Select(item => item.Id).ToArray();
    private readonly Guid[] _participants = Participants(before).Distinct().ToArray();
    private readonly HashSet<(int, string, Guid?)> _steps =
        before.Passos.Select(step => (step.Ordem, step.Descricao, step.ResponsavelUsuarioId)).ToHashSet();

    public GmudNotificationPlan Plan(Gmud gmud, DateTime now, bool requesterIsManager)
    {
        var changes = gmud.Historico.Where(item => !_history.Contains(item.Id)).Select(item => item.Acao).ToHashSet();
        if (gmud.Codigo is not { } code)
            return new([], false, false);

        var all = Participants(gmud).Distinct().ToArray();
        var departamentos = gmud.DepartamentosImpactados.Select(item => item.Id).ToArray();
        var notifications = new List<GmudNotification>();
        var resubmitted = changes.Contains(AcaoGmud.Enviada);
        var amended = changes.Contains(AcaoGmud.AlteradaAposAprovacao);
        var started = changes.Contains(AcaoGmud.ExecucaoIniciada);
        var approved = changes.Contains(AcaoGmud.Aprovada);
        var returned = changes.Contains(AcaoGmud.Devolvida);
        var cancelled = changes.Contains(AcaoGmud.Cancelada);
        var ended = changes.Contains(AcaoGmud.ExecucaoEncerrada);

        void Add(string subject, string detail, IEnumerable<Guid> recipients, string kind = GmudCommunication.NotificationKind,
            DateTime? availableAt = null, DateTime? expiresAt = null, Guid[]? departamentoIds = null)
        {
            var text = $"GMUD: {gmud.Titulo} ({code})\nSolicitante: {gmud.Solicitante.Nome}\n{detail}";
            if (gmud.InicioPrevisto is { } start)
            {
                var brasilia = TimeZoneInfo.ConvertTimeFromUtc(start,
                    TimeZoneInfo.FindSystemTimeZoneById(GmudSuporte.FusoHorarioDaEmpresa));
                text += $"\nInício previsto: {brasilia.ToString("dd/MM/yyyy 'às' HH:mm", CultureInfo.InvariantCulture)} (horário de Brasília)";
            }

            notifications.Add(new(kind, new CommunicationContent($"{code} — {subject}", text),
                recipients.Distinct().ToArray(), departamentoIds ?? [], availableAt, expiresAt));
        }

        if (resubmitted)
        {
            var validatorsAndManagers = gmud.Validadores.Select(item => item.UsuarioId)
                .Concat(gmud.GestoresEnvolvidos.Select(item => item.UsuarioId));
            if (requesterIsManager)
                validatorsAndManagers = validatorsAndManagers.Append(gmud.SolicitanteId);
            Add("Validação pendente", "Status: validação pendente", validatorsAndManagers, GmudCommunication.ValidationKind);
        }

        if (returned)
            Add("Devolvida para ajustes", "O plano retornou ao solicitante. Consulte a validação na GMUD.", [gmud.SolicitanteId]);
        if (amended)
            Add("Plano alterado", "A GMUD retornou para validação após uma alteração no plano.",
                _participants.Concat(all), departamentoIds: _departamentos.Union(departamentos).ToArray());

        if (approved)
        {
            Add("Aprovada", "A mudança foi aprovada.", all, departamentoIds: departamentos);
            if (gmud.Status == StatusGmud.Aprovada && gmud.InicioPrevisto is { } start)
            {
                foreach (var (lead, label) in new[] { (TimeSpan.FromDays(1), "1 dia"), (TimeSpan.FromHours(1), "1 hora") })
                {
                    var due = start - lead;
                    if (due > now)
                        Add($"Lembrete de {label}", $"A janela da mudança está prevista para começar em {label}.",
                            all, GmudCommunication.ReminderKind, due, start, departamentos);
                }
            }
        }

        if (started)
            Add("Execução iniciada", "A janela de execução está aberta.", all, departamentoIds: departamentos);

        if (resubmitted || amended || started)
        {
            foreach (var step in gmud.PassosExecucao)
            {
                if (step.ResponsavelUsuarioId is not { } owner || step.Status != StatusPassoGmud.Pendente ||
                    (amended && _steps.Contains((step.Ordem, step.Descricao, owner))))
                    continue;

                Add(started ? "Passo disponível" : "Passo atribuído",
                    started ? $"O passo {step.Ordem} está disponível na execução." : $"Você é responsável pelo passo {step.Ordem}.",
                    [owner]);
            }
        }

        if (ended)
        {
            Add("Execução encerrada", "A janela de execução foi encerrada.", all, departamentoIds: departamentos);
            var pending = gmud.Validadores.Where(item => item.StatusAvaliacao == StatusAvaliacao.Pendente)
                .Select(item => item.UsuarioId).ToArray();
            if (pending.Length > 0)
                Add("Validação final pendente", "Registre sua avaliação da execução.", pending, GmudCommunication.FinalValidationKind);
        }

        if (changes.Contains(AcaoGmud.Concluida))
            Add("Concluída", "A GMUD foi concluída.", all, departamentoIds: departamentos);
        if (cancelled)
            Add("Cancelada", "A GMUD foi cancelada. Consulte o motivo no histórico.", all, departamentoIds: departamentos);

        return new(notifications.ToArray(), resubmitted || approved || returned || amended || started || cancelled,
            approved && gmud.Status == StatusGmud.Aprovada || amended || started || cancelled);
    }

    private static IEnumerable<Guid> Participants(Gmud gmud)
    {
        yield return gmud.SolicitanteId;
        if (gmud.ResponsavelTecnicoId is { } technical) yield return technical;
        if (gmud.AprovadorId is { } approver) yield return approver;
        foreach (var item in gmud.Executores) yield return item.UsuarioId;
        foreach (var item in gmud.Validadores) yield return item.UsuarioId;
        foreach (var item in gmud.GestoresEnvolvidos) yield return item.UsuarioId;
        foreach (var step in gmud.Passos)
            if (step.ResponsavelUsuarioId is { } owner) yield return owner;
        foreach (var item in gmud.Comunicacoes)
            if (item.UsuarioId is { } recipient) yield return recipient;
    }
}
