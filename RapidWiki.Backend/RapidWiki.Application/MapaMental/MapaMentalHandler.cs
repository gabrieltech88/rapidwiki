using RapidWiki.Application.Atividades;
using RapidWiki.Application.Avisos;
using RapidWiki.Domain.Enums;
using RapidWiki.Application.Versoes;
using MediatR;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.MapasMentais;

public sealed class MapaMentalHandler(IMapaMentalRepository repositorio, ICurrentUser usuario, IVersoesPublicadas versoes,
    IAtividadesConteudo atividades, IAvisoAutomatico avisos) :
    IRequestHandler<CriarMapaMental, MapaMentalEmEdicao>,
    IRequestHandler<ListarMapasMentais, PaginaMapasMentais>,
    IRequestHandler<ConsultarMapaMental, MapaMentalPublicado>,
    IRequestHandler<ConsultarMapaMentalParaExportacao, MapaMentalParaExportacao>,
    IRequestHandler<ConsultarMapaMentalParaEdicao, MapaMentalEmEdicao>,
    IRequestHandler<AtualizarRascunhoMapaMental, MapaMentalEmEdicao>,
    IRequestHandler<IniciarRevisaoMapaMental, MapaMentalEmEdicao>,
    IRequestHandler<PublicarMapaMental, MapaMentalEmEdicao>,
    IRequestHandler<DescartarRevisaoMapaMental>,
    IRequestHandler<ExcluirMapaMental>
{
    private ContentAccess Acesso => ContentAccess.From(usuario);

    public async Task<MapaMentalEmEdicao> Handle(CriarMapaMental request, CancellationToken ct)
    {
        ExigirEditor();
        var dados = await ValidarDadosAsync(request.Dados, await EscopoAsync(ct), ct);
        var mapa = new MapaMental(usuario.Id, dados.Titulo, dados.Descricao, dados.Json,
            dados.Departamentos, DateTime.UtcNow) { NivelAutor = Acesso.Nivel };
        Acesso.AlterarVisibilidade(mapa, request.Dados.NivelMinimo);
        await repositorio.AdicionarAsync(mapa, ct);
        await atividades.RegistrarAsync(ContextoAtividade.De(mapa, mapa.Rascunho), usuario.Id, AcaoAtividade.Criacao, ct);
        await repositorio.SalvarAsync(ct);
        return await ProjetarEdicaoAsync(mapa, ct);
    }

    public Task<PaginaMapasMentais> Handle(ListarMapasMentais request, CancellationToken ct)
    {
        if (request.Rascunhos) ExigirConsultaDeRascunho();
        if (request.Page < 1 || request.Page > int.MaxValue / 8 || request.Search?.Length > 200)
            throw MapaMentalException.Invalido("Página ou pesquisa inválida.");

        return repositorio.ListarAsync(request with { Search = request.Search?.Trim() }, Acesso, ct);
    }

    public async Task<MapaMentalPublicado> Handle(ConsultarMapaMental request, CancellationToken ct)
    {
        var mapa = await repositorio.ConsultarPublicadoAsync(request.Id, Acesso, ct)
            ?? throw MapaMentalException.NaoEncontrado();
        return await ProjetarPublicadoAsync(mapa, ct);
    }

    public async Task<MapaMentalParaExportacao> Handle(ConsultarMapaMentalParaExportacao request, CancellationToken ct)
    {
        if (request.RevisaoId is { } revisaoId)
        {
            ExigirConsultaDeRascunho();
            var (editavel, _) = await ObterEditavelAsync(request.Id, ct);
            var revisao = ExigirRevisao(editavel, new VersaoRevisao(revisaoId, request.Versao.GetValueOrDefault()));
            return new(revisao.Titulo, revisao.Descricao, editavel.Autor.Nome,
                revisao.Departamentos.Select(d => d.Nome).Order().ToArray(),
                await ProjetarConteudoAsync(revisao.Conteudo, ct));
        }

        var mapa = await repositorio.ConsultarPublicadoAsync(request.Id, Acesso, ct)
            ?? throw MapaMentalException.NaoEncontrado();
        if (request.Versao is { } versao && mapa.VersaoPublicada != versao)
            throw MapaMentalException.Conflito();

        return new(mapa.Titulo!, mapa.Descricao!, mapa.Autor.Nome, mapa.Departamentos.Select(d => d.Nome).Order().ToArray(),
            await ProjetarConteudoAsync(mapa.ConteudoPublicado!, ct));
    }

    public async Task<MapaMentalEmEdicao> Handle(ConsultarMapaMentalParaEdicao request, CancellationToken ct)
    {
        var (mapa, _) = await ObterEditavelAsync(request.Id, ct);
        return await ProjetarEdicaoAsync(mapa, ct);
    }

    public async Task<MapaMentalEmEdicao> Handle(AtualizarRascunhoMapaMental request, CancellationToken ct)
    {
        var (mapa, escopo) = await ObterEditavelAsync(request.Id, ct);
        var alteracao = request.Alteracao;
        var rascunho = ExigirRevisao(mapa, new VersaoRevisao(alteracao.RevisaoId, alteracao.Versao));
        var dados = await ValidarDadosAsync(alteracao.Dados, escopo, ct, rascunho);
        var anteriores = new DadosAntesDaEdicao(rascunho.Titulo, rascunho.Descricao,
            rascunho.Departamentos.Select(d => d.Id).ToHashSet(), rascunho.Conteudo);
        mapa.AtualizarRascunho(usuario.Id, dados.Titulo, dados.Descricao, dados.Json, dados.Departamentos, DateTime.UtcNow);
        await anteriores.RegistrarAlteracoesAsync(atividades, ContextoAtividade.De(mapa, rascunho), usuario.Id,
            dados.Titulo, dados.Descricao, ct, dados.Json);
        await repositorio.SalvarAsync(ct);
        return await ProjetarEdicaoAsync(mapa, ct);
    }

    public async Task<MapaMentalEmEdicao> Handle(IniciarRevisaoMapaMental request, CancellationToken ct)
    {
        var (mapa, _) = await ObterEditavelAsync(request.Id, ct);
        ExigirVersao(mapa, request.Versao);
        if (mapa.Rascunho is not null || mapa.VersaoPublicada == 0)
            throw MapaMentalException.Conflito();

        mapa.IniciarRevisao(usuario.Id, DateTime.UtcNow);
        await atividades.RegistrarAsync(ContextoAtividade.De(mapa, mapa.Rascunho), usuario.Id,
            AcaoAtividade.InicioRevisao, ct);
        await repositorio.SalvarAsync(ct);
        return await ProjetarEdicaoAsync(mapa, ct);
    }

    public async Task<MapaMentalEmEdicao> Handle(PublicarMapaMental request, CancellationToken ct)
    {
        var (mapa, escopo) = await ObterEditavelAsync(request.Id, ct);
        var rascunho = ExigirRevisao(mapa, request.Revisao);
        var atuais = mapa.VersaoPublicada == 0 ? rascunho.Departamentos : mapa.Departamentos;
        if (!Acesso.PodeAlterarDepartamentos(escopo, atuais, rascunho.Departamentos.Select(d => d.Id)))
            throw MapaMentalException.Proibido();
        var departamentosAnteriores = atuais.Select(d => d.Id).ToHashSet();
        var jaPublicado = mapa.VersaoPublicada > 0;
        mapa.Publicar(DateTime.UtcNow);
        var contexto = ContextoAtividade.De(mapa) with { RevisaoId = rascunho.Id };
        await DadosAntesDaEdicao.RegistrarDepartamentosAsync(atividades, contexto, usuario.Id, departamentosAnteriores, ct);
        await atividades.RegistrarAsync(contexto, usuario.Id, AcaoAtividade.Publicacao, ct, exigeEdicao: false);
        await versoes.RegistrarAsync(new(mapa, usuario.Id), ct);
        await avisos.RegistrarAsync(RecursoAviso.MapaMental, mapa.Id, mapa, Acesso, jaPublicado, ct);
        await repositorio.SalvarAsync(ct);
        return await ProjetarEdicaoAsync(mapa, ct);
    }

    public async Task Handle(DescartarRevisaoMapaMental request, CancellationToken ct)
    {
        var (mapa, _) = await ObterEditavelAsync(request.Id, ct);
        var rascunho = ExigirRevisao(mapa, request.Revisao);
        if (mapa.VersaoPublicada == 0)
            throw MapaMentalException.Conflito();

        mapa.DescartarRevisao();
        await atividades.RegistrarAsync(ContextoAtividade.De(mapa, rascunho), usuario.Id,
            AcaoAtividade.DescarteRevisao, ct);
        await repositorio.SalvarAsync(ct);
    }

    public async Task Handle(ExcluirMapaMental request, CancellationToken ct)
    {
        var (mapa, _) = await ObterEditavelAsync(request.Id, ct);
        ExigirVersao(mapa, request.Versao);
        repositorio.Excluir(mapa);
        await repositorio.SalvarAsync(ct);
    }

    private void ExigirConsultaDeRascunho()
    {
        ExigirEditor();
        if (!usuario.HasPermission(Permissions.MapasMentais.ConsultarEdicao))
            throw MapaMentalException.Proibido();
    }

    private void ExigirEditor()
    {
        if (!Acesso.PodeEditar)
            throw MapaMentalException.Proibido();
    }

    private async Task<HashSet<Guid>?> EscopoAsync(CancellationToken ct) =>
        Acesso.Global ? null : await repositorio.ObterDepartamentosDoUsuarioAsync(usuario.Id, ct);

    private async Task<(MapaMental Mapa, HashSet<Guid>? Escopo)> ObterEditavelAsync(Guid id, CancellationToken ct)
    {
        ExigirEditor();
        var mapa = await repositorio.ConsultarParaEdicaoAsync(id, Acesso, rastrear: true, ct)
            ?? throw MapaMentalException.NaoEncontrado();
        return (mapa, await EscopoAsync(ct));
    }

    private static void ExigirVersao(MapaMental mapa, long versao)
    {
        if (versao < 1) throw MapaMentalException.Invalido("Informe uma versão positiva.");
        if (mapa.Versao != versao) throw MapaMentalException.Conflito();
    }

    private static MapaMentalRascunho ExigirRevisao(MapaMental mapa, VersaoRevisao revisao)
    {
        if (revisao.RevisaoId == Guid.Empty)
            throw MapaMentalException.Invalido("Informe o identificador da revisão.");
        ExigirVersao(mapa, revisao.Versao);
        if (mapa.Rascunho is not { } rascunho || rascunho.Id != revisao.RevisaoId)
            throw MapaMentalException.Conflito();

        return rascunho;
    }

    private async Task<(string Titulo, string Descricao, string Json, IReadOnlyList<Departamento> Departamentos)>
        ValidarDadosAsync(DadosMapaMental dados, HashSet<Guid>? escopo, CancellationToken ct, MapaMentalRascunho? anterior = null)
    {
        var titulo = dados.Titulo?.Trim();
        var descricao = dados.Descricao?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(titulo) || titulo.Length > 200 || descricao.Length > 2000)
            throw MapaMentalException.Invalido("O título deve ter de 1 a 200 caracteres e a descrição até 2.000.");

        var ids = dados.DepartamentosIds;
        if (ids is not { Count: >= 1 and <= 32 } || ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Count)
            throw MapaMentalException.Invalido("Informe de 1 a 32 departamentos distintos.");

        if (!Acesso.PodeAlterarDepartamentos(escopo, anterior?.Departamentos ?? [], ids))
            throw MapaMentalException.Proibido();

        var departamentos = await repositorio.ObterDepartamentosAsync(ids, ct);
        if (departamentos.Count != ids.Count)
            throw MapaMentalException.Invalido("Um ou mais departamentos não existem.");

        var documento = DocumentoMapaMentalJson.Validar(dados.Conteudo);
        await ValidarReferenciasAsync(documento, ct);

        if (anterior is not null)
            documento = await PreservarVinculosOcultosAsync(documento, DocumentoMapaMentalJson.Ler(anterior.Conteudo), ct);

        return (titulo, descricao, DocumentoMapaMentalJson.Serializar(documento), departamentos);
    }

    private async Task<DocumentoMapaMental> PreservarVinculosOcultosAsync(DocumentoMapaMental documento,
        DocumentoMapaMental anterior, CancellationToken ct)
    {
        var acessiveis = await ReferenciasAcessiveisAsync(Referencias(anterior), ct);
        var ocultos = anterior.Nos
            .Where(no => no.ProcedimentoId is { } id && !acessiveis.Contains(id))
            .ToDictionary(no => no.Id, no => no.ProcedimentoId);

        return documento with
        {
            Nos = documento.Nos.Select(no => no.ProcedimentoId is null && ocultos.TryGetValue(no.Id, out var id)
                ? no with { ProcedimentoId = id }
                : no).ToArray()
        };
    }

    private async Task ValidarReferenciasAsync(DocumentoMapaMental documento, CancellationToken ct)
    {
        var ids = Referencias(documento);
        var acessiveis = await ReferenciasAcessiveisAsync(ids, ct);
        if (ids.Length != acessiveis.Count)
            throw MapaMentalException.Invalido("Um ou mais procedimentos vinculados estão indisponíveis.");
    }

    private Task<HashSet<Guid>> ReferenciasAcessiveisAsync(Guid[] ids, CancellationToken ct) =>
        usuario.HasPermission(Permissions.Procedimentos.Consultar)
            ? repositorio.ObterProcedimentosPublicadosAcessiveisAsync(Acesso, ids, ct)
            : Task.FromResult(new HashSet<Guid>());

    private static Guid[] Referencias(DocumentoMapaMental documento) => documento.Nos
        .Select(no => no.ProcedimentoId).OfType<Guid>().Distinct().ToArray();

    private Task<DocumentoMapaMental> ProjetarConteudoAsync(string json, CancellationToken ct) =>
        DocumentoMapaMentalJson.FiltrarVinculosAsync(DocumentoMapaMentalJson.Ler(json), repositorio, usuario, ct);

    private async Task<MapaMentalPublicado> ProjetarPublicadoAsync(MapaMental mapa, CancellationToken ct) =>
        new(new ItemMapaMental(mapa.Id, mapa.Titulo!, mapa.Descricao!,
            new AutorMapaMental(mapa.AutorId, mapa.Autor.Nome), mapa.CriadoEm, mapa.PublicadoEm!.Value,
            mapa.VersaoPublicada), mapa.Departamentos.Select(d => d.Id).ToArray(),
            await ProjetarConteudoAsync(mapa.ConteudoPublicado!, ct));

    private async Task<MapaMentalEmEdicao> ProjetarEdicaoAsync(MapaMental mapa, CancellationToken ct)
    {
        var publicado = mapa.VersaoPublicada == 0 ? null : await ProjetarPublicadoAsync(mapa, ct);
        var rascunho = mapa.Rascunho;
        return new MapaMentalEmEdicao(mapa.Id, mapa.Versao, mapa.VersaoPublicada, publicado, rascunho is null
            ? null
            : new RascunhoMapaMental(rascunho.Id, rascunho.Titulo, rascunho.Descricao, rascunho.EditorId,
                rascunho.CriadoEm, rascunho.AtualizadoEm, rascunho.Departamentos.Select(d => d.Id).ToArray(),
                await ProjetarConteudoAsync(rascunho.Conteudo, ct)));
    }
}
