using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.MapasMentais;
using RapidWiki.Application.Versoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Authorization;

public sealed class PublishedVersionsTests(GmudMySqlFixture mysql) : IClassFixture<GmudMySqlFixture>
{
    [MySqlGmudFact]
    public async Task ProcedimentoPreservaConteudoEMidiaEAplicaVisibilidadeHistoricaEAtual()
    {
        await using var db = mysql.AbrirContexto();
        var a = new Departamento("Histórico A");
        var b = new Departamento("Histórico B");
        var admin = ContentAccessTests.AdicionarPerfil(db, "Admin", "admin");
        var leitorA = ContentAccessTests.AdicionarPerfil(db, "Leitor de A", "leitor", a);
        var leitorB = ContentAccessTests.AdicionarPerfil(db, "Leitor de B", "leitor", b);
        var arquivo = new Arquivo("anexo.txt", "text/plain", 3) { AutorId = admin.Id, NivelAutor = 3 };
        arquivo.Departamentos.Add(a);
        db.Add(arquivo);
        await db.SaveChangesAsync();

        var pasta = Directory.CreateTempSubdirectory("rapidwiki-versoes-");
        try
        {
            await using var app = await ContentAccessTests.IniciarApiAsync(db.Database.GetConnectionString()!, pasta.FullName);
            using var scope = app.Services.CreateScope();
            using var bytes = new MemoryStream([1, 2, 3]);
            await scope.ServiceProvider.GetRequiredService<IArquivoStorageService>().SaveAsync(arquivo.Id, arquivo.Nome, bytes);
            using var client = Cliente(app.Urls.Single(), admin);
            using var clienteA = Cliente(app.Urls.Single(), leitorA);
            using var clienteB = Cliente(app.Urls.Single(), leitorB);

            using var form = new MultipartFormDataContent();
            using var imagem = new ByteArrayContent([137, 80, 78, 71]);
            imagem.Headers.ContentType = new("image/png");
            form.Add(imagem, "file", "imagem.png");
            using var upload = await client.PostAsync("/app/v1/arquivo/upload_image", form);
            upload.EnsureSuccessStatusCode();
            var url = (await upload.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["url"];
            var anexo = $"/app/v1/arquivo/download_arquivo/{arquivo.Id}";
            var original = new
            {
                titulo = "Primeira publicação", descricao = "Descrição original", departamentosIds = new[] { a.Id },
                conteudo = $"![Imagem]({url})\n[Anexo]({anexo})", status = 1
            };
            using var criado = await client.PostAsJsonAsync("/app/v1/procedimento/create_procedimento", original);
            criado.EnsureSuccessStatusCode();
            var id = await criado.Content.ReadFromJsonAsync<Guid>();
            var historico = $"/app/v1/procedimento/{id}/versoes";
            const string atualizar = "/app/v1/procedimento/update_procedimento";

            var revisao = new { id, titulo = "Segunda publicação", original.descricao, departamentosIds = new[] { a.Id, b.Id },
                conteudo = "Novo conteúdo", status = 0 };
            using var salvo = await client.PutAsJsonAsync(atualizar, revisao);
            salvo.EnsureSuccessStatusCode();
            Assert.Equal(original.conteudo, (await clienteA.GetFromJsonAsync<DetalheVersao>(historico + "/1"))!.Conteudo);
            Assert.Single((await clienteA.GetFromJsonAsync<ResumoVersao[]>(historico))!);

            using var publicado = await client.PutAsJsonAsync(atualizar, revisao with { status = 1 });
            publicado.EnsureSuccessStatusCode();
            var anterior = await clienteA.GetFromJsonAsync<DetalheVersao>(historico + "/1");
            Assert.Equal(original.titulo, anterior!.Titulo);
            Assert.Equal(original.conteudo, anterior.Conteudo);
            Assert.Equal(new long[] { 2, 1 }, (await clienteA.GetFromJsonAsync<ResumoVersao[]>(historico))!.Select(v => v.Numero));
            Assert.Equal(2, Assert.Single((await clienteB.GetFromJsonAsync<ResumoVersao[]>(historico))!).Numero);
            await Verificar(clienteB, historico + "/1", HttpStatusCode.NotFound);
            await Verificar(clienteA, url, HttpStatusCode.OK);
            await Verificar(clienteB, url, HttpStatusCode.NotFound);
            await Verificar(clienteA, anexo, HttpStatusCode.OK);
            using var excluir = await client.DeleteAsync($"/app/v1/arquivo/delete_arquivo/{arquivo.Id}");
            Assert.Equal(HttpStatusCode.Conflict, excluir.StatusCode);

            using var restrito = await client.PutAsJsonAsync($"/app/v1/conteudo/procedimentos/{id}/visibilidade", new { nivelMinimo = 3 });
            restrito.EnsureSuccessStatusCode();
            await Verificar(clienteA, historico + "/1", HttpStatusCode.NotFound);
            await Verificar(clienteA, url, HttpStatusCode.NotFound);
        }
        finally { pasta.Delete(recursive: true); }
    }

    [MySqlGmudFact]
    public async Task MapaPublicaUmaVezPorRevisaoMesmoComRequisicoesConcorrentes()
    {
        await using var db = mysql.AbrirContexto();
        var dep = new Departamento("Histórico de mapas");
        var editor = ContentAccessTests.AdicionarPerfil(db, "Editor de mapas", "editor", dep);
        await db.SaveChangesAsync();
        var pasta = Directory.CreateTempSubdirectory("rapidwiki-mapa-versoes-");
        try
        {
            await using var app = await ContentAccessTests.IniciarApiAsync(db.Database.GetConnectionString()!, pasta.FullName);
            using var client = Cliente(app.Urls.Single(), editor);
            const string mapas = "/app/v1/mapamental";
            var dados = new { titulo = "Mapa publicado", descricao = "Descrição", departamentosIds = new[] { dep.Id },
                conteudo = new { schemaVersion = 2, nos = Array.Empty<object>(), conexoes = Array.Empty<object>() } };
            using var resposta = await client.PostAsJsonAsync(mapas, dados);
            resposta.EnsureSuccessStatusCode();
            var criado = (await resposta.Content.ReadFromJsonAsync<MapaMentalEmEdicao>())!;
            var url = $"{mapas}/{criado.Id}";
            var revisao = new VersaoRevisao(criado.Rascunho!.RevisaoId, criado.Versao);
            using var primeira = await client.PostAsJsonAsync(url + "/publicacao", revisao);
            primeira.EnsureSuccessStatusCode();
            var publicado = (await primeira.Content.ReadFromJsonAsync<MapaMentalEmEdicao>())!;
            using var aberta = await client.PostAsync(url + $"/revisao?versao={publicado.Versao}", null);
            aberta.EnsureSuccessStatusCode();
            var abertaDados = (await aberta.Content.ReadFromJsonAsync<MapaMentalEmEdicao>())!;
            using var editado = await client.PutAsJsonAsync(url + "/revisao", new
            {
                revisaoId = abertaDados.Rascunho!.RevisaoId, abertaDados.Versao, dados = dados with { titulo = "Mapa revisado" }
            });
            editado.EnsureSuccessStatusCode();
            var alterado = (await editado.Content.ReadFromJsonAsync<MapaMentalEmEdicao>())!;
            var segunda = new VersaoRevisao(alterado.Rascunho!.RevisaoId, alterado.Versao);
            var publica = await Task.WhenAll(client.PostAsJsonAsync(url + "/publicacao", segunda),
                client.PostAsJsonAsync(url + "/publicacao", segunda));
            using var r1 = publica[0];
            using var r2 = publica[1];
            Assert.Single(publica, r => r.IsSuccessStatusCode);
            Assert.Single(publica, r => r.StatusCode == HttpStatusCode.Conflict);
            Assert.Equal(new long[] { 2, 1 }, (await client.GetFromJsonAsync<ResumoVersao[]>(url + "/versoes"))!.Select(v => v.Numero));
            var anterior = await client.GetFromJsonAsync<DetalheVersao>(url + "/versoes/1");
            Assert.Equal(dados.titulo, anterior!.Titulo);
            Assert.NotNull(anterior.Mapa);
        }
        finally { pasta.Delete(recursive: true); }
    }

    private static HttpClient Cliente(string url, Usuario usuario)
    {
        var client = new HttpClient { BaseAddress = new Uri(url) };
        client.DefaultRequestHeaders.Add("X-Test-User", usuario.Id.ToString());
        return client;
    }

    private static async Task Verificar(HttpClient client, string url, HttpStatusCode codigo)
    {
        using var resposta = await client.GetAsync(url);
        Assert.Equal(codigo, resposta.StatusCode);
    }
}
