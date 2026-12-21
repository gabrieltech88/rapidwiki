using MediatR;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.UpdateGmud;

public class UpdateGmudHandler : IRequestHandler<UpdateGmudRequest, Guid>
{
    private readonly ICurrentUser _currentUser;
    private readonly IGmudRepository _gmudRepository;
    private readonly IUsuarioRepository _usuarioRepository;

    public UpdateGmudHandler(ICurrentUser currentUser, IGmudRepository gmudRepository, IUsuarioRepository usuarioRepository)
    {
        _currentUser = currentUser;
        _gmudRepository = gmudRepository;
        _usuarioRepository = usuarioRepository;
    }

    public async Task<Guid> Handle(UpdateGmudRequest request, CancellationToken cancellationToken)
    {
        return await _gmudRepository.ConfirmarTransicaoAsync(request.Id, async gmud =>
        {
            var dados = request.ParaDados();
            var tipoMudou = dados.Tipo != gmud.Tipo;
            var departamentos = await _gmudRepository.CarregarDepartamentosImpactadosAsync(
                request.DepartamentoImpactadoIds, cancellationToken);
            await GmudSuporte.ValidarReferenciasAsync(dados, _usuarioRepository, cancellationToken);
            await _gmudRepository.AplicarCatalogosAsync(gmud, request.ParaSelecaoCatalogo(), cancellationToken);
            gmud.Atualizar(_currentUser.Id, dados with { AmbientesAfetados = gmud.AmbientesAfetados }, departamentos);
            if (tipoMudou)
                await _gmudRepository.ExigirTipoAtivoAsync(dados.Tipo, cancellationToken);
        }, cancellationToken);
    }
}
