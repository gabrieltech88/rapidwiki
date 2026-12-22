using RapidWiki.Application.Atividades;
using RapidWiki.Application.Common.Authorization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.MapasMentais;

public sealed class ColaboracaoHandler(IMapaMentalRepository repositorio, IAtividadesConteudo atividades) :
    IRequestHandler<ConsultarSessaoColaborativa, SessaoColaborativa>,
    IRequestHandler<AplicarOperacaoColaborativa, OperacaoPersistida>,
    IRequestHandler<ProjetarAlteracaoColaborativa, EventoColaborativo>
{
    public async Task<SessaoColaborativa> Handle(ConsultarSessaoColaborativa request, CancellationToken ct)
    {
        var (mapa, rascunho, editor) = await AutorizarAsync(request.UsuarioId, request.MapaId, request.RevisaoId,
            rastrear: false, ct);
        return new SessaoColaborativa(request.MapaId, request.RevisaoId, mapa.Versao, editor.Nome,
            await ProjetarAsync(Leitura(rascunho), editor, ct));
    }

    public async Task<OperacaoPersistida> Handle(AplicarOperacaoColaborativa request, CancellationToken ct)
    {
        var estado = await AutorizarAsync(request.UsuarioId, request.MapaId, request.RevisaoId,
            rastrear: true, ct);
        var op = request.Operacao;
        if (op.Id == Guid.Empty || op.VersaoEsperada < 1 || op.Tipo is not ("editar" or "desfazer" or "refazer"))
            throw MapaMentalException.Invalido("Operação inválida.");

        var assinatura = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            DocumentoMapaMentalJson.Elemento(op).GetRawText())));
        var recibo = await repositorio.ObterOperacaoAsync(request.MapaId, request.RevisaoId, op.Id, ct);
        if (recibo is not null)
        {
            if (recibo.AutorId != request.UsuarioId || recibo.Assinatura != assinatura)
                throw MapaMentalException.Conflito();
            return new OperacaoPersistida(op.Id, recibo.Versao - 1, recibo.Versao, true);
        }

        if (op.Alteracoes is not { Count: >= 1 and <= 1202 } || op.Alteracoes.Any(a => a is null))
            throw MapaMentalException.Invalido("Operação inválida.");
        if (op.Alteracoes.Any(a => request.Bloqueados.Contains(a.Id) ||
            a.Colecao == "conexoes" && (TocaBloqueio(a.Antes, request.Bloqueados) ||
                TocaBloqueio(a.Depois, request.Bloqueados))))
            throw new MapaMentalException(FalhaMapaMental.Bloqueado, "Elemento em edição.");

        var versao = estado.Mapa.Versao;
        if (op.VersaoEsperada > versao) throw MapaMentalException.Conflito();

        var atual = Leitura(estado.Rascunho);
        var visivel = await ProjetarAsync(atual, estado.Editor, ct);
        var novo = new ColaboracaoPatch(atual, visivel).Aplicar(op.Alteracoes);
        var referencias = atual.Conteudo.Nos.ToDictionary(n => n.Id, n => n.ProcedimentoId);
        var novosVinculos = novo.Conteudo.Nos.Where(n => n.ProcedimentoId.HasValue &&
            (!referencias.TryGetValue(n.Id, out var anterior) || anterior != n.ProcedimentoId))
            .Select(n => n.ProcedimentoId!.Value).Distinct().ToArray();
        if ((await ReferenciasAcessiveisAsync(estado.Editor, novosVinculos, ct))
            .Count != novosVinculos.Length)
            throw MapaMentalException.Invalido("Um ou mais procedimentos vinculados estão indisponíveis.");

        var escopo = estado.Editor.Acesso.Global ? null :
            await repositorio.ObterDepartamentosDoUsuarioAsync(estado.Editor.Acesso.Id, ct);
        if (!estado.Editor.Acesso.PodeAlterarDepartamentos(escopo, estado.Rascunho.Departamentos, novo.DepartamentosIds))
            throw MapaMentalException.Proibido();

        var conteudo = DocumentoMapaMentalJson.Serializar(novo.Conteudo);
        var agora = DateTime.UtcNow;
        if (novo.Titulo == atual.Titulo && novo.Descricao == atual.Descricao &&
            novo.DepartamentosIds.ToHashSet().SetEquals(atual.DepartamentosIds))
            estado.Mapa.AtualizarConteudoRascunho(request.UsuarioId, conteudo, agora);
        else
        {
            var departamentos = await repositorio.ObterDepartamentosAsync(novo.DepartamentosIds, ct);
            if (departamentos.Count != novo.DepartamentosIds.Count)
                throw MapaMentalException.Invalido("Um ou mais departamentos não existem.");

            estado.Mapa.AtualizarRascunho(request.UsuarioId, novo.Titulo, novo.Descricao, conteudo, departamentos, agora);
            // O documento colaborativo é persistido em operações individuais. Só os dados do mapa entram na linha do tempo.
            var anteriores = new DadosAntesDaEdicao(atual.Titulo, atual.Descricao, atual.DepartamentosIds.ToHashSet());
            await anteriores.RegistrarAlteracoesAsync(atividades, ContextoAtividade.De(estado.Mapa, estado.Rascunho),
                request.UsuarioId, novo.Titulo, novo.Descricao, ct);
        }

        repositorio.RegistrarOperacao(new MapaMentalOperacao(request.MapaId, request.RevisaoId, op.Id,
            request.UsuarioId, estado.Mapa.Versao, assinatura, agora));
        await repositorio.SalvarAsync(ct);
        return new OperacaoPersistida(op.Id, versao, estado.Mapa.Versao, false);
    }

    public async Task<EventoColaborativo> Handle(ProjetarAlteracaoColaborativa request, CancellationToken ct)
    {
        var sala = await Handle(new ConsultarSessaoColaborativa(request.UsuarioId, request.MapaId, request.RevisaoId), ct);
        var dados = sala.Dados;
        var nos = dados.Conteudo.Nos.ToDictionary(n => n.Id);
        var conexoes = dados.Conteudo.Conexoes.ToDictionary(c => c.Id);
        var alteracoes = request.Filtro.Select(f => new ProjecaoEntidade(f.Colecao, f.Id, f.Colecao switch
        {
            "dados" => DocumentoMapaMentalJson.Elemento(new { dados.Titulo, dados.Descricao, dados.DepartamentosIds }),
            "documento" => DocumentoMapaMentalJson.Elemento(new { dados.Conteudo.SchemaVersion, dados.Conteudo.NoCentralId }),
            "nos" => nos.TryGetValue(f.Id, out var no) ? DocumentoMapaMentalJson.Elemento(no) : null,
            "conexoes" => conexoes.TryGetValue(f.Id, out var linha) ? DocumentoMapaMentalJson.Elemento(linha) : null,
            _ => null
        })).ToArray();
        return new EventoColaborativo(request.OperacaoId, request.VersaoAnterior, sala.Versao, alteracoes);
    }

    private async Task<(MapaMental Mapa, MapaMentalRascunho Rascunho, EditorColaborativo Editor)> AutorizarAsync(
        Guid id, Guid mapaId, Guid revisaoId, bool rastrear, CancellationToken ct)
    {
        var editor = await repositorio.ObterEditorAsync(id, ct) ?? throw MapaMentalException.Proibido();
        var mapa = await repositorio.ConsultarParaEdicaoAsync(mapaId, editor.Acesso, rastrear, ct)
            ?? throw MapaMentalException.NaoEncontrado();
        if (mapa.Rascunho is not { } rascunho || rascunho.Id != revisaoId)
            throw MapaMentalException.Conflito();
        return (mapa, rascunho, editor);
    }

    private static DadosColaborativos Leitura(MapaMentalRascunho rascunho) =>
        new(rascunho.Titulo, rascunho.Descricao, rascunho.Departamentos.Select(d => d.Id).ToArray(),
            DocumentoMapaMentalJson.Ler(rascunho.Conteudo));

    private async Task<DadosColaborativos> ProjetarAsync(DadosColaborativos dados, EditorColaborativo editor, CancellationToken ct)
    {
        var ids = dados.Conteudo.Nos.Select(n => n.ProcedimentoId).OfType<Guid>().Distinct().ToArray();
        var acessiveis = await ReferenciasAcessiveisAsync(editor, ids, ct);
        return dados with { Conteudo = dados.Conteudo with
        {
            Nos = dados.Conteudo.Nos.Select(n => n.ProcedimentoId is { } id && !acessiveis.Contains(id)
                ? n with { ProcedimentoId = null } : n).ToArray()
        }};
    }

    private Task<HashSet<Guid>> ReferenciasAcessiveisAsync(EditorColaborativo editor, Guid[] ids, CancellationToken ct) =>
        editor.PodeConsultarProcedimentos
            ? repositorio.ObterProcedimentosPublicadosAcessiveisAsync(editor.Acesso, ids, ct)
            : Task.FromResult(new HashSet<Guid>());

    private static bool TocaBloqueio(JsonElement? json, IReadOnlySet<Guid> ids) =>
        json is { ValueKind: JsonValueKind.Object } valor &&
        new[] { "origemId", "destinoId" }.Any(campo => valor.TryGetProperty(campo, out var prop) &&
            prop.ValueKind == JsonValueKind.String && prop.TryGetGuid(out var id) && ids.Contains(id));
}
