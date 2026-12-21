using RapidWiki.Application.Atividades;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.ProcedimentoAprovacoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Application.Versoes;
using RapidWiki.Domain.Enums;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Avisos;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Authorization;

public sealed class ProcedureApprovalTests(GmudMySqlFixture mysql) : IClassFixture<GmudMySqlFixture>
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [MySqlGmudFact]
    public async Task EditorReenviaAposReprovacaoEPublicaApenasComCoberturaVigente()
    {
        await using var db = mysql.AbrirContexto();
        var a = new Departamento("Aprovação editor A");
        var b = new Departamento("Aprovação editor B");
        var c = new Departamento("Aprovação editor C");
        var editor = ContentAccessTests.AdicionarPerfil(db, "Autor da aprovação", "editor", a);
        editor.Departamentos.Add(b);
        editor.Departamentos.Add(c);
        var gestorAB = ContentAccessTests.AdicionarPerfil(db, "Gestor de A e B", "gestor", a);
        gestorAB.Departamentos.Add(b);
        var gestorC = ContentAccessTests.AdicionarPerfil(db, "Primeiro gestor de C", "gestor", c);
        var outroGestorC = ContentAccessTests.AdicionarPerfil(db, "Segundo gestor de C", "gestor", c);
        var gestorSemPermissao = ContentAccessTests.AdicionarPerfil(db, "Gestor sem aprovação", "gestor", c, Permissions.Procedimentos.Aprovar);
        var leitor = ContentAccessTests.AdicionarPerfil(db, "Leitura da publicação", "leitor", a);
        await db.SaveChangesAsync();

        var pasta = Directory.CreateTempSubdirectory("rapidwiki-procedure-approval-");
        try
        {
            await using var app = await ContentAccessTests.IniciarApiAsync(db.Database.GetConnectionString()!, pasta.FullName);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            Identificar(client, editor);
            var dados = new
            {
                titulo = "Publicação multidepartamental", descricao = "Procedimento de teste",
                departamentosIds = new[] { a.Id, b.Id, c.Id }, conteudo = "Versão para revisão", status = 0
            };
            using var publicacaoDireta = await client.PostAsJsonAsync("/app/v1/procedimento/create_procedimento", dados with { status = 1 });
            Assert.Equal(HttpStatusCode.Forbidden, publicacaoDireta.StatusCode);
            using var criacao = await client.PostAsJsonAsync("/app/v1/procedimento/create_procedimento", dados);
            Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
            var id = await criacao.Content.ReadFromJsonAsync<Guid>();
            var aprovacao = $"/app/v1/procedimento/{id}/aprovacao";
            var publicado = $"/app/v1/procedimento/get_procedimento_by_id/{id}";

            var estado = await Enviar(client, aprovacao, await Consultar(client, aprovacao));
            Assert.Equal(SituacaoAprovacaoProcedimento.EmAprovacao, estado.Situacao);
            using var semCobertura = await client.PostAsJsonAsync(aprovacao + "/publicar", new { estado.Versao });
            Assert.Equal(HttpStatusCode.Conflict, semCobertura.StatusCode);

            Identificar(client, gestorSemPermissao);
            using var semPermissao = await client.PostAsJsonAsync(aprovacao + "/decisao", new { estado.Versao, aprovar = true });
            Assert.Equal(HttpStatusCode.Forbidden, semPermissao.StatusCode);
            Identificar(client, gestorAB);
            var primeiraDecisao = await Decidir(client, aprovacao, estado, true);
            Assert.Equal(new[] { a.Id, b.Id }.Order(), primeiraDecisao.Departamentos.Where(d => d.Aprovado).Select(d => d.Id).Order());

            Identificar(client, gestorC);
            using var semParecer = await client.PostAsJsonAsync(aprovacao + "/decisao",
                new { primeiraDecisao.Versao, aprovar = false, parecer = "   " });
            Assert.Equal(HttpStatusCode.BadRequest, semParecer.StatusCode);
            var reprovado = await Decidir(client, aprovacao, primeiraDecisao, false, "Revise a etapa de teste.");
            Assert.Equal(SituacaoAprovacaoProcedimento.Reprovada, reprovado.Situacao);
            Assert.Equal("Revise a etapa de teste.", reprovado.Parecer);

            Identificar(client, editor);
            var reenviado = await Enviar(client, aprovacao, reprovado);
            Assert.DoesNotContain(reenviado.Departamentos, d => d.Aprovado);
            Identificar(client, gestorAB);
            using var decisaoAntiga = await client.PostAsJsonAsync(aprovacao + "/decisao", new { estado.Versao, aprovar = true });
            Assert.Equal(HttpStatusCode.Conflict, decisaoAntiga.StatusCode);
            estado = await Decidir(client, aprovacao, reenviado, true);
            Identificar(client, gestorC);
            estado = await Decidir(client, aprovacao, estado, true);
            Assert.Equal(SituacaoAprovacaoProcedimento.Aprovada, estado.Situacao);

            var conta = await db.Users.SingleAsync(u => u.Id == gestorC.Id);
            conta.EmailConfirmed = false;
            await db.SaveChangesAsync();
            Identificar(client, editor);
            using var gestorDesativado = await client.PostAsJsonAsync(aprovacao + "/publicar", new { estado.Versao });
            Assert.Equal(HttpStatusCode.Conflict, gestorDesativado.StatusCode);

            Identificar(client, outroGestorC);
            estado = await Decidir(client, aprovacao, await Consultar(client, aprovacao), true);
            Assert.Equal(SituacaoAprovacaoProcedimento.Aprovada, estado.Situacao);
            Identificar(client, leitor);
            using var antes = await client.GetAsync(publicado);
            Assert.Equal(HttpStatusCode.Forbidden, antes.StatusCode);
            Identificar(client, editor);
            await PublicationAssertions.FalhaNaOutboxRevertePublicacaoAsync(db,
                () => client.PostAsJsonAsync(aprovacao + "/publicar", new { estado.Versao }));
            var aposFalha = await Consultar(client, aprovacao);
            Assert.Equal(estado.Versao, aposFalha.Versao);
            Assert.Equal(SituacaoAprovacaoProcedimento.Aprovada, aposFalha.Situacao);
            var publicacoes = await Task.WhenAll(client.PostAsJsonAsync(aprovacao + "/publicar", new { estado.Versao }),
                client.PostAsJsonAsync(aprovacao + "/publicar", new { estado.Versao }));
            using var primeiraPublicacao = publicacoes[0];
            using var segundaPublicacao = publicacoes[1];
            Assert.Single(publicacoes, resposta => resposta.StatusCode == HttpStatusCode.NoContent);
            Assert.Single(publicacoes, resposta => resposta.StatusCode == HttpStatusCode.Conflict);
            Identificar(client, leitor);
            Assert.Contains("Versão para revisão", System.Text.RegularExpressions.Regex.Unescape(await client.GetStringAsync(publicado)));

            var snapshot = await client.GetFromJsonAsync<DetalheVersao>($"/app/v1/procedimento/{id}/versoes/1", Json);
            Assert.NotNull(snapshot);
            Assert.Equal(editor.Id, snapshot.Publicacao.PublicadorId);
            Assert.Equal(dados.conteudo, snapshot.Conteudo);
            Assert.Equal(3, snapshot.Aprovacao!.Decisoes.Count);

            var atividadesUrl = $"/app/v1/procedimento/{id}/atividades";
            var publicacao = Assert.Single((await client.GetFromJsonAsync<PaginaAtividades>(atividadesUrl))!.Itens);
            Assert.Equal("Publicacao", publicacao.Acao);
            Assert.Equal(1L, publicacao.NumeroPublicacao);

            Identificar(client, editor);
            var atividades = (await client.GetFromJsonAsync<PaginaAtividades>(atividadesUrl))!.Itens;
            Assert.Equal(2, atividades.Count(a => a.Acao == "EnvioAprovacao"));
            Assert.Equal(4, atividades.Count(a => a.Acao == "Aprovacao"));
            var reprovacao = Assert.Single(atividades, a => a.Acao == "Reprovacao");
            Assert.Equal(gestorC.Id, reprovacao.AtorId);
            Assert.NotNull(reprovacao.Metadados?.AprovacaoId);
            Assert.All(atividades, a => Assert.Equal(id, a.RevisaoId));

            var eventos = await db.Set<OutboxEvent>().Where(e => e.ResourceId == id).Select(e => e.ResourceKind).ToListAsync();
            Assert.Equal(2, eventos.Count(e => e == ProcedimentoComunicacao.Solicitacao));
            Assert.Contains(ProcedimentoComunicacao.Decisao, eventos);
            Assert.DoesNotContain(ProcedimentoComunicacao.Publicacao, eventos);
            var aviso = await db.Set<Aviso>().Include(item => item.Destinatarios).SingleAsync(item => item.RecursoId == id);
            Assert.True(aviso.RequerCiencia);
            Assert.Contains(aviso.Destinatarios, item => item.UsuarioId == leitor.Id);
            Assert.Single(await db.Set<OutboxEvent>().Where(e =>
                e.ResourceId == aviso.Id && e.ResourceKind == AvisoAutomaticoNotificationAccess.Kind).ToListAsync());
        }
        finally
        {
            pasta.Delete(recursive: true);
        }
    }

    [MySqlGmudFact]
    public async Task GestorAutorAprovaSeuDepartamentoEAlteracaoPreservaPublicacaoVigente()
    {
        await using var db = mysql.AbrirContexto();
        var a = new Departamento("Aprovação de revisão A");
        var b = new Departamento("Aprovação de revisão B");
        var autor = ContentAccessTests.AdicionarPerfil(db, "Autor da versão vigente", "editor", a);
        autor.Departamentos.Add(b);
        var gestorA = ContentAccessTests.AdicionarPerfil(db, "Autor da revisão", "gestor", a);
        var gestorB = ContentAccessTests.AdicionarPerfil(db, "Gestor da revisão B", "gestor", b);
        var leitor = ContentAccessTests.AdicionarPerfil(db, "Leitura da versão vigente", "leitor", a);
        var admin = await ObterAdminAsync(db);
        var procedimento = new Procedimento("Versão vigente", autor.Id, autor, StatusProcedimento.Publicado,
            "Descrição", [a], "Corpo vigente") { NivelAutor = ContentAccess.Editor };
        db.Add(procedimento);
        await db.SaveChangesAsync();

        var pasta = Directory.CreateTempSubdirectory("rapidwiki-procedure-revision-");
        try
        {
            await using var app = await ContentAccessTests.IniciarApiAsync(db.Database.GetConnectionString()!, pasta.FullName);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            var id = procedimento.Id;
            var url = $"/app/v1/procedimento/{id}/aprovacao";
            var publicado = $"/app/v1/procedimento/get_procedimento_by_id/{id}";
            const string atualizar = "/app/v1/procedimento/update_procedimento";
            var edicao = new
            {
                id, titulo = "Revisão do gestor", descricao = "Descrição",
                departamentosIds = new[] { a.Id, b.Id }, conteudo = "Corpo revisado", status = 0, versao = 0L
            };
            Identificar(client, autor);
            using var adicionou = await client.PutAsJsonAsync(atualizar, edicao with { conteudo = "Departamento B adicionado" });
            Assert.Equal(HttpStatusCode.OK, adicionou.StatusCode);
            Identificar(client, gestorA);
            using var publicacaoDireta = await client.PutAsJsonAsync(atualizar, edicao with { status = 1, versao = 1L });
            Assert.Equal(HttpStatusCode.Forbidden, publicacaoDireta.StatusCode);
            using var salva = await client.PutAsJsonAsync(atualizar, edicao with { versao = 1L });
            Assert.Equal(HttpStatusCode.OK, salva.StatusCode);
            var rascunho = await Consultar(client, url);
            Assert.True(rascunho.PodeAutoaprovar);
            Assert.True(rascunho.PodeEncaminharAdmin);
            using var semEscolha = await client.PostAsJsonAsync(url + "/enviar", new { rascunho.Versao });
            Assert.Equal(HttpStatusCode.Forbidden, semEscolha.StatusCode);
            var enviado = await Enviar(client, url, rascunho, "Autoaprovar");
            Assert.Equal(a.Id, Assert.Single(enviado.Departamentos, d => d.Aprovado && !d.AprovacaoAutomatica).Id);
            Assert.False(enviado.PodePublicar);
            var atividadesUrl = $"/app/v1/procedimento/{id}/atividades";
            var atividades = (await client.GetFromJsonAsync<PaginaAtividades>(atividadesUrl))!.Itens;
            var automatica = Assert.Single(atividades, a => a.Acao == "Aprovacao");
            Assert.False(automatica.Metadados?.Automatica);
            Assert.Equal(1, automatica.Metadados?.DepartamentosAprovados);
            Assert.Equal(1, Assert.Single(atividades, a => a.Acao == "AlteracaoDepartamentos")
                .Metadados?.DepartamentosAdicionados);

            Identificar(client, gestorB);
            using var originalBloqueado = await client.GetAsync(publicado);
            Assert.Equal(HttpStatusCode.NotFound, originalBloqueado.StatusCode);
            using var pdfBloqueado = await client.GetAsync($"/app/v1/procedimento/{id}/pdf");
            Assert.Equal(HttpStatusCode.NotFound, pdfBloqueado.StatusCode);
            var visibilidade = $"/app/v1/conteudo/procedimentos/{id}/visibilidade";
            Identificar(client, admin);
            using var restringiu = await client.PutAsJsonAsync(visibilidade, new { nivelMinimo = ContentAccess.Admin });
            Assert.Equal(HttpStatusCode.OK, restringiu.StatusCode);
            Identificar(client, gestorB);
            using var revisaoRestrita = await client.GetAsync($"/app/v1/procedimento/get_procedimento_for_edit/{id}");
            Assert.Equal(HttpStatusCode.NotFound, revisaoRestrita.StatusCode);
            using var decisaoRestrita = await client.PostAsJsonAsync(url + "/decisao", new { enviado.Versao, aprovar = true });
            Assert.Equal(HttpStatusCode.NotFound, decisaoRestrita.StatusCode);

            Identificar(client, admin);
            using var restaurou = await client.PutAsJsonAsync(visibilidade, new { nivelMinimo = ContentAccess.Leitor });
            Assert.Equal(HttpStatusCode.OK, restaurou.StatusCode);
            Identificar(client, gestorB);
            var revisao = await client.GetFromJsonAsync<RapidWiki.Application.GetProcedimentoById.GetProcedimentoByIdResult>(
                $"/app/v1/procedimento/get_procedimento_for_edit/{id}", Json);
            Assert.NotNull(revisao);
            Assert.True(revisao.SomenteAprovacao);
            Assert.Equal(edicao.conteudo, revisao.Conteudo);
            using var editarBloqueado = await client.PutAsJsonAsync(atualizar, edicao);
            Assert.Equal(HttpStatusCode.NotFound, editarBloqueado.StatusCode);

            var estadoGestorB = await Consultar(client, url);
            Assert.True(estadoGestorB.PodeDecidir);
            Assert.False(estadoGestorB.PodePublicar);
            var aprovado = await Decidir(client, url, estadoGestorB, true);
            Assert.Equal(SituacaoAprovacaoProcedimento.Aprovada, aprovado.Situacao);

            Identificar(client, gestorA);
            using var alterada = await client.PutAsJsonAsync(atualizar, edicao with { conteudo = "Corpo alterado novamente", versao = aprovado.Versao });
            Assert.Equal(HttpStatusCode.OK, alterada.StatusCode);
            var atual = await Consultar(client, url);
            Assert.Equal(SituacaoAprovacaoProcedimento.Rascunho, atual.Situacao);
            Identificar(client, autor);
            using var tentativa = await client.PostAsJsonAsync(url + "/publicar", new { atual.Versao });
            Assert.Equal(HttpStatusCode.Conflict, tentativa.StatusCode);
            Identificar(client, leitor);
            Assert.Contains("Corpo vigente", await client.GetStringAsync(publicado));

            Identificar(client, gestorA);
            var paraAdmin = await Enviar(client, url, atual, "Admin");
            Assert.True(paraAdmin.SomenteAdmin);
            Assert.DoesNotContain(paraAdmin.Departamentos, d => d.Aprovado);
            using var decisaoGestor = await client.PostAsJsonAsync(url + "/decisao", new { paraAdmin.Versao, aprovar = true });
            Assert.Equal(HttpStatusCode.Forbidden, decisaoGestor.StatusCode);

            Identificar(client, admin);
            using var direto = await client.PutAsJsonAsync(atualizar, edicao with { status = 1, versao = paraAdmin.Versao });
            Assert.Equal(HttpStatusCode.Forbidden, direto.StatusCode);
            var decisaoAdmin = await Decidir(client, url, paraAdmin, true);
            Assert.Equal(2, decisaoAdmin.Departamentos.Count(d => d.Aprovado));
            using var publicou = await client.PostAsJsonAsync(url + "/publicar", new { decisaoAdmin.Versao });
            Assert.Equal(HttpStatusCode.NoContent, publicou.StatusCode);
            Identificar(client, leitor);
            Assert.Contains("Corpo alterado novamente", await client.GetStringAsync(publicado));
            var persistido = await db.Procedimentos.AsNoTracking().SingleAsync(p => p.Id == id);
            Assert.Equal(autor.Id, persistido.AutorId);
            Assert.Equal(gestorA.Id, persistido.AtualizadoPorId);
            var snapshot = await client.GetFromJsonAsync<DetalheVersao>($"/app/v1/procedimento/{id}/versoes/1", Json);
            Assert.Equal(admin.Id, snapshot!.Publicacao.PublicadorId);
            Assert.All(snapshot.Aprovacao!.Decisoes, d => Assert.Equal(admin.Id, d.GestorId));
        }
        finally
        {
            pasta.Delete(recursive: true);
        }
    }

    [MySqlGmudFact]
    public async Task EditorEditaProcedimentoDeAdminComEscopoAtualSemAlterarMetadados()
    {
        await using var db = mysql.AbrirContexto();
        var a = new Departamento("Revisão colaborativa");
        var b = new Departamento("Outro departamento");
        var admin = await ObterAdminAsync(db);
        var editor = ContentAccessTests.AdicionarPerfil(db, "Editor da revisão", "editor", a);
        editor.Departamentos.Add(b);
        var externo = ContentAccessTests.AdicionarPerfil(db, "Editor externo", "editor", b);
        var leitor = ContentAccessTests.AdicionarPerfil(db, "Leitor da revisão", "leitor", a);
        var procedimento = new Procedimento("Procedimento vigente", admin.Id, admin, StatusProcedimento.Publicado,
            "Descrição", [a], "Conteúdo vigente") { NivelAutor = ContentAccess.Admin };
        db.Add(procedimento);
        await db.SaveChangesAsync();

        var pasta = Directory.CreateTempSubdirectory("rapidwiki-procedure-editor-");
        try
        {
            await using var app = await ContentAccessTests.IniciarApiAsync(db.Database.GetConnectionString()!, pasta.FullName);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            var id = procedimento.Id;
            const string raiz = "/app/v1/procedimento";
            const string atualizar = raiz + "/update_procedimento";
            var leitura = raiz + $"/get_procedimento_by_id/{id}";
            var edicao = raiz + $"/get_procedimento_for_edit/{id}";
            var fluxo = raiz + $"/{id}/aprovacao";
            var visibilidade = $"/app/v1/conteudo/procedimentos/{id}/visibilidade";
            var dados = new { id, titulo = "Revisão inédita", descricao = procedimento.Descricao,
                conteudo = "Conteúdo privado da revisão", departamentosIds = new[] { a.Id }, status = 0, versao = 0L };
            Identificar(client, externo);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(edicao)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(atualizar, dados)).StatusCode);
            Identificar(client, leitor);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(atualizar, dados)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(edicao)).StatusCode);

            Identificar(client, editor);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(edicao)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(visibilidade, new { nivelMinimo = 1 })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await client.PutAsJsonAsync(atualizar, dados with { departamentosIds = new[] { a.Id, b.Id } })).StatusCode);

            var salvamentos = await Task.WhenAll(client.PutAsJsonAsync(atualizar, dados),
                client.PutAsJsonAsync(atualizar, dados with { conteudo = "Outra revisão concorrente" }));
            Assert.Single(salvamentos, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Single(salvamentos, r => r.StatusCode == HttpStatusCode.Conflict);
            var rascunho = await Consultar(client, fluxo);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(fluxo + "/enviar",
                new { rascunho.Versao, encaminhamento = "Autoaprovar" })).StatusCode);
            var emAprovacao = await Enviar(client, fluxo, rascunho);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(fluxo + "/decisao",
                new { emAprovacao.Versao, aprovar = true })).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(fluxo + "/publicar",
                new { emAprovacao.Versao })).StatusCode);
            Identificar(client, leitor);
            Assert.Contains("Conteúdo vigente", System.Text.RegularExpressions.Regex.Unescape(await client.GetStringAsync(leitura)));

            editor.Departamentos.Remove(a);
            await db.SaveChangesAsync();
            Identificar(client, editor);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(edicao)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await client.PutAsJsonAsync(atualizar, dados with { versao = emAprovacao.Versao })).StatusCode);

            Identificar(client, admin);
            var aprovada = await Decidir(client, fluxo, emAprovacao, true);
            Identificar(client, editor);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(fluxo + "/publicar",
                new { aprovada.Versao })).StatusCode);
            Identificar(client, admin);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(fluxo + "/publicar",
                new { aprovada.Versao })).StatusCode);
            Assert.Equal(admin.Id, (await db.Procedimentos.AsNoTracking().SingleAsync(p => p.Id == id)).AutorId);
        }
        finally { pasta.Delete(recursive: true); }
    }

    private static async Task<Usuario> ObterAdminAsync(RapidWiki.Infrastructure.Persistence.RapidWikiDbContext db) =>
        await db.Usuarios.SingleOrDefaultAsync(item => item.Nome == "Admin")
        ?? ContentAccessTests.AdicionarPerfil(db, "Admin", "admin");

    private static void Identificar(HttpClient client, Usuario usuario)
    {
        client.DefaultRequestHeaders.Remove("X-Test-User");
        client.DefaultRequestHeaders.Add("X-Test-User", usuario.Id.ToString());
    }

    private static async Task<EstadoAprovacaoProcedimento> Consultar(HttpClient client, string url) =>
        (await client.GetFromJsonAsync<EstadoAprovacaoProcedimento>(url, Json))!;

    private static async Task<EstadoAprovacaoProcedimento> Enviar(HttpClient client, string url,
        EstadoAprovacaoProcedimento estado, string? encaminhamento = null)
    {
        using var response = await client.PostAsJsonAsync(url + "/enviar", new { estado.Versao, encaminhamento });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<EstadoAprovacaoProcedimento>(Json))!;
    }

    private static async Task<EstadoAprovacaoProcedimento> Decidir(HttpClient client, string url,
        EstadoAprovacaoProcedimento estado, bool aprovar, string? parecer = null)
    {
        using var response = await client.PostAsJsonAsync(url + "/decisao", new { estado.Versao, aprovar, parecer });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<EstadoAprovacaoProcedimento>(Json))!;
    }
}
