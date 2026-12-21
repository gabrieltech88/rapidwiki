using MediatR;
using System.Text.Json;
using RapidWiki.Application.Atividades;
using RapidWiki.Application.ProcedimentoAprovacoes;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Avisos;
using RapidWiki.Infrastructure.Avisos;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.MapasMentais;
using RapidWiki.Application.Versoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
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
        var admin = await ObterAdminAsync(db);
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
            const string criar = "/app/v1/procedimento/create_procedimento";
            await PublicationAssertions.FalhaNaOutboxRevertePublicacaoAsync(db, () => client.PostAsJsonAsync(criar, original));
            Assert.False(await db.Procedimentos.AnyAsync(p => p.Titulo == original.titulo));
            using var criado = await client.PostAsJsonAsync(criar, original);
            criado.EnsureSuccessStatusCode();
            var id = await criado.Content.ReadFromJsonAsync<Guid>();
            var primeiroAviso = await db.Set<Aviso>().AsNoTracking().SingleAsync(item => item.RecursoId == id);
            var caminhoAviso = $"/app/v1/avisos/{primeiroAviso.Id}";
            var avisoLeitor = await clienteA.GetFromJsonAsync<AvisoDetalhe>(caminhoAviso, Json);
            Assert.True(avisoLeitor!.Resumo.CienciaPendente);
            Assert.Equal("Novo procedimento publicado", avisoLeitor.Resumo.Titulo);
            Assert.Equal(admin.Nome, avisoLeitor.Resumo.Autor);
            Assert.NotNull(avisoLeitor.Resumo.PublicadoEm);
            Assert.Contains(original.titulo, avisoLeitor.Conteudo);
            Assert.Contains(a.Nome, avisoLeitor.Conteudo);
            Assert.Equal($"/procedures/{id}", avisoLeitor.RecursoPath);
            await Verificar(clienteB, caminhoAviso, HttpStatusCode.NotFound);
            var ciencia = caminhoAviso + "/versoes/1/ciencia";
            Assert.Equal(HttpStatusCode.NotFound, (await clienteB.PutAsync(ciencia, null)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await clienteA.PutAsync(ciencia, null)).StatusCode);
            Assert.False((await clienteA.GetFromJsonAsync<AvisoDetalhe>(caminhoAviso, Json))!.Resumo.CienciaPendente);
            var historico = $"/app/v1/procedimento/{id}/versoes";
            const string atualizar = "/app/v1/procedimento/update_procedimento";

            var revisao = new { id, titulo = "Segunda publicação", original.descricao, departamentosIds = new[] { a.Id, b.Id },
                conteudo = "Novo conteúdo", status = 0, versao = 0 };
            using var salvo = await client.PutAsJsonAsync(atualizar, revisao);
            salvo.EnsureSuccessStatusCode();
            Assert.Equal(original.conteudo, (await clienteA.GetFromJsonAsync<DetalheVersao>(historico + "/1"))!.Conteudo);
            Assert.Single((await clienteA.GetFromJsonAsync<ResumoVersao[]>(historico))!);
            Assert.Equal(1, await db.Set<Aviso>().CountAsync(item => item.RecursoId == id));

            var aprovacaoUrl = $"/app/v1/procedimento/{id}/aprovacao";
            var rascunho = (await client.GetFromJsonAsync<EstadoAprovacaoProcedimento>(aprovacaoUrl, Json))!;
            using var envio = await client.PostAsJsonAsync(aprovacaoUrl + "/enviar",
                new { rascunho.Versao, encaminhamento = "Autoaprovar" });
            envio.EnsureSuccessStatusCode();
            var aprovado = (await envio.Content.ReadFromJsonAsync<EstadoAprovacaoProcedimento>(Json))!;
            await PublicationAssertions.FalhaNaOutboxRevertePublicacaoAsync(db,
                () => client.PostAsJsonAsync(aprovacaoUrl + "/publicar", new { aprovado.Versao }));
            Assert.Equal(1L, await db.Procedimentos.Where(p => p.Id == id).Select(p => p.NumeroPublicacao).SingleAsync());
            Assert.True(await db.ProcedimentosRascunhos.AnyAsync(rascunho => rascunho.ProcedimentoId == id));
            using var publicado = await client.PostAsJsonAsync(aprovacaoUrl + "/publicar", new { aprovado.Versao });
            publicado.EnsureSuccessStatusCode();
            using var reenvio = await client.PostAsJsonAsync(aprovacaoUrl + "/publicar", new { aprovado.Versao });
            Assert.Equal(HttpStatusCode.Conflict, reenvio.StatusCode);
            var anterior = await clienteA.GetFromJsonAsync<DetalheVersao>(historico + "/1");
            Assert.Equal(original.titulo, anterior!.Titulo);
            Assert.Equal(original.conteudo, anterior.Conteudo);
            Assert.Equal(new long[] { 2, 1 }, (await clienteA.GetFromJsonAsync<ResumoVersao[]>(historico))!.Select(v => v.Numero));
            Assert.Equal(2, Assert.Single((await clienteB.GetFromJsonAsync<ResumoVersao[]>(historico))!).Numero);
            await Verificar(clienteB, historico + "/1", HttpStatusCode.NotFound);
            await Verificar(clienteA, url, HttpStatusCode.OK);
            await Verificar(clienteB, url, HttpStatusCode.NotFound);
            await Verificar(clienteA, anexo, HttpStatusCode.OK);
            var avisos = await db.Set<Aviso>().Where(item => item.RecursoId == id).Include(item => item.Destinatarios)
                .AsNoTracking().ToListAsync();
            Assert.Equal(2, avisos.Count);
            Assert.All(avisos, aviso =>
            {
                Assert.True(aviso.Automatico);
                Assert.True(aviso.RequerCiencia);
                Assert.Contains(aviso.Destinatarios, dest => dest.UsuarioId == admin.Id);
            });
            var avisosIds = avisos.Select(aviso => aviso.Id).ToArray();
            var eventos = await db.Set<OutboxEvent>().Where(item => item.ResourceKind == AvisoAutomaticoNotificationAccess.Kind &&
                avisosIds.Contains(item.ResourceId)).Select(item => item.ResourceId).ToListAsync();
            Assert.Equal(avisosIds.Order(), eventos.Order());
            var atividades = (await client.GetFromJsonAsync<PaginaAtividades>($"/app/v1/procedimento/{id}/atividades"))!.Itens;
            Assert.Equal(new long?[] { 2, 1 }, atividades.Where(a => a.Acao == "Publicacao").Select(a => a.NumeroPublicacao));
            var atualizacao = Assert.Single(avisos, aviso => aviso.Destinatarios.Any(dest => dest.UsuarioId == leitorB.Id));
            Assert.Equal("Procedimento atualizado", atualizacao.Titulo);
            Assert.Contains(revisao.titulo, atualizacao.Conteudo);
            Assert.Contains(a.Nome, atualizacao.Conteudo);
            Assert.Contains(b.Nome, atualizacao.Conteudo);
            using var excluir = await client.DeleteAsync($"/app/v1/arquivo/delete_arquivo/{arquivo.Id}");
            Assert.Equal(HttpStatusCode.Conflict, excluir.StatusCode);

            using var restrito = await client.PutAsJsonAsync($"/app/v1/conteudo/procedimentos/{id}/visibilidade", new { nivelMinimo = 3 });
            restrito.EnsureSuccessStatusCode();
            await Verificar(clienteA, caminhoAviso, HttpStatusCode.NotFound);
            Assert.Equal(HttpStatusCode.NotFound, (await clienteA.PutAsync(ciencia, null)).StatusCode);
            Assert.DoesNotContain((await clienteA.GetFromJsonAsync<PaginaAvisos>("/app/v1/avisos", Json))!.Itens,
                item => avisosIds.Contains(item.Id));
            var politica = scope.ServiceProvider.GetServices<RapidWiki.Application.Communication.ICommunicationResourceAccess>()
                .OfType<AvisoAutomaticoNotificationAccess>().Single();
            Assert.False(await politica.CanReadAsync(leitorA.Id, primeiroAviso.Id, default));
            Assert.True(await politica.CanReadAsync(admin.Id, primeiroAviso.Id, default));
            await Verificar(clienteA, historico, HttpStatusCode.NotFound);
            await Verificar(clienteA, historico + "/1", HttpStatusCode.NotFound);
            await Verificar(clienteA, url, HttpStatusCode.NotFound);
        }
        finally { pasta.Delete(recursive: true); }
    }

    [MySqlGmudFact]
    public async Task HistoricoRespeitaNivelDaPublicacaoEPermissaoAtualNosDoisTipos()
    {
        await using var db = mysql.AbrirContexto();
        var departamento = new Departamento("Visibilidade histórica");
        var autor = ContentAccessTests.AdicionarPerfil(db, "Autor rebaixado", "leitor", departamento);
        var editor = ContentAccessTests.AdicionarPerfil(db, "Editor atual", "editor", departamento);
        var restritor = ContentAccessTests.AdicionarPerfil(db, "Restritor rebaixado", "leitor", departamento);
        var agora = DateTime.UtcNow;
        var procedimento = new Procedimento("Procedimento", autor.Id, autor, StatusProcedimento.Publicado,
            "Descrição", [departamento], "Conteúdo") { NivelAutor = ContentAccess.Editor };
        const string documento = """{"schemaVersion":2,"nos":[],"conexoes":[]}""";
        var mapa = new MapaMental(autor.Id, "Mapa", "Descrição", documento, [departamento], agora) { NivelAutor = ContentAccess.Editor };
        var snapshots = new List<VersaoPublicada>();

        // A primeira restrição foi aplicada por um Gestor, a segunda pelo próprio autor antes do rebaixamento.
        Registrar(new ContentAccess(restritor.Id, ContentAccess.Gestor), ContentAccess.Editor);
        mapa.IniciarRevisao(autor.Id, agora);
        Registrar(new ContentAccess(autor.Id, ContentAccess.Gestor), ContentAccess.Gestor);
        var gestor = new ContentAccess(autor.Id, ContentAccess.Gestor);
        gestor.AlterarVisibilidade(procedimento, ContentAccess.Leitor);
        gestor.AlterarVisibilidade(mapa, ContentAccess.Leitor);
        db.AddRange(procedimento, mapa);
        await db.SaveChangesAsync();

        var pasta = Directory.CreateTempSubdirectory("rapidwiki-versoes-visibilidade-");
        try
        {
            await using var app = await ContentAccessTests.IniciarApiAsync(db.Database.GetConnectionString()!, pasta.FullName);
            using var scope = app.Services.CreateScope();
            var repositorio = scope.ServiceProvider.GetRequiredService<IVersoesPublicadas>();
            foreach (var snapshot in snapshots)
                await repositorio.RegistrarAsync(snapshot, CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

            using var clienteAutor = Cliente(app.Urls.Single(), autor);
            using var clienteEditor = Cliente(app.Urls.Single(), editor);
            using var clienteRestritor = Cliente(app.Urls.Single(), restritor);
            var rotas = new[]
            {
                ($"/app/v1/procedimento/get_procedimento_by_id/{procedimento.Id}", $"/app/v1/procedimento/{procedimento.Id}/versoes"),
                ($"/app/v1/mapamental/{mapa.Id}", $"/app/v1/mapamental/{mapa.Id}/versoes")
            };
            foreach (var (atual, historico) in rotas)
            {
                await Verificar(clienteRestritor, atual, HttpStatusCode.OK);
                Assert.Empty((await clienteRestritor.GetFromJsonAsync<ResumoVersao[]>(historico))!);
                await Verificar(clienteRestritor, historico + "/1", HttpStatusCode.NotFound);

                var visivelAoEditor = Assert.Single((await clienteEditor.GetFromJsonAsync<ResumoVersao[]>(historico))!);
                Assert.Equal(1, visivelAoEditor.Numero);
                var detalhe = (await clienteEditor.GetFromJsonAsync<DetalheVersao>(historico + "/1"))!;
                Assert.Equal(ContentAccess.Editor, detalhe.NivelMinimo);
                Assert.Equal(ContentAccess.Gestor, detalhe.NivelRestricao);
                Assert.Equal(restritor.Id, detalhe.RestritoPorId);
                await Verificar(clienteEditor, historico + "/2", HttpStatusCode.NotFound);

                Assert.Equal(2, Assert.Single((await clienteAutor.GetFromJsonAsync<ResumoVersao[]>(historico))!).Numero);
                await Verificar(clienteAutor, historico + "/2", HttpStatusCode.OK);
                await Verificar(clienteAutor, historico + "/1", HttpStatusCode.NotFound);
            }

            var roleId = await db.UserRoles.Where(r => r.UserId == autor.Id).Select(r => r.RoleId).SingleAsync();
            var consultas = new[] { Permissions.Procedimentos.Consultar, Permissions.MapasMentais.Consultar };
            editor.Departamentos.Clear();
            db.RoleClaims.RemoveRange(await db.RoleClaims.Where(c => c.RoleId == roleId &&
                c.ClaimType == Permissions.Claim && consultas.Contains(c.ClaimValue!)).ToListAsync());
            await db.SaveChangesAsync();
            foreach (var (atual, historico) in rotas)
            {
                await Verificar(clienteAutor, atual, HttpStatusCode.Forbidden);
                await Verificar(clienteAutor, historico, HttpStatusCode.Forbidden);
                await Verificar(clienteAutor, historico + "/2", HttpStatusCode.Forbidden);
                await Verificar(clienteEditor, atual, HttpStatusCode.NotFound);
                await Verificar(clienteEditor, historico, HttpStatusCode.NotFound);
                await Verificar(clienteEditor, historico + "/1", HttpStatusCode.NotFound);
            }
        }
        finally { pasta.Delete(recursive: true); }

        void Registrar(ContentAccess acesso, int nivel)
        {
            acesso.AlterarVisibilidade(procedimento, nivel);
            acesso.AlterarVisibilidade(mapa, nivel);
            procedimento.RegistrarPublicacao();
            mapa.Publicar(agora);
            snapshots.Add(new(procedimento, autor.Id, agora));
            snapshots.Add(new(mapa, autor.Id));
        }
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
            Assert.False(await db.Set<Aviso>().AnyAsync(item => item.RecursoId == criado.Id));
            var revisao = new VersaoRevisao(criado.Rascunho!.RevisaoId, criado.Versao);
            await PublicationAssertions.FalhaNaOutboxRevertePublicacaoAsync(db,
                () => client.PostAsJsonAsync(url + "/publicacao", revisao));
            var aposFalha = (await client.GetFromJsonAsync<MapaMentalEmEdicao>(url + "/edicao"))!;
            Assert.Equal(revisao.RevisaoId, aposFalha.Rascunho?.RevisaoId);
            Assert.Null(aposFalha.Publicado);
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
            Assert.Equal(1, await db.Set<Aviso>().CountAsync(item => item.RecursoId == criado.Id));
            var segunda = new VersaoRevisao(alterado.Rascunho!.RevisaoId, alterado.Versao);
            var publica = await Task.WhenAll(client.PostAsJsonAsync(url + "/publicacao", segunda),
                client.PostAsJsonAsync(url + "/publicacao", segunda));
            using var r1 = publica[0];
            using var r2 = publica[1];
            Assert.Single(publica, r => r.IsSuccessStatusCode);
            Assert.Single(publica, r => r.StatusCode == HttpStatusCode.Conflict);
            using var repetida = await client.PostAsJsonAsync(url + "/publicacao", segunda);
            Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
            var avisos = db.Set<Aviso>().Where(item => item.RecursoId == criado.Id);
            Assert.Equal(2, await avisos.CountAsync());
            Assert.All(await avisos.ToListAsync(), aviso =>
            {
                Assert.True(aviso.Automatico);
                Assert.True(aviso.RequerCiencia);
            });
            Assert.Equal(2, await db.Set<OutboxEvent>().CountAsync(item =>
                item.ResourceKind == AvisoAutomaticoNotificationAccess.Kind && avisos.Any(aviso => aviso.Id == item.ResourceId)));
            Assert.Equal(new long[] { 2, 1 }, (await client.GetFromJsonAsync<ResumoVersao[]>(url + "/versoes"))!.Select(v => v.Numero));
            var anterior = await client.GetFromJsonAsync<DetalheVersao>(url + "/versoes/1");
            Assert.Equal(dados.titulo, anterior!.Titulo);
            Assert.NotNull(anterior.Mapa);

            var atividades = (await client.GetFromJsonAsync<PaginaAtividades>(url + "/atividades"))!.Itens;
            Assert.Equal(new[] { "Publicacao", "Edicao", "InicioRevisao", "Publicacao", "Criacao" },
                atividades.Select(a => a.Acao));
            Assert.All(atividades.Take(3), a => Assert.Equal(segunda.RevisaoId, a.RevisaoId));
            Assert.Equal(new long?[] { 2, 1 }, atividades.Where(a => a.Acao == "Publicacao").Select(a => a.NumeroPublicacao));

            var ultimo = (await publica.Single(r => r.IsSuccessStatusCode).Content.ReadFromJsonAsync<MapaMentalEmEdicao>())!;
            using var nova = await client.PostAsync(url + $"/revisao?versao={ultimo.Versao}", null);
            nova.EnsureSuccessStatusCode();
            var novaRevisao = (await nova.Content.ReadFromJsonAsync<MapaMentalEmEdicao>())!;
            var revisaoId = novaRevisao.Rascunho!.RevisaoId;
            using var scope = app.Services.CreateScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var no = new NoMapaMental(Guid.NewGuid(), "texto", "Anotação", 0, 0, 80, 40);
            var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            var edicaoNo = await sender.Send(new AplicarOperacaoColaborativa(editor.Id, criado.Id, revisaoId,
                new(Guid.NewGuid(), novaRevisao.Versao, "editar",
                    [new("nos", no.Id, null, JsonSerializer.SerializeToElement(no, json))]), new HashSet<Guid>()));
            var semEventoDeNo = (await client.GetFromJsonAsync<PaginaAtividades>(url + "/atividades"))!.Itens;
            Assert.Single(semEventoDeNo, a => a.RevisaoId == revisaoId);

            var metadados = new AplicarOperacaoColaborativa(editor.Id, criado.Id, revisaoId,
                new(Guid.NewGuid(), edicaoNo.Versao, "editar",
                    [new("dados", Guid.Empty, JsonSerializer.SerializeToElement(new { titulo = "Mapa revisado" }),
                        JsonSerializer.SerializeToElement(new { titulo = "Mapa com anotação" }))]), new HashSet<Guid>());
            var editados = await sender.Send(metadados);
            Assert.True((await sender.Send(metadados)).Duplicada);
            var aposColaboracao = (await client.GetFromJsonAsync<PaginaAtividades>(url + "/atividades"))!.Itens;
            var edicao = Assert.Single(aposColaboracao, a => a.RevisaoId == revisaoId && a.Acao == "Edicao");
            Assert.Equal(new[] { "titulo" }, edicao.Metadados?.Campos);
            using var descarte = await client.DeleteAsync(url + $"/revisao/{revisaoId}?versao={editados.Versao}");
            descarte.EnsureSuccessStatusCode();
            var descarteEvento = (await client.GetFromJsonAsync<PaginaAtividades>(url + "/atividades"))!.Itens[0];
            Assert.Equal("DescarteRevisao", descarteEvento.Acao);
            Assert.Equal(novaRevisao.Rascunho.RevisaoId, descarteEvento.RevisaoId);
        }
        finally { pasta.Delete(recursive: true); }
    }

    [MySqlGmudFact]
    public async Task UploadNotificaSomenteQuemPodeBaixarEAdminConfirmaCiencia()
    {
        await using var db = mysql.AbrirContexto();
        var dep = new Departamento("Aviso de arquivo");
        var admin = await ObterAdminAsync(db);
        var editor = ContentAccessTests.AdicionarPerfil(db, "Editor do arquivo", "editor", dep);
        var leitor = ContentAccessTests.AdicionarPerfil(db, "Leitor abaixo do nível", "leitor", dep);
        var semBaixar = ContentAccessTests.AdicionarPerfil(db, "Editor sem acesso ao download", "editor", dep,
            Permissions.Arquivos.Baixar);
        // Cada classe usa um banco próprio, mas seus métodos compartilham o mesmo fixture.
        await db.SaveChangesAsync();
        var pasta = Directory.CreateTempSubdirectory("rapidwiki-aviso-arquivo-");
        try
        {
            await using var app = await ContentAccessTests.IniciarApiAsync(db.Database.GetConnectionString()!, pasta.FullName);
            using var client = Cliente(app.Urls.Single(), editor);
            using var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent([1, 2, 3]), "file", "arquivo.txt");
            form.Add(new StringContent(dep.Id.ToString()), "departamentoIds");
            form.Add(new StringContent("1"), "nivelMinimo");
            using var upload = await client.PostAsync("/app/v1/arquivo/upload_arquivo", form);
            upload.EnsureSuccessStatusCode();
            var id = await upload.Content.ReadFromJsonAsync<Guid>();
            var aviso = await db.Set<Aviso>().Include(item => item.Destinatarios).SingleAsync(item => item.RecursoId == id);
            Assert.Equal(new[] { editor.Id, admin.Id }.Order(), aviso.Destinatarios.Select(item => item.UsuarioId).Order());
            var evento = await db.Set<OutboxEvent>().SingleAsync(item => item.ResourceId == aviso.Id);
            using var escopoWorker1 = app.Services.CreateScope();
            using var escopoWorker2 = app.Services.CreateScope();
            var worker1 = escopoWorker1.ServiceProvider.GetRequiredService<CommunicationProcessor>();
            var worker2 = escopoWorker2.ServiceProvider.GetRequiredService<CommunicationProcessor>();
            while ((await Task.WhenAll(worker1.ExpandAsync(default), worker2.ExpandAsync(default))).Any(item => item)) { }
            while ((await Task.WhenAll(worker1.DeliverAsync(default), worker2.DeliverAsync(default))).Any(item => item)) { }
            var entregas = await db.Set<CommunicationDelivery>().Where(item => item.EventId == evento.Id).ToListAsync();
            Assert.Equal(new[] { admin.Id, editor.Id }.Order(), entregas.Select(item => item.UserId).Order());
            Assert.All(entregas, item => Assert.Equal(DeliveryStatus.Delivered, item.Status));
            var caminhoAviso = $"/app/v1/avisos/{aviso.Id}";
            using var clienteAdmin = Cliente(app.Urls.Single(), admin);
            using var clienteLeitor = Cliente(app.Urls.Single(), leitor);
            using var clienteSemBaixar = Cliente(app.Urls.Single(), semBaixar);
            await Verificar(clienteLeitor, caminhoAviso, HttpStatusCode.NotFound);
            await Verificar(clienteSemBaixar, caminhoAviso, HttpStatusCode.NotFound);
            var detalhe = await clienteAdmin.GetFromJsonAsync<AvisoDetalhe>(caminhoAviso, Json);
            Assert.True(detalhe!.Resumo.CienciaPendente);
            Assert.Null(detalhe.Edicao);
            Assert.Equal($"/arquivo/download_arquivo/{id}", detalhe.RecursoPath);
            await Verificar(clienteAdmin, "/app/v1" + detalhe.RecursoPath, HttpStatusCode.OK);
            var ciencia = caminhoAviso + "/versoes/1/ciencia";
            using var confirmacao = await clienteAdmin.PutAsync(ciencia, null);
            using var repeticao = await clienteAdmin.PutAsync(ciencia, null);
            Assert.Equal(HttpStatusCode.NoContent, confirmacao.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, repeticao.StatusCode);
            Assert.Equal(1, await db.Set<CienciaAviso>().CountAsync(item => item.AvisoId == aviso.Id));
        }
        finally { pasta.Delete(recursive: true); }
    }

    private static async Task<Usuario> ObterAdminAsync(RapidWiki.Infrastructure.Persistence.RapidWikiDbContext db) =>
        await db.Usuarios.SingleOrDefaultAsync(item => item.Nome == "Admin")
        ?? ContentAccessTests.AdicionarPerfil(db, "Admin", "admin");

    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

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
