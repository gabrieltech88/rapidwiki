using System.Text.Json;
using MediatR;

namespace RapidWiki.Application.MapasMentais;

public sealed record DadosMapaMental(string? Titulo, string? Descricao, IReadOnlyList<Guid>? DepartamentosIds,
    JsonElement Conteudo, int NivelMinimo = 0);

public sealed record VersaoRevisao(Guid RevisaoId, long Versao);
public sealed record AlteracaoMapaMental(Guid RevisaoId, long Versao, DadosMapaMental Dados);

public sealed record AutorMapaMental(Guid Id, string Nome);
public sealed record ItemMapaMental(Guid Id, string Titulo, string Descricao, AutorMapaMental Autor,
    DateTime CriadoEm, DateTime AtualizadoEm, long VersaoPublicada);
public sealed record PaginaMapasMentais(IReadOnlyList<ItemMapaMental> Items, int Page, int PageSize, int TotalItems);

public sealed record MapaMentalPublicado(ItemMapaMental Mapa, IReadOnlyList<Guid> DepartamentosIds,
    DocumentoMapaMental Conteudo);
public sealed record MapaMentalEmEdicao(Guid Id, long Versao, long VersaoPublicada,
    MapaMentalPublicado? Publicado, RascunhoMapaMental? Rascunho);
public sealed record RascunhoMapaMental(Guid RevisaoId, string Titulo, string Descricao, Guid EditorId,
    DateTime CriadoEm, DateTime AtualizadoEm, IReadOnlyList<Guid> DepartamentosIds, DocumentoMapaMental Conteudo);

public sealed record CriarMapaMental(DadosMapaMental Dados) : IRequest<MapaMentalEmEdicao>;
public sealed record ListarMapasMentais(int Page, string? Search, Guid? DepartamentoId, bool Rascunhos)
    : IRequest<PaginaMapasMentais>;
public sealed record ConsultarMapaMental(Guid Id) : IRequest<MapaMentalPublicado>;
public sealed record ConsultarMapaMentalParaEdicao(Guid Id) : IRequest<MapaMentalEmEdicao>;
public sealed record AtualizarRascunhoMapaMental(Guid Id, AlteracaoMapaMental Alteracao) : IRequest<MapaMentalEmEdicao>;
public sealed record IniciarRevisaoMapaMental(Guid Id, long Versao) : IRequest<MapaMentalEmEdicao>;
public sealed record PublicarMapaMental(Guid Id, VersaoRevisao Revisao) : IRequest<MapaMentalEmEdicao>;
public sealed record DescartarRevisaoMapaMental(Guid Id, VersaoRevisao Revisao) : IRequest;
public sealed record ExcluirMapaMental(Guid Id, long Versao) : IRequest;
