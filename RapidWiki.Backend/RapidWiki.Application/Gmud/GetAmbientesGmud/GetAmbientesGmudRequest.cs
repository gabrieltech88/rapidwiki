using MediatR;

namespace RapidWiki.Application.GetAmbientesGmud;

public record GetAmbientesGmudRequest(bool Historico = false) : IRequest<IReadOnlyList<string>>;
