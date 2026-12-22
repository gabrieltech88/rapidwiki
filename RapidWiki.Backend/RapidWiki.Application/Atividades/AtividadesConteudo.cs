using MediatR;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.Versoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Application.Atividades;

public sealed record MetadadosAtividade(string[]? Campos = null, int? DepartamentosAdicionados = null,
    int? DepartamentosRemovidos = null, int? NivelAnterior = null, int? NivelNovo = null,
    Guid? AprovacaoId = null, bool? Automatica = null, int? DepartamentosAprovados = null);

public sealed record ItemAtividade(long Id, Guid AtorId, string Ator, DateTime OcorridoEm, string Acao,
    Guid? RevisaoId, long Versao, long? NumeroPublicacao, MetadadosAtividade? Metadados, bool Legado);

public sealed record PaginaAtividades(IReadOnlyList<ItemAtividade> Itens, long? ProximoAntesDe);

public interface IAtividadesConteudo
{
    Task RegistrarAsync(ContextoAtividade contexto, Guid atorId, AcaoAtividade acao, CancellationToken ct,
        MetadadosAtividade? metadados = null, bool exigeEdicao = true, DateTime? ocorridoEm = null);

    Task<PaginaAtividades> ListarAsync(TipoPublicacao tipo, Guid id, ContentAccess acesso, bool podeConsultar,
        bool podeConsultarEdicao, bool podeAprovar, long? antesDe, CancellationToken ct);
}

public sealed record ListarAtividades(TipoPublicacao Tipo, Guid Id, long? AntesDe, bool PodeConsultar,
    bool PodeConsultarEdicao, bool PodeAprovar = false) : IRequest<PaginaAtividades>;

public sealed class ListarAtividadesHandler(IAtividadesConteudo atividades, ICurrentUser usuario)
    : IRequestHandler<ListarAtividades, PaginaAtividades>
{
    public Task<PaginaAtividades> Handle(ListarAtividades request, CancellationToken ct)
    {
        var acesso = ContentAccess.From(usuario);
        var podeConsultarEdicao = acesso.PodeEditar && request.PodeConsultarEdicao;
        if (!request.PodeConsultar && !podeConsultarEdicao)
            throw new UnauthorizedAccessException("Você não possui permissão para consultar atividades.");

        return atividades.ListarAsync(request.Tipo, request.Id, acesso, request.PodeConsultar, podeConsultarEdicao,
            request.PodeAprovar && podeConsultarEdicao, request.AntesDe, ct);
    }
}

internal sealed record DadosAntesDaEdicao(string Titulo, string Descricao, HashSet<Guid> Departamentos, string? Conteudo = null)
{
    public async Task RegistrarAlteracoesAsync(IAtividadesConteudo atividades, ContextoAtividade contexto,
        Guid ator, string titulo, string descricao, CancellationToken ct, string? conteudo = null)
    {
        var campos = new List<string>();
        if (Titulo != titulo) campos.Add("titulo");
        if (Descricao != descricao) campos.Add("descricao");
        if (conteudo is not null && Conteudo != conteudo) campos.Add("conteudo");
        if (campos.Count > 0)
            await atividades.RegistrarAsync(contexto, ator, AcaoAtividade.Edicao, ct,
                new(Campos: campos.ToArray()));

        await RegistrarDepartamentosAsync(atividades, contexto, ator, Departamentos, ct);
    }

    public static async Task RegistrarDepartamentosAsync(IAtividadesConteudo atividades, ContextoAtividade contexto,
        Guid ator, HashSet<Guid> antes, CancellationToken ct)
    {
        var depois = contexto.Departamentos.Select(d => d.Id).ToHashSet();
        if (!antes.SetEquals(depois))
            await atividades.RegistrarAsync(contexto, ator, AcaoAtividade.AlteracaoDepartamentos, ct,
                new(DepartamentosAdicionados: depois.Except(antes).Count(),
                    DepartamentosRemovidos: antes.Except(depois).Count()));
    }
}
