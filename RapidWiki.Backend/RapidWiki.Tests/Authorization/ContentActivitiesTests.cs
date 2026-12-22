using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Atividades;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Authorization;

public sealed class ContentActivitiesTests(GmudMySqlFixture mysql) : IClassFixture<GmudMySqlFixture>
{
    [MySqlGmudFact]
    public async Task PaginaAtividadesAutorizadasEReverteEdicaoQuandoEventoFalha()
    {
        await using var db = mysql.AbrirContexto();
        var departamento = new Departamento("Departamento de atividades");
        var outro = new Departamento("Outro departamento de atividades");
        var admin = ContentAccessTests.AdicionarPerfil(db, "Admin", "admin");
        var leitor = ContentAccessTests.AdicionarPerfil(db, "Leitor de atividades", "leitor", departamento);
        var externo = ContentAccessTests.AdicionarPerfil(db, "Leitor externo", "leitor", outro);
        var semConsulta = ContentAccessTests.AdicionarPerfil(db, "Leitor sem consulta", "leitor", departamento,
            Permissions.Procedimentos.Consultar);
        var legado = new Procedimento("Legado", admin.Id, admin, StatusProcedimento.Publicado, "Descrição",
            [departamento], "Conteúdo");
        db.Add(legado);
        await db.SaveChangesAsync();

        var pasta = Directory.CreateTempSubdirectory("rapidwiki-atividades-");
        try
        {
            await using var app = await ContentAccessTests.IniciarApiAsync(db.Database.GetConnectionString()!, pasta.FullName);
            using var cliente = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            const string raiz = "/app/v1/procedimento";
            const string atualizar = raiz + "/update_procedimento";
            Identificar(admin);
            Assert.Empty((await Ler($"{raiz}/{legado.Id}/atividades")).Itens);

            var dados = new { titulo = "Procedimento", descricao = "Descrição",
                departamentosIds = new[] { departamento.Id }, conteudo = "Publicado", status = 1 };
            using var criado = await cliente.PostAsJsonAsync(raiz + "/create_procedimento", dados);
            criado.EnsureSuccessStatusCode();
            var id = await criado.Content.ReadFromJsonAsync<Guid>();
            var url = $"{raiz}/{id}/atividades";
            var edicao = new { id, dados.titulo, dados.descricao, dados.departamentosIds, conteudo = "Rascunho 0", status = 0, versao = 0 };
            for (var indice = 0; indice < 21; indice++)
            {
                using var editado = await cliente.PutAsJsonAsync(atualizar, edicao with { conteudo = $"Rascunho {indice}", versao = indice });
                editado.EnsureSuccessStatusCode();
            }
            using (var repetido = await cliente.PutAsJsonAsync(atualizar, edicao with { conteudo = "Rascunho 20", versao = 21 }))
                repetido.EnsureSuccessStatusCode();

            var primeira = await Ler(url);
            Assert.Equal(20, primeira.Itens.Count);
            Assert.Equal(primeira.Itens[^1].Id, primeira.ProximoAntesDe);
            var segunda = await Ler($"{url}?antesDe={primeira.ProximoAntesDe}");
            Assert.Null(segunda.ProximoAntesDe);
            var todos = primeira.Itens.Concat(segunda.Itens).ToArray();
            Assert.Equal(24, todos.Length);
            Assert.Equal(todos.Select(a => a.Id).OrderDescending(), todos.Select(a => a.Id));
            Assert.Equal(new[] { "InicioRevisao", "Publicacao", "Criacao" }, todos.TakeLast(3).Select(a => a.Acao));
            Assert.Single(todos.Where(a => a.Acao == "Edicao").Select(a => a.RevisaoId).Distinct());
            Assert.All(todos, a =>
            {
                Assert.Equal(admin.Id, a.AtorId);
                Assert.Equal(DateTimeKind.Utc, a.OcorridoEm.Kind);
            });

            Identificar(leitor);
            Assert.Equal(new[] { "Publicacao", "Criacao" }, (await Ler(url)).Itens.Select(a => a.Acao));
            Identificar(externo);
            await Status(url, HttpStatusCode.NotFound);
            Identificar(semConsulta);
            await Status(url, HttpStatusCode.Forbidden);
            Identificar(admin);
            await Status(url + "?antesDe=0", HttpStatusCode.BadRequest);

            // Uma falha na inserção invalida o salvamento, inclusive a alteração do rascunho.
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER BloquearAtividadeTeste BEFORE INSERT ON AtividadesConteudo FOR EACH ROW
                SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Falha de atividade simulada'
                """);
            try
            {
                using var falhou = await cliente.PutAsJsonAsync(atualizar, edicao with { conteudo = "Não persistir", versao = 21 });
                Assert.Equal(HttpStatusCode.InternalServerError, falhou.StatusCode);
                Assert.Equal("Rascunho 20", await db.ProcedimentosRascunhos.AsNoTracking()
                    .Where(r => r.ProcedimentoId == id).Select(r => r.Conteudo).SingleAsync());
                Assert.Equal(primeira.Itens[0].Id, (await Ler(url)).Itens[0].Id);
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync("DROP TRIGGER BloquearAtividadeTeste");
            }

            using var descartado = await cliente.DeleteAsync(raiz + $"/delete_rascunho/{id}");
            descartado.EnsureSuccessStatusCode();
            Assert.Equal("DescarteRevisao", (await Ler(url)).Itens[0].Acao);

            using var restrito = await cliente.PutAsJsonAsync($"/app/v1/conteudo/procedimentos/{id}/visibilidade",
                new { nivelMinimo = ContentAccess.Admin });
            restrito.EnsureSuccessStatusCode();
            var visibilidade = (await Ler(url)).Itens[0];
            Assert.Equal("AlteracaoVisibilidade", visibilidade.Acao);
            Assert.Equal(ContentAccess.Leitor, visibilidade.Metadados?.NivelAnterior);
            Assert.Equal(ContentAccess.Admin, visibilidade.Metadados?.NivelNovo);

            var persistido = await db.Set<AtividadeConteudo>().SingleAsync(a => a.Id == visibilidade.Id);
            db.Remove(persistido);
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

            Identificar(leitor);
            await Status(url, HttpStatusCode.NotFound);

            void Identificar(Usuario usuario)
            {
                cliente.DefaultRequestHeaders.Remove("X-Test-User");
                cliente.DefaultRequestHeaders.Add("X-Test-User", usuario.Id.ToString());
            }

            async Task<PaginaAtividades> Ler(string rota) =>
                (await cliente.GetFromJsonAsync<PaginaAtividades>(rota))!;

            async Task Status(string rota, HttpStatusCode esperado)
            {
                using var resposta = await cliente.GetAsync(rota);
                Assert.Equal(esperado, resposta.StatusCode);
            }
        }
        finally { pasta.Delete(recursive: true); }
    }
}
