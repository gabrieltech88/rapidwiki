using System.Globalization;
using MediatR;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.EnviarGmud;

/// <summary>
/// Envia a GMUD normal para aprovação. O código é gerado no primeiro envio.
/// </summary>
public class EnviarGmudHandler : IRequestHandler<EnviarGmudRequest, Guid>
{
    private readonly ICurrentUser _currentUser;
    private readonly IGmudRepository _gmudRepository;
    private readonly ICommunicationOutbox _outbox;

    public EnviarGmudHandler(ICurrentUser currentUser, IGmudRepository gmudRepository, ICommunicationOutbox outbox)
    {
        _currentUser = currentUser;
        _gmudRepository = gmudRepository;
        _outbox = outbox;
    }

    public Task<Guid> Handle(EnviarGmudRequest request, CancellationToken cancellationToken)
    {
        return _gmudRepository.ConfirmarTransicaoAsync(request.Id, async gmud =>
        {
            var primeiroEnvio = gmud.Codigo is null;
            var codigo = gmud.Codigo ?? await GmudSuporte.ProximoCodigoAsync(_gmudRepository, cancellationToken);
            gmud.Enviar(_currentUser.Id, codigo);

            if (!primeiroEnvio)
                return;

            var texto = $"GMUD: {gmud.Titulo} ({codigo})\n" +
                $"Solicitante: {gmud.Solicitante.Nome}\n" +
                "Status: validação pendente";

            if (gmud.InicioPrevisto is { } inicio)
            {
                var brasilia = TimeZoneInfo.ConvertTimeFromUtc(inicio,
                    TimeZoneInfo.FindSystemTimeZoneById(GmudSuporte.FusoHorarioDaEmpresa));
                var data = brasilia.ToString("dd/MM/yyyy 'às' HH:mm", CultureInfo.InvariantCulture);
                texto += $"\nInício previsto: {data} (horário de Brasília)";
            }

            var recurso = new CommunicationResource(GmudCommunication.ResourceKind, gmud.Id);
            var conteudo = new CommunicationContent($"{codigo} — Validação pendente", texto);
            foreach (var validador in gmud.Validadores)
                _outbox.Enqueue(recurso, new(UserId: validador.UsuarioId), conteudo, CommunicationChannel.Email);
        }, cancellationToken);
    }
}
