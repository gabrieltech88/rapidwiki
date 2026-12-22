using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RapidWiki.Application.Atividades;
using RapidWiki.Application.Versoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
using RapidWiki.Infrastructure.Avisos;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;
using RapidWiki.Tests.Authorization;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Migrations;

public sealed class MigracaoHistoricaTests : IAsyncLifetime
{
    private const string Versao121 = "20261214150223_GmudDocumentacoesEComunicacaoUsuario";
    private const string DevAnterior = "20261221190538_EncaminhamentoRevisaoProcedimento";
    private const string Senha = "Senha.Ficticia.62!";
    private const string EmailAdmin = "admin@example.test";
    private const string EmailEditor = "editor@example.test";
    private const string EmailLeitor = "leitor@example.test";
    private const string EmailExterno = "externo@example.test";
    private static readonly DateTime CriadoEm = new(2026, 12, 10, 12, 30, 0, DateTimeKind.Utc);
    private readonly GmudMySqlFixture _mysql = new();

    public Task InitializeAsync() => _mysql.InicializarAsync(Versao121);
    public Task DisposeAsync() => _mysql.DisposeAsync();

    [MySqlGmudFact]
    public async Task MigraV121PreservandoAcessoCredenciaisConteudoEFluxos()
    {
        await using var db = _mysql.AbrirContexto();
        var departamento = new Departamento("Departamento do ensaio");
        var outroDepartamento = new Departamento("Departamento externo");
        var pessoas = await AdicionarContas(db, departamento, outroDepartamento);
        await db.SaveChangesAsync();
        var admin = pessoas[EmailAdmin];
        var editor = pessoas[EmailEditor];
        var publicado = Guid.NewGuid();
        var rascunho = Guid.NewGuid();
        var arquivo = Guid.NewGuid();
        var imagemPublicada = $"{Guid.NewGuid():N}.png";
        var imagemRascunho = $"{Guid.NewGuid():N}.png";
        var conteudo = $"![Imagem](/app/v1/arquivo/image/{imagemPublicada}) [Arquivo](/app/v1/arquivo/download_arquivo/{arquivo})";
        await InserirProcedimento(db, publicado, editor.Id, departamento.Id, 1, conteudo);
        await InserirProcedimento(db, rascunho, editor.Id, departamento.Id, 0,
            $"![Rascunho](/app/v1/arquivo/image/{imagemRascunho})");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Arquivos (Id, Nome, Tipo, TamanhoBytes, CriadoEm)
            VALUES ({arquivo}, 'legado.txt', 'text/plain', 10, {CriadoEm})
            """);
        var gmud = await InserirGmud(db, admin.Id, editor.Id);
        var papeisAntes = await db.UserRoles.OrderBy(r => r.UserId).Select(r => new { r.UserId, r.RoleId }).ToListAsync();
        Assert.Equal(18, (await db.Database.GetPendingMigrationsAsync()).Count());

        var pasta = Directory.CreateTempSubdirectory("rapidwiki-migration-");
        try
        {
            var pastaImagens = Directory.CreateDirectory(Path.Combine(pasta.FullName, "images"));
            var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aWioAAAAASUVORK5CYII=");
            foreach (var nome in new[] { imagemPublicada, imagemRascunho })
                await File.WriteAllBytesAsync(Path.Combine(pastaImagens.FullName, nome), bytes);

            await using var app = await ContentAccessTests.IniciarApiAsync(
                db.Database.GetConnectionString()!, pasta.FullName, EmailAdmin);
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
                { BaseAddress = new Uri(app.Urls.Single()) };
            // Emite um ticket do Identity com o formato anterior à v1.3 na mesma API de teste.
            var cookieOptions = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ApplicationScheme);
            var emitirTicketAtual = cookieOptions.Events.OnSigningIn;
            cookieOptions.Events.OnSigningIn = _ => Task.CompletedTask;
            var cookieAntigo = await Entrar(http, EmailLeitor, "User");
            cookieOptions.Events.OnSigningIn = emitirTicketAtual;

            await db.Database.MigrateAsync();
            await using (var scope = app.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();

            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.Equal(papeisAntes, await db.UserRoles.OrderBy(r => r.UserId).Select(r => new { r.UserId, r.RoleId }).ToListAsync());
            var gestor = await db.Roles.SingleAsync(r => r.Name == "Gestor");
            Assert.False(await db.UserRoles.AnyAsync(r => r.RoleId == gestor.Id));
            foreach (var (email, antes) in pessoas)
            {
                var depois = await db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
                Assert.Equal(antes.Id, depois.Id);
                Assert.Equal(antes.PasswordHash, depois.PasswordHash);
                Assert.Equal(antes.EmailConfirmed, depois.EmailConfirmed);
                Assert.Equal(antes.SecurityStamp, depois.SecurityStamp);
                var depto = email == EmailExterno ? outroDepartamento : departamento;
                Assert.Equal(depto.Id, await db.Usuarios.AsNoTracking().Where(u => u.Id == depois.Id)
                    .SelectMany(u => u.Departamentos).Select(d => d.Id).SingleAsync());
            }

            var procedimentos = await db.Procedimentos.AsNoTracking().Include(p => p.Departamentos).ToListAsync();
            Assert.Equal(2, procedimentos.Count);
            Assert.All(procedimentos, p =>
            {
                Assert.Equal(editor.Id, p.AutorId);
                Assert.Equal(CriadoEm, p.CriadoEm);
                Assert.Null(p.AtualizadoPorId);
                Assert.Equal(departamento.Id, Assert.Single(p.Departamentos).Id);
            });
            Assert.Equal(StatusProcedimento.Rascunho, procedimentos.Single(p => p.Id == rascunho).Status);
            Assert.Equal(1, procedimentos.Single(p => p.Id == publicado).NumeroPublicacao);
            Assert.Empty(await db.ProcedimentosRascunhos.ToListAsync());
            Assert.Empty(await db.Set<ImagemProcedimento>().ToListAsync());
            Assert.Equal(arquivo, Assert.Single(await db.Set<ArquivoDaVersao>().ToListAsync()).ArquivoId);
            Assert.Equal(2, await db.Set<AtividadeConteudo>().CountAsync());
            Assert.Empty(await db.Set<Aviso>().ToListAsync());
            Assert.Empty(await db.Set<OutboxEvent>().ToListAsync());
            Assert.Empty(await db.Set<CommunicationDelivery>().ToListAsync());

            UsarCookie(http, cookieAntigo);
            using var sessaoAntiga = await http.GetAsync("/app/v1/auth/me");
            Assert.Equal(HttpStatusCode.Unauthorized, sessaoAntiga.StatusCode);
            var cookieLeitor = await Entrar(http, EmailLeitor, "User");
            UsarCookie(http, cookieLeitor);
            using var sessaoNova = await http.GetAsync("/app/v1/auth/me");
            sessaoNova.EnsureSuccessStatusCode();
            await db.Database.MigrateAsync();
            using var sessaoMantida = await http.GetAsync("/app/v1/auth/me");
            sessaoMantida.EnsureSuccessStatusCode();
            Assert.Equal(2, await db.Set<AtividadeConteudo>().CountAsync());

            var rota = $"/app/v1/procedimento/{publicado}";
            var imagem = $"/app/v1/arquivo/image/{imagemPublicada}";
            var imagemDoRascunho = $"/app/v1/arquivo/image/{imagemRascunho}";
            var versao = Assert.Single((await http.GetFromJsonAsync<ResumoVersao[]>(rota + "/versoes"))!);
            Assert.True(versao.Legado);
            Assert.Equal(1, versao.Numero);
            Assert.NotNull(versao.CapturadoEm);
            Assert.True(versao.CapturadoEm > CriadoEm);
            Assert.Null(versao.PublicadoEm);
            Assert.Null(versao.Publicador);
            Assert.Null(versao.PublicadorId);

            var detalhe = (await http.GetFromJsonAsync<DetalheVersao>(rota + "/versoes/1"))!;
            Assert.Equal(editor.Id, detalhe.AutorId);
            Assert.Equal(conteudo, detalhe.Conteudo);
            Assert.Equal("Procedimento do ensaio", detalhe.Titulo);
            Assert.Equal("Descrição preservada", detalhe.Descricao);
            Assert.Equal(departamento.Id, Assert.Single(detalhe.Departamentos).DepartamentoId);
            Assert.Null(detalhe.Aprovacao);
            var criacao = Assert.Single((await http.GetFromJsonAsync<PaginaAtividades>(rota + "/atividades"))!.Itens);
            Assert.True(criacao.Legado);
            Assert.Equal("Criacao", criacao.Acao);
            Assert.Equal(CriadoEm, criacao.OcorridoEm);
            Assert.Equal(editor.Id, criacao.AtorId);
            Assert.Null(criacao.NumeroPublicacao);
            Assert.Null(criacao.RevisaoId);
            Assert.Equal(bytes, await http.GetByteArrayAsync(imagem));
            using var rascunhoProibido = await http.GetAsync(imagemDoRascunho);
            Assert.Equal(HttpStatusCode.NotFound, rascunhoProibido.StatusCode);

            var cookieExterno = await Entrar(http, EmailExterno, "User");
            UsarCookie(http, cookieExterno);
            using var publicoExterno = await http.GetAsync($"/app/v1/procedimento/get_procedimento_by_id/{publicado}");
            Assert.Equal(HttpStatusCode.NotFound, publicoExterno.StatusCode);
            using var versaoExterna = await http.GetAsync(rota + "/versoes/1");
            Assert.Equal(HttpStatusCode.NotFound, versaoExterna.StatusCode);
            using var imagemExterna = await http.GetAsync(imagem);
            Assert.Equal(HttpStatusCode.NotFound, imagemExterna.StatusCode);

            var cookieEditor = await Entrar(http, EmailEditor, "Editor");
            UsarCookie(http, cookieEditor);
            Assert.Equal(bytes, await http.GetByteArrayAsync(imagemDoRascunho));
            var criacaoRascunho = Assert.Single((await http.GetFromJsonAsync<PaginaAtividades>(
                $"/app/v1/procedimento/{rascunho}/atividades"))!.Itens);
            Assert.True(criacaoRascunho.Legado);
            Assert.Equal(CriadoEm, criacaoRascunho.OcorridoEm);

            await ValidarGmud(db, http, gmud, admin.Id, editor.Id);
            var edicao = new { id = publicado, titulo = detalhe.Titulo, descricao = detalhe.Descricao,
                departamentosIds = new[] { departamento.Id }, conteudo = "Conteúdo atualizado", status = 1, versao = 0 };
            using var publicacaoEditor = await http.PutAsJsonAsync("/app/v1/procedimento/update_procedimento", edicao);
            Assert.Equal(HttpStatusCode.Forbidden, publicacaoEditor.StatusCode);
            using var salvarRevisao = await http.PutAsJsonAsync("/app/v1/procedimento/update_procedimento", edicao with { status = 0 });
            salvarRevisao.EnsureSuccessStatusCode();
            var aprovacao = rota + "/aprovacao";
            var estado = await http.GetFromJsonAsync<JsonElement>(aprovacao);
            using var envio = await http.PostAsJsonAsync(aprovacao + "/enviar",
                new { versao = estado.GetProperty("versao").GetInt64(), encaminhamento = "Aprovacao" });
            envio.EnsureSuccessStatusCode();
            estado = await envio.Content.ReadFromJsonAsync<JsonElement>();
            UsarCookie(http, await Entrar(http, EmailAdmin, "Admin"));
            using var decisao = await http.PostAsJsonAsync(aprovacao + "/decisao",
                new { versao = estado.GetProperty("versao").GetInt64(), aprovar = true });
            decisao.EnsureSuccessStatusCode();
            estado = await decisao.Content.ReadFromJsonAsync<JsonElement>();
            using var publicacaoAdmin = await http.PostAsJsonAsync(aprovacao + "/publicar",
                new { versao = estado.GetProperty("versao").GetInt64() });
            publicacaoAdmin.EnsureSuccessStatusCode();

            UsarCookie(http, cookieLeitor);
            var versoes = (await http.GetFromJsonAsync<ResumoVersao[]>(rota + "/versoes"))!;
            Assert.Equal(new long[] { 2, 1 }, versoes.Select(v => v.Numero));
            Assert.False(versoes[0].Legado);
            Assert.Equal(admin.Id, versoes[0].PublicadorId);
            Assert.Equal(versao, versoes[1]);
            Assert.Equal(bytes, await http.GetByteArrayAsync(imagem)); // Agora a imagem existe apenas na V1.
            var atividades = (await http.GetFromJsonAsync<PaginaAtividades>(rota + "/atividades"))!.Itens;
            Assert.Equal(criacao, atividades.Last());
            UsarCookie(http, cookieExterno);
            using var imagemHistoricaExterna = await http.GetAsync(imagem);
            Assert.Equal(HttpStatusCode.NotFound, imagemHistoricaExterna.StatusCode);
        }
        finally
        {
            pasta.Delete(recursive: true);
        }
    }

    [MySqlGmudFact]
    public async Task CompletaBancoMistoSemDuplicarOuAlterarHistoricoValido()
    {
        await using var db = _mysql.AbrirContexto();
        var departamento = new Departamento("Departamento do ensaio misto");
        var contas = await AdicionarContas(db, departamento, new Departamento("Outro departamento"));
        await db.SaveChangesAsync();

        var autor = contas[EmailEditor].Id;
        var moderno = Guid.NewGuid();
        var legado = Guid.NewGuid();
        var snapshot = Guid.NewGuid();
        var publicadoEm = CriadoEm.AddDays(5);
        await InserirProcedimento(db, legado, autor, departamento.Id, 1, "Conteúdo legado");
        await db.GetService<IMigrator>().MigrateAsync(DevAnterior);
        await InserirProcedimentoModerno();
        var repo = new ProcedimentoAprovacaoRepository(db);
        var gestor = Assert.Single(await repo.GestoresAsync([departamento.Id], default));
        var submissao = new ProcedimentoAprovacao(moderno, 1, autor, publicadoEm);
        submissao.Aprovar([departamento.Id], gestor.UsuarioId, gestor.RoleId, gestor.Selo, false, publicadoEm);
        repo.Adicionar(submissao);
        await db.SaveChangesAsync();

        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        var versoes = await db.Set<VersaoPublicada>().AsNoTracking().ToListAsync();
        var existente = Assert.Single(versoes, v => v.ProcedimentoId == moderno);
        Assert.Equal(snapshot, existente.Id);
        Assert.Equal(publicadoEm, existente.PublicadoEm);
        Assert.Equal(autor, existente.PublicadorId);
        Assert.Null(existente.CapturadoEm);
        Assert.Equal("Conteúdo moderno", existente.Conteudo);
        var capturada = Assert.Single(versoes, v => v.ProcedimentoId == legado);
        Assert.NotNull(capturada.CapturadoEm);
        Assert.Null(capturada.PublicadoEm);
        Assert.Equal("Conteúdo legado", capturada.Conteudo);
        Assert.All(await db.Procedimentos.AsNoTracking().ToListAsync(), p => Assert.Equal(1, p.NumeroPublicacao));
        var atividades = await db.Set<AtividadeConteudo>().AsNoTracking().ToListAsync();
        Assert.False(Assert.Single(atividades, a => a.ProcedimentoId == moderno).Legado);
        Assert.True(Assert.Single(atividades, a => a.ProcedimentoId == legado).Legado);
        db.ChangeTracker.Clear();
        var decisao = Assert.Single((await repo.ObterAsync(moderno, 1, default))!.Aprovacoes);
        Assert.Equal(Assert.Single(submissao.Aprovacoes).Id, decisao.Id);
        Assert.Equal(Assert.Single(await repo.GestoresAsync([departamento.Id], default)).Selo, decisao.Selo);

        async Task InserirProcedimentoModerno()
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Procedimentos (Id, Titulo, Descricao, Conteudo, AutorId, CriadoEm, AtualizadoEm,
                    Status, Versao, NivelAutor, NivelMinimo, NivelRestricao, NumeroPublicacao)
                VALUES ({moderno}, 'Moderno', '', 'Conteúdo moderno', {autor}, {publicadoEm}, {publicadoEm}, 1, 1, 1, 0, 0, 1);
                INSERT INTO ProcedimentoDepartamentos (ProcedimentosId, DepartamentosId) VALUES ({moderno}, {departamento.Id});
                INSERT INTO VersoesPublicadas (Id, ProcedimentoId, Numero, Titulo, Descricao, Conteudo,
                    AutorId, PublicadorId, PublicadoEm, NivelMinimo, NivelRestricao, NomeAutor, NomePublicador)
                VALUES ({snapshot}, {moderno}, 1, 'Moderno', '', 'Conteúdo moderno',
                    {autor}, {autor}, {publicadoEm}, 0, 0, 'Editor', 'Editor');
                INSERT INTO VersoesPublicadasDepartamentos (VersaoId, DepartamentoId, Nome)
                VALUES ({snapshot}, {departamento.Id}, {departamento.Nome});
                INSERT INTO AtividadesConteudo (ProcedimentoId, AutorId, NivelAutor, NivelMinimo, Versao,
                    AtorId, Ator, OcorridoEm, Acao, ExigeEdicao)
                VALUES ({moderno}, {autor}, 1, 0, 1, {autor}, 'Editor', {publicadoEm}, 'Criacao', false);
                """);
        }
    }

    private static async Task<Dictionary<string, IdentityUser<Guid>>> AdicionarContas(RapidWikiDbContext db,
        Departamento departamento, Departamento outroDepartamento)
    {
        var roles = new[] { "Admin", "Editor", "User" }.ToDictionary(nome => nome,
            nome => new IdentityRole<Guid>(nome) { Id = Guid.NewGuid(), NormalizedName = nome.ToUpperInvariant() });
        db.Roles.AddRange(roles.Values);
        foreach (var depto in new[] { departamento, outroDepartamento })
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Departamentos (Id, Nome) VALUES ({depto.Id}, {depto.Nome})");
        var contas = new Dictionary<string, IdentityUser<Guid>>();
        foreach (var (email, role) in new[] { (EmailAdmin, "Admin"), (EmailEditor, "Editor"), (EmailLeitor, "User"), (EmailExterno, "User") })
        {
            var conta = new IdentityUser<Guid>(email)
            {
                Id = Guid.NewGuid(), Email = email, NormalizedEmail = email.ToUpperInvariant(),
                NormalizedUserName = email.ToUpperInvariant(), EmailConfirmed = true, SecurityStamp = Guid.NewGuid().ToString("N")
            };
            conta.PasswordHash = new PasswordHasher<IdentityUser<Guid>>().HashPassword(conta, Senha);
            db.Users.Add(conta);
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = conta.Id, RoleId = roles[role].Id });
            var usuario = new Usuario(conta.Id, role);
            db.Usuarios.Add(usuario);
            contas.Add(email, conta);
        }
        await db.SaveChangesAsync();
        foreach (var (email, conta) in contas)
        {
            var depto = email == EmailExterno ? outroDepartamento : departamento;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO UsuarioDepartamentos (UsuariosId, DepartamentosId) VALUES ({conta.Id}, {depto.Id})
                """);
        }
        return contas;
    }

    private static async Task InserirProcedimento(RapidWikiDbContext db, Guid id, Guid autor, Guid departamento,
        int status, string conteudo)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Procedimentos (Id, Titulo, Descricao, Conteudo, AutorId, CriadoEm, AtualizadoEm, Status)
            VALUES ({id}, 'Procedimento do ensaio', 'Descrição preservada', {conteudo}, {autor}, {CriadoEm}, {CriadoEm}, {status})
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ProcedimentoDepartamentos (ProcedimentosId, DepartamentosId) VALUES ({id}, {departamento})
            """);
    }

    private static async Task<string> Entrar(HttpClient http, string email, string role)
    {
        http.DefaultRequestHeaders.Remove("Cookie");
        using var resposta = await http.PostAsJsonAsync("/app/v1/auth/sign_in", new { email, password = Senha });
        resposta.EnsureSuccessStatusCode();
        var login = (await resposta.Content.ReadFromJsonAsync<RapidWiki.Application.SignIn.SignInResult>())!;
        Assert.Equal(role, login.Role);
        return string.Join("; ", resposta.Headers.GetValues("Set-Cookie")
            .Where(c => c.StartsWith("RapidWiki.Auth", StringComparison.Ordinal)).Select(c => c.Split(';')[0]));
    }

    private static void UsarCookie(HttpClient http, string cookie)
    {
        http.DefaultRequestHeaders.Remove("Cookie");
        http.DefaultRequestHeaders.Add("Cookie", cookie);
    }

    private static async Task<Guid> InserirGmud(RapidWikiDbContext db, Guid admin, Guid editor)
    {
        var id = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Gmuds (Id, Codigo, Titulo, Tipo, Prioridade, Status, SolicitanteId, OQueSeraFeito,
                Justificativa, ProtocolosIxc, Documentacoes, AmbientesAfetados, HaveraIndisponibilidade,
                ImpactaClientes, ObservacaoClientes, Risco, RiscoExecucao, RiscoNaoImplementacao, PrecisaBackup,
                BackupResponsavel, RecursosNecessarios, InicioReal, FimReal, Resultado, ObservacoesEncerramento,
                CriadoEm, AtualizadoEm)
            VALUES ({id}, 'GMUD-2026-0001', 'GMUD legada', 0, 1, 4, {admin}, 'Ajuste', 'Motivo', '[]', '[]',
                '["INFRAESTRUTURA - POP","Ambiente legado"]', 0, 0, '', 0, '', '', 0, '', '',
                {CriadoEm}, {CriadoEm.AddHours(1)}, 0, 'Executada', {CriadoEm}, {CriadoEm})
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO GmudExecutores (Id, GmudId, UsuarioId) VALUES (UUID(), {id}, {admin});
            INSERT INTO GmudValidadores (Id, GmudId, UsuarioId, StatusValidacao, StatusAvaliacao, ValidadoEm)
                VALUES (UUID(), {id}, {editor}, 1, 0, {CriadoEm});
            INSERT INTO GmudPassos (Id, GmudId, Ordem, Descricao, Responsavel, Status, ExecutadoEm, ExecutadoPorId)
                VALUES (UUID(), {id}, 1, 'Passo executado', 'Equipe legada', 1, {CriadoEm}, {admin});
            INSERT INTO GmudComunicacoes (Id, GmudId, Ordem, Parte, Contato, Canal, Momento, Enviada, UsuarioId,
                EnviadaEm, EnviadaPorId)
                VALUES (UUID(), {id}, 1, 'Equipe', '', 0, 0, 1, {editor}, {CriadoEm}, {admin});
            INSERT INTO GmudHistorico (Id, GmudId, UsuarioId, Papel, Acao, StatusAnterior, StatusNovo, Data)
                VALUES (UUID(), {id}, {admin}, 3, 9, 3, 4, {CriadoEm});
            """);
        return id;
    }

    private static async Task ValidarGmud(RapidWikiDbContext db, HttpClient http, Guid id, Guid admin, Guid editor)
    {
        var repository = new GmudRepository(db);
        var gmud = (await repository.GetCompletaAsync(id))!;
        Assert.Equal(StatusGmud.ValidacaoExecucao, gmud.Status);
        Assert.Equal(TipoGmud.Normal, gmud.Tipo);
        Assert.Equal(new[] { "Ambiente legado", "INFRAESTRUTURA - POP" }, gmud.AmbientesSelecionados.Select(a => a.Nome).Order());
        Assert.Equal("Sem impacto", gmud.ImpactoOpcaoNome);
        Assert.Null(gmud.ResponsavelTecnicoId);
        Assert.Null(Assert.Single(gmud.Passos).ResponsavelUsuarioId);
        Assert.Equal(admin, Assert.Single(gmud.Passos).ExecutadoPorId);
        Assert.Equal(admin, Assert.Single(gmud.Executores).UsuarioId);
        Assert.Equal(editor, Assert.Single(gmud.Validadores).UsuarioId);
        Assert.Equal(editor, Assert.Single(gmud.Comunicacoes).UsuarioId);
        Assert.Equal(admin, Assert.Single(gmud.Historico).UsuarioId);
        Assert.Empty(gmud.GestoresEnvolvidos);
        Assert.Empty(gmud.DepartamentosImpactados);

        using var resposta = await http.PutAsJsonAsync($"/app/v1/gmud/{id}/avaliacao",
            new { status = "SemRessalvas", comentario = "Execução confirmada no ensaio." });
        resposta.EnsureSuccessStatusCode();
        db.ChangeTracker.Clear();
        var concluida = (await repository.GetCompletaAsync(id))!;
        Assert.Equal(StatusGmud.Concluida, concluida.Status);
        Assert.Equal(3, concluida.Historico.Count);
    }
}
