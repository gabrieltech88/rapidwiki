using MediatR;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Application.Avisos;

public sealed record RegistrarCienciaAviso(Guid Id, int Versao, bool Confirmar, OrigemCiencia Origem) : IRequest<bool>;
public sealed record ListarVersoesAviso(Guid Id) : IRequest<IReadOnlyList<VersaoAvisoResumo>?>;
public sealed record ObterIndicadoresAviso(Guid Id, int Versao, int Pagina) : IRequest<IndicadoresAviso?>;
public sealed record ObterHistoricoCiencia(Guid Id, Guid Destinatario) : IRequest<HistoricoCiencia?>;

internal static class PermissoesCiencia
{
    internal static bool PodeAuditar(ICurrentUser usuario) =>
        usuario.HasPermission(Permissions.Comunicacao.AtualizarAviso) &&
        usuario.HasPermission(Permissions.Comunicacao.ConsultarIndicadoresCiencia) &&
        usuario.HasPermission(Permissions.Comunicacao.ConsultarVersoesAviso);
}

public sealed class CienciaAvisoHandlers(IAvisoRepository repository, ICurrentUser usuario) :
    IRequestHandler<RegistrarCienciaAviso, bool>, IRequestHandler<ListarVersoesAviso, IReadOnlyList<VersaoAvisoResumo>?>,
    IRequestHandler<ObterIndicadoresAviso, IndicadoresAviso?>, IRequestHandler<ObterHistoricoCiencia, HistoricoCiencia?>
{
    public Task<bool> Handle(RegistrarCienciaAviso request, CancellationToken ct) =>
        repository.RegistrarCienciaAsync(usuario.Id, request.Id, request.Versao, request.Confirmar, request.Origem, ct);

    public Task<IReadOnlyList<VersaoAvisoResumo>?> Handle(ListarVersoesAviso request, CancellationToken ct) =>
        repository.VersoesAsync(ContentAccess.From(usuario), PermissoesCiencia.PodeAuditar(usuario), request.Id, ct);

    public Task<IndicadoresAviso?> Handle(ObterIndicadoresAviso request, CancellationToken ct) =>
        repository.IndicadoresAsync(ContentAccess.From(usuario), PermissoesCiencia.PodeAuditar(usuario),
            request.Id, request.Versao, request.Pagina, ct);

    public Task<HistoricoCiencia?> Handle(ObterHistoricoCiencia request, CancellationToken ct) =>
        repository.HistoricoAsync(ContentAccess.From(usuario), PermissoesCiencia.PodeAuditar(usuario),
            request.Id, request.Destinatario, ct);
}
