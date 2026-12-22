using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RapidWiki.Api.Authentication;
using RapidWiki.Api.Notifications;
using RapidWiki.Api.Collaboration;
using RapidWiki.Api.Controllers;
using RapidWiki.Api.ExceptionHandlers;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.CreateProcedimento;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.MapasMentais;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
using RapidWiki.Infrastructure;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Authorization;

public sealed class ContentAccessTests(GmudMySqlFixture mysql) : IClassFixture<GmudMySqlFixture>
{
    private const string Stamp = "content-test-stamp";
    private const string MapaJson = """{"schemaVersion":2,"noCentralId":null,"nos":[],"conexoes":[]}""";

    [Theory]
    [InlineData(ContentAccess.Editor, ContentAccess.Editor, true)]
    [InlineData(ContentAccess.Editor, ContentAccess.Gestor, false)]
    [InlineData(ContentAccess.Gestor, ContentAccess.Gestor, true)]
    [InlineData(ContentAccess.Gestor, ContentAccess.Admin, false)]
    [InlineData(ContentAccess.Admin, ContentAccess.Admin, true)]
    public void CargoLimitaNivelDeRestricao(int editor, int novoNivel, bool permitido)
    {
        var acesso = new ContentAccess(Guid.NewGuid(), editor);
        var arquivo = new Arquivo("teste.txt", "txt", 1) { AutorId = acesso.Id, NivelAutor = acesso.Nivel };
        if (permitido)
        {
            acesso.AlterarVisibilidade(arquivo, novoNivel);
            Assert.Equal(novoNivel, arquivo.NivelMinimo);
            Assert.Equal(acesso.Id, arquivo.RestritoPorId);
        }
        else
        {
            Assert.Throws<UnauthorizedAccessException>(() => acesso.AlterarVisibilidade(arquivo, novoNivel));
            Assert.Equal(ContentAccess.Leitor, arquivo.NivelMinimo);
        }
    }

    [Fact]
    public void AutorRebaixadoPreservaEdicaoIndividualSujeitaARestricoesSuperiores()
    {
        var id = Guid.NewGuid();
        var gestor = new ContentAccess(Guid.NewGuid(), ContentAccess.Gestor);
        var autor = new ContentAccess(id, ContentAccess.Editor);
        var arquivo = new Arquivo("teste.txt", "txt", 1) { AutorId = id, NivelAutor = ContentAccess.Gestor };

        Assert.True(autor.PodeEditarConteudo(arquivo));
        Assert.False(new ContentAccess(Guid.NewGuid(), ContentAccess.Editor).PodeEditarConteudo(arquivo));
        gestor.AlterarVisibilidade(arquivo, ContentAccess.Editor);
        Assert.Throws<UnauthorizedAccessException>(() => autor.AlterarVisibilidade(arquivo, ContentAccess.Leitor));
        gestor.AlterarVisibilidade(arquivo, ContentAccess.Gestor);
        Assert.False(autor.PodeEditarConteudo(arquivo));
    }

    [MySqlGmudFact]
    public async Task RotasDeConteudoAplicamEscopoHierarquiaEPermissoes()
    {
        await using var db = mysql.AbrirContexto();
        var departamento = new Departamento("Conteúdo A");
        var outro = new Departamento("Conteúdo B");
        var leitor = AdicionarPerfil(db, "Leitor teste", "leitor", departamento);
        var editor = AdicionarPerfil(db, "Editor teste", "editor", departamento);
        var gestor = AdicionarPerfil(db, "Gestor teste", "gestor", departamento);
        var admin = AdicionarPerfil(db, "Admin", "admin");
        var externo = AdicionarPerfil(db, "Editor externo", "editor");
        var semBaixar = AdicionarPerfil(db, "Editor sem baixar", "editor", departamento, Permissions.Arquivos.Baixar);
        var procedimento = new Procedimento("Restrito 49", editor.Id, editor, StatusProcedimento.Publicado, "Descrição",
            [departamento, outro], "") { NivelAutor = ContentAccess.Editor };
        var revisao = new ProcedimentoRascunho(procedimento, "Revisão 49", "", "", [departamento, outro], gestor.Id);
        var mapa = new MapaMental(gestor.Id, "Mapa 49", "", MapaJson, [departamento, outro], DateTime.UtcNow)
        {
            NivelAutor = ContentAccess.Gestor
        };
        mapa.Publicar(DateTime.UtcNow);
        mapa.IniciarRevisao(gestor.Id, DateTime.UtcNow);
        var arquivo = new Arquivo("restrito49.txt", "txt", 3) { AutorId = editor.Id, NivelAutor = ContentAccess.Editor };
        arquivo.Departamentos.Add(departamento);

        var autorRestricao = new ContentAccess(gestor.Id, ContentAccess.Gestor);
        autorRestricao.AlterarVisibilidade(procedimento, ContentAccess.Editor);
        autorRestricao.AlterarVisibilidade(mapa, ContentAccess.Editor);
        autorRestricao.AlterarVisibilidade(arquivo, ContentAccess.Editor);

        db.AddRange(procedimento, revisao, mapa, arquivo);
        await db.SaveChangesAsync();

        var pasta = Directory.CreateTempSubdirectory("rapidwiki-content-test-");
        try
        {
            await using var app = await IniciarApiAsync(db.Database.GetConnectionString()!, pasta.FullName);
            using var scope = app.Services.CreateScope();
            await using var bytes = new MemoryStream(Encoding.UTF8.GetBytes("abc"));
            await scope.ServiceProvider.GetRequiredService<IArquivoStorageService>().SaveAsync(arquivo.Id, arquivo.Nome, bytes);

            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            var publicado = $"/app/v1/procedimento/get_procedimento_by_id/{procedimento.Id}";
            var edicao = $"/app/v1/procedimento/get_procedimento_for_edit/{procedimento.Id}";
            var download = $"/app/v1/arquivo/download_arquivo/{arquivo.Id}";
            var mapaUrl = $"/app/v1/mapamental/{mapa.Id}";
            var visibilidade = $"/app/v1/conteudo/procedimentos/{procedimento.Id}/visibilidade";

            await Verificar(HttpStatusCode.Unauthorized, publicado);
            Identificar(leitor);
            await Verificar(HttpStatusCode.NotFound, publicado);
            await Verificar(HttpStatusCode.NotFound, download);
            await Verificar(HttpStatusCode.NotFound, mapaUrl + "/svg");
            await Verificar(HttpStatusCode.NotFound, $"/app/v1/procedimento/{procedimento.Id}/pdf");
            Assert.DoesNotContain("Restrito 49", await client.GetStringAsync("/app/v1/procedimento/get_procedimentos?search=Restrito"));
            Assert.DoesNotContain("restrito49.txt", await client.GetStringAsync("/app/v1/arquivo/get_arquivos?search=restrito"));
            Identificar(semBaixar);
            await Verificar(HttpStatusCode.Forbidden, download);
            Identificar(externo);
            await Verificar(HttpStatusCode.NotFound, edicao);

            Identificar(editor);
            await Verificar(HttpStatusCode.OK, publicado);
            await Verificar(HttpStatusCode.OK, edicao);
            await Verificar(HttpStatusCode.OK, mapaUrl);
            await Verificar(HttpStatusCode.NotFound, mapaUrl + "/edicao");
            Assert.Equal("abc", await client.GetStringAsync(download));
            Assert.Contains("Revisão 49", System.Text.RegularExpressions.Regex.Unescape(
                await client.GetStringAsync("/app/v1/procedimento/get_rascunhos")));
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(visibilidade, new { nivelMinimo = 0 })).StatusCode);

            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(visibilidade, new { })).StatusCode);
            var novo = new
            {
                titulo = "Criação restrita", descricao = "Teste", departamentosIds = new[] { departamento.Id },
                conteudo = "Conteúdo", status = 0, nivelMinimo = ContentAccess.Editor
            };
            using var criacao = await client.PostAsJsonAsync("/app/v1/procedimento/create_procedimento", novo);
            Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
            var criadoId = await criacao.Content.ReadFromJsonAsync<Guid>();
            Identificar(admin);
            using var publicou = await client.PostAsJsonAsync($"/app/v1/procedimento/{criadoId}/aprovacao/publicar", new { versao = 0 });
            Assert.Equal(HttpStatusCode.NoContent, publicou.StatusCode);
            Identificar(leitor);
            await Verificar(HttpStatusCode.NotFound, $"/app/v1/procedimento/get_procedimento_by_id/{criadoId}");
            Identificar(editor);

            using var form = new MultipartFormDataContent();
            using var imagem = new ByteArrayContent([137, 80, 78, 71]);
            imagem.Headers.ContentType = new("image/png");
            form.Add(imagem, "file", "imagem.png");
            using var upload = await client.PostAsync("/app/v1/arquivo/upload_image", form);
            Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
            var url = (await upload.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["url"];
            await Verificar(HttpStatusCode.OK, url);
            Identificar(leitor);
            await Verificar(HttpStatusCode.NotFound, url);
            Identificar(editor);
            var alteracao = new
            {
                id = procedimento.Id, titulo = procedimento.Titulo, descricao = procedimento.Descricao,
                departamentosIds = new[] { departamento.Id, outro.Id }, versao = procedimento.Versao, status = 0, conteudo = $"![Imagem]({url})"
            };
            using var foraDoEscopo = await client.PutAsJsonAsync("/app/v1/procedimento/update_procedimento",
                alteracao with { departamentosIds = [departamento.Id] });
            Assert.Equal(HttpStatusCode.Forbidden, foraDoEscopo.StatusCode);
            using var update = await client.PutAsJsonAsync("/app/v1/procedimento/update_procedimento", alteracao);
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
            Identificar(leitor);
            await Verificar(HttpStatusCode.NotFound, url);
            Identificar(admin);
            await Verificar(HttpStatusCode.OK, url);
            await Verificar(HttpStatusCode.OK, edicao);

            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var revisaoId = mapa.Rascunho!.Id;
            Assert.Equal(revisaoId, (await sender.Send(new ConsultarSessaoColaborativa(gestor.Id, mapa.Id, revisaoId))).RevisaoId);
            await Assert.ThrowsAsync<MapaMentalException>(() => sender.Send(new ConsultarSessaoColaborativa(editor.Id, mapa.Id, revisaoId)));
            var visibilidadeMapa = $"/app/v1/conteudo/mapas-mentais/{mapa.Id}/visibilidade";
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(visibilidadeMapa, new { nivelMinimo = ContentAccess.Admin })).StatusCode);
            await Assert.ThrowsAsync<MapaMentalException>(() => sender.Send(new ConsultarSessaoColaborativa(gestor.Id, mapa.Id, revisaoId)));

            var papelLeitor = await db.UserRoles.SingleAsync(v => v.UserId == leitor.Id);
            db.UserRoles.Remove(await db.UserRoles.SingleAsync(v => v.UserId == editor.Id));
            await db.SaveChangesAsync();
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = editor.Id, RoleId = papelLeitor.RoleId });
            await db.SaveChangesAsync();

            Identificar(editor);
            await Verificar(HttpStatusCode.OK, $"/app/v1/procedimento/get_procedimento_by_id/{criadoId}");
            await Verificar(HttpStatusCode.Forbidden, $"/app/v1/procedimento/get_procedimento_for_edit/{criadoId}");
            await Verificar(HttpStatusCode.NotFound, publicado);
            Identificar(leitor);
            await Verificar(HttpStatusCode.NotFound, $"/app/v1/procedimento/get_procedimento_by_id/{criadoId}");

            void Identificar(Usuario perfil)
            {
                client.DefaultRequestHeaders.Remove("X-Test-User");
                client.DefaultRequestHeaders.Add("X-Test-User", perfil.Id.ToString());
            }

            async Task Verificar(HttpStatusCode esperado, string url)
            {
                using var response = await client.GetAsync(url);
                Assert.Equal(esperado, response.StatusCode);
            }
        }
        finally
        {
            pasta.Delete(recursive: true);
        }
    }

    internal static Usuario AdicionarPerfil(RapidWikiDbContext db, string nome, string nivel, Departamento? departamento = null,
        string? retirar = null)
    {
        var id = Guid.NewGuid();
        var perfil = new Usuario(id, nome);
        if (departamento is not null) perfil.Departamentos.Add(departamento);
        var role = new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = nome, NormalizedName = nome.ToUpperInvariant() };
        var conta = new IdentityUser<Guid> { Id = id, UserName = nome, EmailConfirmed = true, SecurityStamp = Stamp };
        db.AddRange(perfil, role, conta, new IdentityUserRole<Guid> { RoleId = role.Id, UserId = id });
        db.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = role.Id, ClaimType = Permissions.LevelClaim, ClaimValue = nivel });
        foreach (var permissao in Permissions.Padrao(nivel).Where(p => p != retirar))
            db.RoleClaims.Add(new IdentityRoleClaim<Guid> { RoleId = role.Id, ClaimType = Permissions.Claim, ClaimValue = permissao });
        return perfil;
    }

    internal static async Task<WebApplication> IniciarApiAsync(string conexao, string pasta,
        string? emailAdmin = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = conexao,
            ["Storage:ImagesPath"] = Path.Combine(pasta, "images"),
            ["Storage:FilesPath"] = Path.Combine(pasta, "files"),
            ["Seed:AdminName"] = "Admin de teste",
            ["Seed:AdminEmail"] = emailAdmin,
        });
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.RemoveAll<IHostedService>();
        if (emailAdmin is null)
        {
            builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = "ContentTests";
                options.DefaultChallengeScheme = "ContentTests";
                options.DefaultForbidScheme = "ContentTests";
            }).AddScheme<AuthenticationSchemeOptions, TestAuthentication>("ContentTests", null);
        }
        else
        {
            NotificationSession.Register(builder.Services);
        }
        builder.Services.AddPermissionPolicies();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddAutoMapper(_ => { }, typeof(CreateProcedimentoHandler).Assembly);
        builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(CreateProcedimentoHandler).Assembly));
        builder.Services.AddSingleton<MindMapRooms>();
        builder.Services.AddSignalR();
        builder.Services.AddControllers().AddApplicationPart(typeof(ProcedimentoController).Assembly)
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<UnauthorizedAccessExceptionHandler>();
        builder.Services.AddExceptionHandler<ConflictExceptionHandler>();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private sealed class TestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Guid.TryParse(Request.Headers["X-Test-User"], out var id))
                return AuthenticateResult.NoResult();

            var db = Request.HttpContext.RequestServices.GetRequiredService<RapidWikiDbContext>();
            var role = await (from vinculo in db.UserRoles join papel in db.Roles on vinculo.RoleId equals papel.Id
                              where vinculo.UserId == id select papel).SingleAsync();
            var claims = (await db.RoleClaims.Where(c => c.RoleId == role.Id).ToArrayAsync())
                .Select(c => new Claim(c.ClaimType!, c.ClaimValue!)).ToList();
            claims.Add(new Claim(ClaimTypes.NameIdentifier, id.ToString()));
            claims.Add(new Claim(ClaimTypes.Role, role.Name!));
            claims.Add(new Claim("AspNet.Identity.SecurityStamp", Stamp));
            return AuthenticateResult.Success(new AuthenticationTicket(
                new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
        }
    }
}
