using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Microsoft.Extensions.Logging;
using RapidWiki.Api.Authentication;
using RapidWiki.Api.Controllers;
using RapidWiki.Api.ExceptionHandlers;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.UpdateUsuario;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Gmuds;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;
using RapidWiki.Infrastructure.Services;
using RapidWiki.Infrastructure.Services.GmudPdf;
using static RapidWiki.Tests.Gmuds.GmudFixture;

namespace RapidWiki.Tests.Gmuds;

public sealed class GmudContratoTests(GmudMySqlFixture banco) : IClassFixture<GmudMySqlFixture>
{
    [MySqlGmudFact]
    public async Task RotasGmudRejeitamEnumsDesconhecidos()
    {
        await using var app = await IniciarApiAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var id = Guid.NewGuid();

        var casos = new (HttpMethod Metodo, string Rota, string? Corpo)[]
        {
            (HttpMethod.Get, "get_gmuds?status=999", null),
            (HttpMethod.Get, "get_gmuds?tipo=999", null),
            (HttpMethod.Post, "create_gmud", """{"tipo":999}"""),
            (HttpMethod.Post, "create_gmud", """{"prioridade":999}"""),
            (HttpMethod.Post, "create_gmud", """{"risco":999}"""),
            (HttpMethod.Put, "update_gmud", """{"comunicacoes":[{"canal":999}]}"""),
            (HttpMethod.Put, "update_gmud", """{"comunicacoes":[{"momento":999}]}"""),
            (HttpMethod.Put, $"{id}/passos/{id}", """{"status":999}"""),
            (HttpMethod.Put, $"{id}/validacao", """{"status":999}"""),
            (HttpMethod.Put, $"{id}/avaliacao", """{"status":999}"""),
            (HttpMethod.Post, $"{id}/ocorrencias", """{"tipo":999}"""),
            (HttpMethod.Post, $"{id}/encerrar_execucao", """{"resultado":999}"""),
        };

        foreach (var (metodo, rota, corpo) in casos)
        {
            using var request = new HttpRequestMessage(metodo, $"/app/v1/gmud/{rota}");
            if (corpo is not null)
                request.Content = new StringContent(corpo, Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest,
                $"{metodo} {rota}: esperado 400, recebido {(int)response.StatusCode}.");
        }

        using var validos = await client.GetAsync("/app/v1/gmud/get_gmuds?status=Rascunho&tipo=0");
        Assert.Equal(HttpStatusCode.OK, validos.StatusCode);
    }

    [MySqlGmudFact]
    public async Task AtualizacaoAdministrativaDiferenciaOmissaoAtribuicaoERemocaoDeGerente()
    {
        var departamento = new Departamento("Departamento de teste");
        await using (var db = banco.AbrirContexto())
        {
            db.Departamentos.Add(departamento);
            db.Users.Add(new IdentityUser<Guid>
            {
                Id = Gerente,
                UserName = "gerente@example.test",
                Email = "gerente@example.test",
                NormalizedUserName = "GERENTE@EXAMPLE.TEST",
                NormalizedEmail = "GERENTE@EXAMPLE.TEST",
                SecurityStamp = Guid.NewGuid().ToString(),
            });
            if (!await db.Roles.AnyAsync(item => item.NormalizedName == "USER"))
                db.Roles.Add(new IdentityRole<Guid>(Roles.User) { Id = Guid.NewGuid(), NormalizedName = "USER" });
            await db.SaveChangesAsync();
        }

        await using var app = await IniciarApiAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var dados = new
        {
            Id = Gerente,
            Nome = "Nome atualizado",
            Email = "gerente@example.test",
            Role = Roles.User,
            DepartamentosIds = new[] { departamento.Id },
        };

        using var respostaOmitido = await client.PutAsJsonAsync("/app/v1/auth/update_user", dados);
        Assert.Equal(HttpStatusCode.OK, respostaOmitido.StatusCode);
        Assert.True(await GerenteAtualAsync());

        var alteracao = new UpdateUsuarioRequest(dados.Id, dados.Nome, dados.Email, dados.Role, [departamento.Id]);
        using var respostaRemover = await client.PutAsJsonAsync("/app/v1/auth/update_user", alteracao with { Gerente = false });
        Assert.Equal(HttpStatusCode.OK, respostaRemover.StatusCode);
        Assert.False(await GerenteAtualAsync());

        using var respostaAtribuir = await client.PutAsJsonAsync("/app/v1/auth/update_user", alteracao with { Gerente = true });
        Assert.Equal(HttpStatusCode.OK, respostaAtribuir.StatusCode);
        Assert.True(await GerenteAtualAsync());
    }

    [MySqlGmudFact]
    public async Task Gestor_envolvido_exige_nivel_gestor_e_responsavel_de_passo_preserva_texto_e_conta()
    {
        var gestorId = Guid.NewGuid();
        var gerenteEmergencialId = Guid.NewGuid();
        var inativoId = Guid.NewGuid();
        var roleGestorId = Guid.NewGuid();
        var roleLeitorId = Guid.NewGuid();
        var roleGestor = new IdentityRole<Guid>("Role de nível Gestor")
            { Id = roleGestorId, NormalizedName = "ROLE DE NÍVEL GESTOR" };
        var roleLeitor = new IdentityRole<Guid>("Role de nível Leitor")
            { Id = roleLeitorId, NormalizedName = "ROLE DE NÍVEL LEITOR" };

        await using var db = banco.AbrirContexto();
        db.Roles.AddRange(roleGestor, roleLeitor);
        db.RoleClaims.AddRange(
            new IdentityRoleClaim<Guid> { RoleId = roleGestorId, ClaimType = Permissions.LevelClaim, ClaimValue = "gestor" },
            new IdentityRoleClaim<Guid> { RoleId = roleLeitorId, ClaimType = Permissions.LevelClaim, ClaimValue = "leitor" });
        db.Users.AddRange(
            Conta(gestorId, true),
            Conta(gerenteEmergencialId, true),
            Conta(inativoId, false));
        db.UserRoles.AddRange(
            new IdentityUserRole<Guid> { UserId = gestorId, RoleId = roleGestorId },
            new IdentityUserRole<Guid> { UserId = gerenteEmergencialId, RoleId = roleLeitorId },
            new IdentityUserRole<Guid> { UserId = inativoId, RoleId = roleGestorId });
        var gerenteEmergencial = new Usuario(gerenteEmergencialId, "Gerente emergencial");
        gerenteEmergencial.DefinirGerente(true);
        db.Usuarios.AddRange(
            new Usuario(gestorId, "Gestor envolvido"),
            gerenteEmergencial,
            new Usuario(inativoId, "Gestor inativo"));
        await db.SaveChangesAsync();

        var repository = new UsuarioRepository(db);
        var elegiveis = await repository.GetIdsNivelGestorAtivosAsync([gestorId, gerenteEmergencialId, inativoId]);
        Assert.Equal([gestorId], elegiveis);

        var dados = DadosValidos() with
        {
            GestorIds = [gestorId],
            PassosExecucao = [new DadosPasso("Aplicar a configuração", "Gestor envolvido", gestorId)]
        };
        var gmud = new Gmud(Solicitante, dados);
        await db.Gmuds.AddAsync(gmud);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var carregada = await new GmudRepository(db).GetCompletaAsync(gmud.Id);
        Assert.NotNull(carregada);
        Assert.Equal(gestorId, Assert.Single(carregada.GestoresEnvolvidos).UsuarioId);
        var passo = Assert.Single(carregada.PassosExecucao);
        Assert.Equal("Gestor envolvido", passo.Responsavel);
        Assert.Equal(gestorId, passo.ResponsavelUsuarioId);
        Assert.Equal("Gestor envolvido", passo.ResponsavelUsuario?.Nome);

        static IdentityUser<Guid> Conta(Guid id, bool ativa) => new()
        {
            Id = id,
            UserName = $"{id}@example.test",
            Email = $"{id}@example.test",
            EmailConfirmed = ativa,
            SecurityStamp = Guid.NewGuid().ToString(),
        };
    }

    [MySqlGmudFact]
    public async Task AdminEditaSomenteTiposExistentesELeitorConsultaGmudDeOutroDepartamento()
    {
        const string tipos = "/app/v1/administracao/gmud/tipos";
        const string gmuds = "/app/v1/gmud";
        var redes = new Departamento("Redes de teste");
        var suporte = new Departamento("Suporte de teste");
        await using (var db = banco.AbrirContexto())
        {
            db.Departamentos.AddRange(redes, suporte);
            await db.SaveChangesAsync();
        }
        await using var app = await IniciarApiAsync();
        var url = new Uri(app.Urls.Single());
        using var admin = new HttpClient { BaseAddress = url };
        using var leitor = new HttpClient { BaseAddress = url };
        leitor.DefaultRequestHeaders.Add("X-Teste-Leitor", "1");

        var catalogo = await admin.GetFromJsonAsync<JsonElement>(tipos);
        Assert.Equal(new[] { "Normal", "Emergencial" },
            catalogo.EnumerateArray().Select(item => item.GetProperty("id").GetString()));
        Assert.Equal(HttpStatusCode.Forbidden, (await leitor.GetAsync(tipos)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await leitor.PutAsJsonAsync($"{tipos}/Normal/status", new { ativa = false })).StatusCode);
        Assert.False((await admin.PostAsJsonAsync(tipos, new { nome = "Terceiro" })).IsSuccessStatusCode);
        Assert.False((await admin.DeleteAsync($"{tipos}/Normal")).IsSuccessStatusCode);
        Assert.False((await admin.PutAsJsonAsync($"{tipos}/desconhecido", new { nome = "Terceiro" })).IsSuccessStatusCode);

        var titulo = "GMUD de departamentos";
        var ids = new[] { redes.Id, suporte.Id, redes.Id };
        var criacao = await admin.PostAsJsonAsync($"{gmuds}/create_gmud", new
        {
            titulo, tipo = "Normal", departamentoImpactadoIds = ids
        });
        criacao.EnsureSuccessStatusCode();
        var id = await criacao.Content.ReadFromJsonAsync<Guid>();

        (await admin.PutAsJsonAsync($"{tipos}/Normal", new { nome = "Planejada", descricao = "Validação anterior à janela" }))
            .EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"{tipos}/Normal/status", new { ativa = false })).EnsureSuccessStatusCode();
        try
        {
            var tiposPublicos = (await leitor.GetFromJsonAsync<JsonElement>($"{gmuds}/catalogos")).GetProperty("tipos");
            var normal = tiposPublicos.EnumerateArray().Single(item => item.GetProperty("id").GetString() == "Normal");
            Assert.False(normal.GetProperty("ativa").GetBoolean());
            Assert.Equal("Validação anterior à janela", normal.GetProperty("descricao").GetString());
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{gmuds}/create_gmud",
                new { titulo, tipo = "Normal" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await leitor.PutAsJsonAsync($"{gmuds}/update_gmud",
                new { id, titulo, tipo = "Normal", departamentoImpactadoIds = Array.Empty<Guid>() })).StatusCode);

            var detalhe = await leitor.GetFromJsonAsync<JsonElement>($"{gmuds}/get_gmud_by_id/{id}");
            Assert.Equal("Normal", detalhe.GetProperty("tipo").GetString());
            Assert.Equal("Planejada", detalhe.GetProperty("tipoNome").GetString());
            Assert.Equal(ids.Distinct().Order(), Departamentos(detalhe).Order());
            var lista = await leitor.GetFromJsonAsync<JsonElement>($"{gmuds}/get_gmuds?departamentoImpactadoId={suporte.Id}");
            var filtrada = Assert.Single(lista.GetProperty("items").EnumerateArray());
            Assert.Equal(id, filtrada.GetProperty("id").GetGuid());
            Assert.Equal("Planejada", filtrada.GetProperty("tipoNome").GetString());

            var pdf = await leitor.GetAsync($"{gmuds}/{id}/pdf");
            pdf.EnsureSuccessStatusCode();
            Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
            Assert.StartsWith("%PDF-", Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..5]));

            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{gmuds}/update_gmud",
                new { id, titulo, tipo = "Normal", departamentoImpactadoIds = new[] { Guid.NewGuid() } })).StatusCode);
            (await admin.PutAsJsonAsync($"{gmuds}/update_gmud", new { id, titulo, tipo = "Normal" }))
                .EnsureSuccessStatusCode();
            detalhe = await leitor.GetFromJsonAsync<JsonElement>($"{gmuds}/get_gmud_by_id/{id}");
            Assert.Equal(ids.Distinct().Order(), Departamentos(detalhe).Order());

            (await admin.PutAsJsonAsync($"{gmuds}/update_gmud",
                new { id, titulo, tipo = "Normal", departamentoImpactadoIds = new[] { redes.Id } })).EnsureSuccessStatusCode();
            detalhe = await leitor.GetFromJsonAsync<JsonElement>($"{gmuds}/get_gmud_by_id/{id}");
            Assert.Equal(redes.Id, Assert.Single(Departamentos(detalhe)));
            Assert.Contains(detalhe.GetProperty("historico").EnumerateArray(), item =>
                item.GetProperty("acao").GetString() == "DepartamentosImpactadosAlterados" &&
                item.GetProperty("comentario").GetString() == "Removidos: Suporte de teste");
            lista = await leitor.GetFromJsonAsync<JsonElement>($"{gmuds}/get_gmuds?departamentoImpactadoId={suporte.Id}");
            Assert.Empty(lista.GetProperty("items").EnumerateArray());

            (await admin.PutAsJsonAsync($"{gmuds}/update_gmud",
                new { id, titulo, tipo = "Normal", departamentoImpactadoIds = Array.Empty<Guid>() })).EnsureSuccessStatusCode();
            detalhe = await leitor.GetFromJsonAsync<JsonElement>($"{gmuds}/get_gmud_by_id/{id}");
            Assert.Empty(Departamentos(detalhe));
        }
        finally
        {
            (await admin.PutAsJsonAsync($"{tipos}/Normal/status", new { ativa = true })).EnsureSuccessStatusCode();
            (await admin.PutAsJsonAsync($"{tipos}/Normal", new { nome = "Normal", descricao = "Mudança planejada com validação prévia." }))
                .EnsureSuccessStatusCode();
        }

        static IEnumerable<Guid> Departamentos(JsonElement gmud) =>
            gmud.GetProperty("departamentosImpactados").EnumerateArray().Select(item => item.GetProperty("id").GetGuid());
    }

    private async Task<bool> GerenteAtualAsync()
    {
        await using var db = banco.AbrirContexto();
        return await db.Usuarios.Where(u => u.Id == Gerente).Select(u => u.Gerente).SingleAsync();
    }

    private async Task<WebApplication> IniciarApiAsync()
    {
        const string stamp = "gmud-test-security-stamp";
        await using (var db = banco.AbrirContexto())
        {
            if (!await db.Users.AnyAsync(user => user.Id == Solicitante))
            {
                var admin = new IdentityRole<Guid>(Roles.Admin)
                    { Id = Guid.NewGuid(), NormalizedName = "ADMIN" };
                db.Roles.Add(admin);
                db.Users.Add(new IdentityUser<Guid>
                {
                    Id = Solicitante, EmailConfirmed = true, SecurityStamp = stamp
                });
                db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = Solicitante, RoleId = admin.Id });
                db.RoleClaims.AddRange(Permissions.Padrao("admin").Select(permission =>
                    new IdentityRoleClaim<Guid>
                        { RoleId = admin.Id, ClaimType = Permissions.Claim, ClaimValue = permission }));
                await db.SaveChangesAsync();
            }
            if (!await db.Users.AnyAsync(user => user.Id == UsuarioComum))
            {
                var leitor = await db.Roles.SingleOrDefaultAsync(item => item.NormalizedName == "USER");
                if (leitor is null)
                {
                    leitor = new IdentityRole<Guid>(Roles.User) { Id = Guid.NewGuid(), NormalizedName = "USER" };
                    db.Roles.Add(leitor);
                }
                db.AddRange(new Usuario(UsuarioComum, "Leitor global"), new IdentityUser<Guid>
                {
                    Id = UsuarioComum, EmailConfirmed = true, SecurityStamp = stamp
                }, new IdentityUserRole<Guid> { UserId = UsuarioComum, RoleId = leitor.Id });
                db.RoleClaims.AddRange(Permissions.Padrao("leitor").Select(permission => new IdentityRoleClaim<Guid>
                    { RoleId = leitor.Id, ClaimType = Permissions.Claim, ClaimValue = permission }));
                await db.SaveChangesAsync();
            }
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Host.UseDefaultServiceProvider(options => options.ValidateOnBuild = false);

        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(GmudController).Assembly)
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddPermissionPolicies();
        builder.Services.AddAuthentication("Teste").AddCookie("Teste", options =>
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                return Task.CompletedTask;
            });
        builder.Services.AddExceptionHandler<GmudExceptionHandler>();
        builder.Services.AddProblemDetails();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IGmudPdfService, GmudPdfService>();
        builder.Services.AddScoped<IGmudCatalogRepository, GmudCatalogRepository>();
        builder.Services.AddDbContext<RapidWikiDbContext>(banco.Configurar);
        builder.Services.AddIdentityCore<IdentityUser<Guid>>()
            .AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<RapidWikiDbContext>();
        builder.Services.AddMediatR(options => options.RegisterServicesFromAssemblyContaining<UpdateUsuarioHandler>());
        builder.Services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        builder.Services.AddScoped<IGmudRepository, GmudRepository>();
        builder.Services.AddScoped<IDepartamentoRepository, DepartamentoRepository>();
        builder.Services.AddScoped<IIdentityService, IdentityService>();
        builder.Services.AddScoped<RoleAccess>();
        builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.Use(async (context, next) =>
        {
            var leitor = context.Request.Headers.ContainsKey("X-Teste-Leitor");
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new(ClaimTypes.Role, leitor ? Roles.User : Roles.Admin),
                new(ClaimTypes.NameIdentifier, (leitor ? UsuarioComum : Solicitante).ToString()),
                new("AspNet.Identity.SecurityStamp", stamp)
            ], "Teste"));
            await next(context);
        });
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }
}
