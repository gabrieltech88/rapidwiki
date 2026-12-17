using MediatR;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.EncerrarExecucaoGmud;

/// <summary>
/// Encerra a janela com fim real, resultado e observações; a GMUD segue para a validação da execução.
/// </summary>
public class EncerrarExecucaoGmudHandler : IRequestHandler<EncerrarExecucaoGmudRequest, Guid>
{
    private readonly ICurrentUser _currentUser;
    private readonly IGmudRepository _gmudRepository;
    private readonly IUsuarioRepository _usuarioRepository;

    public EncerrarExecucaoGmudHandler(
        ICurrentUser currentUser,
        IGmudRepository gmudRepository,
        IUsuarioRepository usuarioRepository)
    {
        _currentUser = currentUser;
        _gmudRepository = gmudRepository;
        _usuarioRepository = usuarioRepository;
    }

    public async Task<Guid> Handle(EncerrarExecucaoGmudRequest request, CancellationToken cancellationToken)
    {
        return await _gmudRepository.ConfirmarTransicaoAsync(request.Id, async gmud =>
        {
            var ator = await GmudSuporte.AtorAsync(_currentUser, _usuarioRepository);
            gmud.EncerrarExecucao(ator, request.FimReal, request.Resultado, request.Observacoes);
        }, cancellationToken);
    }
}
