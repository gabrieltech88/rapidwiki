using MediatR;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.CancelarGmud;

/// <summary>
/// Cancela a GMUD com motivo obrigatório.
/// </summary>
public class CancelarGmudHandler : IRequestHandler<CancelarGmudRequest, Guid>
{
    private readonly ICurrentUser _currentUser;
    private readonly IGmudRepository _gmudRepository;

    public CancelarGmudHandler(ICurrentUser currentUser, IGmudRepository gmudRepository)
    {
        _currentUser = currentUser;
        _gmudRepository = gmudRepository;
    }

    public async Task<Guid> Handle(CancelarGmudRequest request, CancellationToken cancellationToken)
    {
        return await _gmudRepository.ConfirmarTransicaoAsync(request.Id, gmud =>
        {
            gmud.Cancelar(_currentUser.Id, request.Motivo);
            return Task.CompletedTask;
        }, cancellationToken);
    }
}
