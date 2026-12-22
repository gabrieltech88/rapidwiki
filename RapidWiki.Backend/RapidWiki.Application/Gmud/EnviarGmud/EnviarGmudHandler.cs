using MediatR;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.EnviarGmud;

public class EnviarGmudHandler(ICurrentUser currentUser, IGmudRepository gmudRepository)
    : IRequestHandler<EnviarGmudRequest, Guid>
{
    public Task<Guid> Handle(EnviarGmudRequest request, CancellationToken cancellationToken) =>
        gmudRepository.ConfirmarTransicaoAsync(request.Id, async gmud =>
        {
            var codigo = gmud.Codigo ?? await GmudSuporte.ProximoCodigoAsync(gmudRepository, cancellationToken);
            gmud.Enviar(currentUser.Id, codigo);
        }, cancellationToken);
}
