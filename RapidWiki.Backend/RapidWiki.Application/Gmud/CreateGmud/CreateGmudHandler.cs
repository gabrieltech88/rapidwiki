using MediatR;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.Interfaces;
using GmudEntity = RapidWiki.Domain.Entities.Gmud;

namespace RapidWiki.Application.CreateGmud;

public class CreateGmudHandler : IRequestHandler<CreateGmudRequest, Guid>
{
    private readonly ICurrentUser _currentUser;
    private readonly IGmudRepository _gmudRepository;
    private readonly IUsuarioRepository _usuarioRepository;

    public CreateGmudHandler(ICurrentUser currentUser, IGmudRepository gmudRepository, IUsuarioRepository usuarioRepository)
    {
        _currentUser = currentUser;
        _gmudRepository = gmudRepository;
        _usuarioRepository = usuarioRepository;
    }

    public async Task<Guid> Handle(CreateGmudRequest request, CancellationToken cancellationToken)
    {
        var dados = request.ParaDados();

        await GmudSuporte.ValidarReferenciasAsync(dados, _usuarioRepository, cancellationToken);

        var origem = request.GmudOrigemId is { } origemId
            ? await GmudSuporte.CarregarAsync(_gmudRepository, origemId, cancellationToken)
            : null;

        var departamentos = await _gmudRepository.CarregarDepartamentosImpactadosAsync(request.DepartamentoImpactadoIds, cancellationToken);
        var gmud = new GmudEntity(_currentUser.Id, dados, origem, departamentos);

        await _gmudRepository.CriarComCatalogosAsync(gmud, request.ParaSelecaoCatalogo(), cancellationToken);

        return gmud.Id;
    }
}
