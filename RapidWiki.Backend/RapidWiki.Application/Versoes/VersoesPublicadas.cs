using MediatR;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.MapasMentais;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.Versoes;

public enum TipoPublicacao { Procedimento, MapaMental }

public sealed record ResumoVersao(long Numero, DateTime? PublicadoEm, Guid? PublicadorId, string? Publicador,
    DateTime? CapturadoEm)
{
    public bool Legado => CapturadoEm.HasValue;
}
public sealed record DetalheVersao(ResumoVersao Publicacao, string Titulo, string Descricao, Guid AutorId,
    string Autor, IReadOnlyCollection<DepartamentoDaVersao> Departamentos, int NivelMinimo,
    int NivelRestricao, Guid? RestritoPorId, AprovacaoDaVersao? Aprovacao, string Conteudo,
    DocumentoMapaMental? Mapa = null);
public sealed record AprovacaoDaVersao(Guid Id, long Versao, Guid SolicitanteId, DateTime SolicitadoEm,
    IReadOnlyCollection<DecisaoDaVersao> Decisoes);
public sealed record DecisaoDaVersao(Guid DepartamentoId, Guid GestorId, Guid RoleId, string Selo,
    bool Automatica, DateTime DecididoEm);

public interface IVersoesPublicadas
{
    Task RegistrarAsync(VersaoPublicada versao, CancellationToken ct, AprovacaoDaVersao? aprovacao = null);
    Task<IReadOnlyList<ResumoVersao>> ListarAsync(TipoPublicacao tipo, Guid id, ContentAccess acesso,
        long? antesDe, CancellationToken ct);
    Task<DetalheVersao?> ConsultarAsync(TipoPublicacao tipo, Guid id, ContentAccess acesso,
        long numero, CancellationToken ct);
}

public sealed record ListarVersoes(TipoPublicacao Tipo, Guid Id, long? AntesDe) : IRequest<IReadOnlyList<ResumoVersao>>;
public sealed record ConsultarVersao(TipoPublicacao Tipo, Guid Id, long Numero) : IRequest<DetalheVersao>;

public sealed class VersoesHandler(IVersoesPublicadas versoes, ICurrentUser usuario, IMapaMentalRepository mapas)
    : IRequestHandler<ListarVersoes, IReadOnlyList<ResumoVersao>>, IRequestHandler<ConsultarVersao, DetalheVersao>
{
    public Task<IReadOnlyList<ResumoVersao>> Handle(ListarVersoes request, CancellationToken ct) =>
        versoes.ListarAsync(request.Tipo, request.Id, ContentAccess.From(usuario), request.AntesDe, ct);

    public async Task<DetalheVersao> Handle(ConsultarVersao request, CancellationToken ct)
    {
        var acesso = ContentAccess.From(usuario);
        var versao = await versoes.ConsultarAsync(request.Tipo, request.Id, acesso, request.Numero, ct)
            ?? throw new KeyNotFoundException("Versão indisponível.");
        if (request.Tipo == TipoPublicacao.Procedimento)
            return versao;

        var mapa = DocumentoMapaMentalJson.Ler(versao.Conteudo);
        var mapaVisivel = await DocumentoMapaMentalJson.FiltrarVinculosAsync(mapa, mapas, usuario, ct);
        return versao with { Conteudo = string.Empty, Mapa = mapaVisivel };
    }
}
