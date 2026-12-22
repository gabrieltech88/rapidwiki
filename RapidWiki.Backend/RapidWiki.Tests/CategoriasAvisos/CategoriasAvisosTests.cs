using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RapidWiki.Api.Authentication;
using RapidWiki.Api.Controllers;
using RapidWiki.Api.ExceptionHandlers;
using RapidWiki.Application.CategoriasAvisos;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;
using RapidWiki.Infrastructure.Services;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.CategoriasAvisos;

public sealed class CategoriasAvisosTests(GmudMySqlFixture banco) : IClassFixture<GmudMySqlFixture>
{
    private const string Rota = "/app/v1/administracao/categorias-avisos";
    private const string Stamp = "categorias-teste";
    private const string Permissao = Permissions.Administracao.GerenciarCategoriasAvisos;

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NomeEmBrancoNaoPodeSerSalvo(string nome)
    {
        Assert.Throws<ArgumentException>(() => new CategoriaAviso(nome));
        var categoria = new CategoriaAviso("Original");
        Assert.Throws<ArgumentException>(() => categoria.Renomear(nome));
        Assert.Equal("Original", categoria.Nome);
    }

    [MySqlGmudFact]
    public async Task AdminEfetivoGerenciaCategoriasESeedPreservaAlteracoes()
    {
        var usuarios = await PrepararMigracaoEUsuariosAsync();
        await using var app = await IniciarApiAsync();
        using var admin = await ClienteAsync(app, usuarios.Admin);
        using var anonimo = await ClienteAsync(app);
        using var gestor = await ClienteAsync(app, usuarios.GestorPersonalizado);
        using var leitor = await ClienteAsync(app, usuarios.Leitor);
        using var contaInativa = await ClienteAsync(app, usuarios.AdminInativo);
        using var stampAntigo = await ClienteAsync(app, usuarios.Admin, Stamp);

        var iniciais = (await admin.GetFromJsonAsync<CategoriaAvisoDto[]>(Rota))!;
        Assert.Equal(new[] { "Comunicado geral", "Documentação", "Manutenção" },
            iniciais.Select(categoria => categoria.Nome));
        Assert.All(iniciais, categoria => Assert.True(categoria.Ativa));

        var idInicial = iniciais[0].Id;
        await AssertAcessoNegadoAsync(anonimo, idInicial, HttpStatusCode.Unauthorized);
        foreach (var cliente in new[] { gestor, leitor, contaInativa, stampAntigo })
            await AssertAcessoNegadoAsync(cliente, idInicial, HttpStatusCode.Forbidden);
        Assert.Equal(iniciais, await admin.GetFromJsonAsync<CategoriaAvisoDto[]>(Rota));

        using var criar = await admin.PostAsJsonAsync(Rota, new { nome = "  Treinamento  " });
        Assert.Equal(HttpStatusCode.Created, criar.StatusCode);
        var criada = (await criar.Content.ReadFromJsonAsync<CategoriaAvisoDto>())!;
        Assert.Equal("Treinamento", criada.Nome);
        Assert.True(criada.Ativa);
        Assert.Equal(criada, await admin.GetFromJsonAsync<CategoriaAvisoDto>(criar.Headers.Location));

        await AssertStatusAsync(HttpStatusCode.BadRequest, admin.PostAsJsonAsync(Rota, new { nome = "   " }));
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            admin.PostAsJsonAsync(Rota, new { nome = new string('x', CategoriaAviso.TamanhoMaximoNome + 1) }));
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            admin.PutAsJsonAsync($"{Rota}/{idInicial}", new { nome = " " }));
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            admin.PutAsJsonAsync($"{Rota}/{idInicial}/status", new { }));
        await AssertStatusAsync(HttpStatusCode.Conflict,
            admin.PostAsJsonAsync(Rota, new { nome = " DOCUMENTACAO " }));
        await AssertStatusAsync(HttpStatusCode.Conflict,
            admin.PutAsJsonAsync($"{Rota}/{idInicial}", new { nome = "documentação" }));

        var inativa = await AtualizarAsync(admin, $"{Rota}/{idInicial}/status", new { ativa = false });
        Assert.False(inativa.Ativa);
        var renomeada = await AtualizarAsync(admin, $"{Rota}/{idInicial}", new { nome = "Informes" });
        Assert.Equal(new CategoriaAvisoDto(idInicial, "Informes", false), renomeada);
        var reativada = await AtualizarAsync(admin, $"{Rota}/{idInicial}/status", new { ativa = true });
        Assert.Equal(renomeada with { Ativa = true }, reativada);
        await AtualizarAsync(admin, $"{Rota}/{idInicial}/status", new { ativa = false });

        await AssertExclusaoReferenciadaAsync(admin, idInicial);

        var idExcluida = iniciais[2].Id;
        await AssertStatusAsync(HttpStatusCode.NoContent, admin.DeleteAsync($"{Rota}/{idExcluida}"));
        await AssertStatusAsync(HttpStatusCode.NotFound, admin.GetAsync($"{Rota}/{idExcluida}"));
        await AssertStatusAsync(HttpStatusCode.NotFound, admin.DeleteAsync($"{Rota}/{idExcluida}"));
        await AssertStatusAsync(HttpStatusCode.NotFound,
            admin.PutAsJsonAsync($"{Rota}/{idExcluida}", new { nome = "Inexistente" }));
        await AssertStatusAsync(HttpStatusCode.NotFound,
            admin.PutAsJsonAsync($"{Rota}/{idExcluida}/status", new { ativa = true }));

        await using (var db = banco.AbrirContexto())
        {
            Assert.False(db.Database.HasPendingModelChanges());
            await db.Database.MigrateAsync();
            var persistidas = await db.CategoriasAvisos.OrderBy(categoria => categoria.Nome).ToListAsync();
            Assert.Equal(new[] { "Documentação", "Informes", "Publicações automáticas", "Treinamento" }, persistidas.Select(c => c.Nome));
            Assert.False(persistidas.Single(categoria => categoria.Id == idInicial).Ativa);
            Assert.DoesNotContain(persistidas, categoria => categoria.Id == idExcluida);
        }
    }

    private async Task AssertExclusaoReferenciadaAsync(HttpClient admin, Guid categoriaId)
    {
        await using var db = banco.AbrirContexto();
        // A #55 criará a FK definitiva. Uma tabela de teste verifica o contrato de exclusão.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE AvisosReferenciaTeste (
                Id INT PRIMARY KEY,
                CategoriaId CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
                FOREIGN KEY (CategoriaId) REFERENCES CategoriasAvisos(Id) ON DELETE RESTRICT
            )
            """);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO AvisosReferenciaTeste VALUES (1, {categoriaId})");
            await AssertStatusAsync(HttpStatusCode.Conflict, admin.DeleteAsync($"{Rota}/{categoriaId}"));
            var categoria = await admin.GetFromJsonAsync<CategoriaAvisoDto>($"{Rota}/{categoriaId}");
            Assert.NotNull(categoria);
            Assert.False(categoria.Ativa);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TABLE AvisosReferenciaTeste");
        }
    }

    private async Task<(Guid Admin, Guid GestorPersonalizado, Guid Leitor, Guid AdminInativo)> PrepararMigracaoEUsuariosAsync()
    {
        // Simula uma instalação atualizada a partir da versão que ainda reservava a permissão.
        await using var db = banco.AbrirContexto();
        await db.GetService<IMigrator>().MigrateAsync("20261216191040_AddCommunicationOutbox");

        var adminRole = new IdentityRole<Guid>(Roles.Admin) { Id = Guid.NewGuid(), NormalizedName = "ADMIN" };
        var gestorRole = new IdentityRole<Guid>("Gestão de teste")
            { Id = Guid.NewGuid(), NormalizedName = "GESTÃO DE TESTE" };
        var leitorRole = new IdentityRole<Guid>("User") { Id = Guid.NewGuid(), NormalizedName = "USER" };
        db.Roles.AddRange(adminRole, gestorRole, leitorRole);

        var admin = CriarUsuario(adminRole);
        var gestor = CriarUsuario(gestorRole);
        var leitor = CriarUsuario(leitorRole);
        var inativo = CriarUsuario(adminRole, ativo: false);
        // Mesmo com uma claim administrativa gravada na role personalizada, RoleAccess deve negar.
        db.RoleClaims.AddRange(
            new IdentityRoleClaim<Guid>
                { RoleId = gestorRole.Id, ClaimType = Permissions.LevelClaim, ClaimValue = "gestor" },
            new IdentityRoleClaim<Guid>
                { RoleId = gestorRole.Id, ClaimType = Permissions.Claim, ClaimValue = Permissao });

        await db.SaveChangesAsync();
        await db.Database.MigrateAsync();
        Assert.Single(await db.RoleClaims.Where(claim => claim.RoleId == adminRole.Id && claim.ClaimValue == Permissao)
            .ToListAsync());

        return (admin, gestor, leitor, inativo);

        Guid CriarUsuario(IdentityRole<Guid> role, bool ativo = true)
        {
            var id = Guid.NewGuid();
            db.Users.Add(new IdentityUser<Guid> { Id = id, EmailConfirmed = ativo, SecurityStamp = Stamp });
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = id, RoleId = role.Id });
            return id;
        }
    }

    private async Task<WebApplication> IniciarApiAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme, options => options.Cookie.Name = "Categorias.Teste");
        builder.Services.AddControllers().AddApplicationPart(typeof(CategoriasAvisosController).Assembly);
        builder.Services.AddPermissionPolicies();
        builder.Services.AddDbContext<RapidWikiDbContext>(banco.Configurar);
        builder.Services.AddMediatR(options => options.RegisterServicesFromAssemblyContaining<CriarCategoriaAvisoHandler>());
        builder.Services.AddScoped<RoleAccess>();
        builder.Services.AddScoped<ICategoriaAvisoRepository, CategoriaAvisoRepository>();
        builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
        builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
        builder.Services.AddProblemDetails();

        var app = builder.Build();
        app.UseExceptionHandler(_ => { });
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private async Task<HttpClient> ClienteAsync(WebApplication app, Guid? usuario = null, string? stamp = null)
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { BaseAddress = new Uri(app.Urls.Single()) };
        if (usuario is null)
            return client;

        if (stamp is null)
        {
            await using var db = banco.AbrirContexto();
            stamp = await db.Users.Where(u => u.Id == usuario).Select(u => u.SecurityStamp!).SingleAsync();
        }

        var scheme = IdentityConstants.ApplicationScheme;
        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, usuario.ToString()!),
            new(ClaimTypes.Role, Roles.Admin),
            new(Permissions.Claim, Permissao),
            new(new ClaimsIdentityOptions().SecurityStampClaimType, stamp),
        ], scheme));
        var ticket = new AuthenticationTicket(principal, new AuthenticationProperties
            { ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(10) }, scheme);
        client.DefaultRequestHeaders.Add("Cookie", $"Categorias.Teste={options.TicketDataFormat.Protect(ticket)}");
        return client;
    }

    private static async Task AssertAcessoNegadoAsync(HttpClient client, Guid id, HttpStatusCode esperado)
    {
        await AssertStatusAsync(esperado, client.GetAsync(Rota));
        await AssertStatusAsync(esperado, client.GetAsync($"{Rota}/{id}"));
        await AssertStatusAsync(esperado, client.PostAsJsonAsync(Rota, new { nome = "Criação sem acesso" }));
        await AssertStatusAsync(esperado, client.PutAsJsonAsync($"{Rota}/{id}", new { nome = "Edição sem acesso" }));
        await AssertStatusAsync(esperado, client.PutAsJsonAsync($"{Rota}/{id}/status", new { ativa = false }));
        await AssertStatusAsync(esperado, client.DeleteAsync($"{Rota}/{id}"));
    }

    private static async Task AssertStatusAsync(HttpStatusCode esperado, Task<HttpResponseMessage> requisicao)
    {
        using var response = await requisicao;
        Assert.Equal(esperado, response.StatusCode);
    }

    private static async Task<CategoriaAvisoDto> AtualizarAsync(HttpClient client, string rota, object dados)
    {
        using var response = await client.PutAsJsonAsync(rota, dados);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CategoriaAvisoDto>())!;
    }
}
