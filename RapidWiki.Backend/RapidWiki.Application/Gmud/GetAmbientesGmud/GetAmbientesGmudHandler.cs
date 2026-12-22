using MediatR;
using RapidWiki.Application.Gmuds;

namespace RapidWiki.Application.GetAmbientesGmud;

public sealed class GetAmbientesGmudHandler(IGmudCatalogRepository repository)
    : IRequestHandler<GetAmbientesGmudRequest, IReadOnlyList<string>>
{
    public Task<IReadOnlyList<string>> Handle(GetAmbientesGmudRequest request, CancellationToken ct) =>
        repository.ListarNomesAmbientesAsync(request.Historico, ct);
}
