using System.Data.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.CreateUsuario;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.UpdateUsuario;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;
using RapidWiki.Infrastructure.Services;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Authorization;

public sealed class AuditoriaAdministrativaTests(GmudMySqlFixture banco) : IClassFixture<GmudMySqlFixture>
{
    private static readonly Guid AtorId = Guid.NewGuid();

    [MySqlGmudFact]
    public async Task PersisteEstadosDeRolesUsuariosDepartamentosECatalogos()
    {
        await using var provider = MontarServicos();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RapidWikiDbContext>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
        var uow = new UnitOfWork(db);
        var departamentos = new DepartamentoRepository(db, uow);
        var usuarios = new UsuarioRepository(db);
        var identity = scope.ServiceProvider.GetRequiredService<IdentityService>();

        var roleInicial = await roles.CreateAsync("Auditoria - leitura", "leitor");
        var roleFinal = await roles.CreateAsync("Auditoria - edição", "editor");
        await roles.UpdateAsync(roleFinal, [], default);
        await roles.UpdateAsync(roleFinal, [], default);

        var origem = await departamentos.CreateAsync(new Departamento("Auditoria - origem"));
        var destino = await departamentos.CreateAsync(new Departamento("Auditoria - destino"));
        destino.AtualizarNome("Auditoria - destino atualizado");
        await departamentos.UpdateAsync(destino);
        const string senha = "Auditoria#Senha123!";
        const string email = "auditoria@example.invalid";
        var criado = await new CreateUsuarioHandler(usuarios, departamentos, identity, uow).Handle(new CreateUsuarioRequest
        {
            Nome = "Usuário de teste", Email = email, Password = senha,
            Role = "Auditoria - leitura", DepartamentoIds = [origem.Id]
        }, default);
        await new UpdateUsuarioHandler(departamentos, uow, usuarios, identity).Handle(
            new UpdateUsuarioRequest(criado.Id, "Usuário de teste", email, "Auditoria - edição", [destino.Id], true), default);

        await identity.UpdateUsuarioStatusAsync(criado.Id, false);
        db.ChangeTracker.Clear();
        await departamentos.DeleteAsync(destino.Id);

        var categorias = new CategoriaAvisoRepository(db, uow);
        var categoria = new CategoriaAviso("Categoria de auditoria");
        categorias.Adicionar(categoria);
        await categorias.SalvarAsync();
        categorias.Remover(categoria);
        await categorias.SalvarAsync();

        var catalogo = new GmudCatalogRepository(db);
        var opcao = new GmudCatalogOption(GmudCatalogKind.Impacto, "Opção de auditoria", true, false);
        catalogo.Adicionar(opcao);
        await catalogo.SalvarAsync(default);
        opcao.DefinirStatus(false);
        await catalogo.SalvarAsync(default);

        await using var leitura = banco.AbrirContexto();
        var trilha = await Registros(leitura).Where(item =>
            item.RecursoId == criado.Id || item.RecursoId == roleFinal || item.RecursoId == destino.Id ||
            item.RecursoId == categoria.Id || item.RecursoId == opcao.Id).ToListAsync();
        Assert.All(trilha, item =>
        {
            Assert.Equal(AtorId, item.AtorId);
            Assert.InRange(item.DataUtc, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow);
            Assert.DoesNotContain(email, item.Antes + item.Depois);
            Assert.DoesNotContain(senha, item.Antes + item.Depois);
            Assert.DoesNotContain("PasswordHash", item.Antes + item.Depois);
            Assert.DoesNotContain("SecurityStamp", item.Antes + item.Depois);
        });

        var role = Assert.Single(trilha, item => item.Recurso == "Role" && item.Operacao == "Alterar");
        Assert.Contains(Permissions.Procedimentos.Criar, role.Antes);
        Assert.DoesNotContain(Permissions.Procedimentos.Criar, role.Depois);
        Assert.Contains(trilha, item => item.Recurso == "Role" && item.Operacao == "Criar" && item.Antes is null);

        var vinculos = trilha.Where(item => item.Recurso == "UsuarioRole").ToList();
        Assert.Equal(3, vinculos.Count);
        var removido = Assert.Single(vinculos, item => item.Operacao == "Excluir");
        Assert.Contains(roleInicial.ToString(), removido.Antes);
        var atribuido = Assert.Single(vinculos, item => item.Depois?.Contains(roleFinal.ToString()) == true);
        Assert.Equal(removido.OperacaoId, atribuido.OperacaoId);
        Assert.Contains(trilha, item => item.Recurso == "UsuarioGerente" && item.Operacao == "Alterar");
        Assert.Contains(trilha, item => item.Recurso == "UsuarioStatus" && item.Depois == "{\"Ativo\": false}");

        var exclusao = Assert.Single(trilha, item => item.Recurso == "Departamento" && item.Operacao == "Excluir");
        Assert.Null(exclusao.Depois);
        Assert.Contains("destino atualizado", exclusao.Antes);
        Assert.Contains(trilha, item => item.Recurso == "UsuarioDepartamento" && item.Operacao == "Excluir" &&
            item.Antes?.Contains(destino.Id.ToString()) == true && item.OperacaoId == exclusao.OperacaoId);
        Assert.Contains(trilha, item => item.Recurso == "CategoriaAviso" && item.Operacao == "Excluir");
        var alteracaoCatalogo = Assert.Single(trilha, item => item.Recurso == "CatalogoGmud" && item.Operacao == "Alterar");
        Assert.Contains("\"Ativa\": true", alteracaoCatalogo.Antes);
        Assert.Contains("\"Ativa\": false", alteracaoCatalogo.Depois);
    }

    [MySqlGmudFact]
    public async Task FalhaNaAuditoriaRevertePermissoesERegistrosExistentesSaoImutaveis()
    {
        await using var provider = MontarServicos(new RejeitarInsercaoAuditoria());
        await using var criacao = provider.CreateAsyncScope();
        var role = await criacao.ServiceProvider.GetRequiredService<RoleService>().CreateAsync("Auditoria - rollback", "editor");

        await using var alteracao = provider.CreateAsyncScope();
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            alteracao.ServiceProvider.GetRequiredService<RoleService>().UpdateAsync(role, [], default));

        await using var leitura = banco.AbrirContexto();
        Assert.True(await leitura.RoleClaims.AnyAsync(claim => claim.RoleId == role &&
            claim.ClaimValue == Permissions.Procedimentos.Criar));
        var registro = await Registros(leitura).SingleAsync(item => item.RecursoId == role);
        Assert.Equal("Criar", registro.Operacao);

        var tipo = leitura.Model.GetEntityTypes().Single(entity => entity.GetTableName() == "AuditoriaAdministrativa").ClrType;
        var persistido = leitura.Find(tipo, registro.Id)!;
        leitura.Entry(persistido).Property("Operacao").CurrentValue = "Alterar";
        Assert.Throws<InvalidOperationException>(() => leitura.SaveChanges());
        leitura.Remove(persistido);
        await Assert.ThrowsAsync<InvalidOperationException>(() => leitura.SaveChangesAsync());
        Assert.Equal("Criar", (await Registros(leitura).SingleAsync(item => item.RecursoId == role)).Operacao);
    }

    [MySqlGmudFact]
    public async Task EdicaoConcorrenteNaoGravaUmEstadoAnteriorDesatualizado()
    {
        await using var provider = MontarServicos();
        await using var primeira = provider.CreateAsyncScope();
        await using var segunda = provider.CreateAsyncScope();
        var inicial = new GmudCatalogOption(GmudCatalogKind.Ambiente, "Auditoria concorrente", false, false);
        var um = new GmudCatalogRepository(primeira.ServiceProvider.GetRequiredService<RapidWikiDbContext>());
        var dois = new GmudCatalogRepository(segunda.ServiceProvider.GetRequiredService<RapidWikiDbContext>());
        um.Adicionar(inicial);
        await um.SalvarAsync(default);

        var desatualizado = (await dois.ObterAsync(inicial.Tipo, inicial.Id, default))!;
        inicial.DefinirStatus(false);
        await um.SalvarAsync(default);
        desatualizado.Atualizar("Auditoria concorrente renomeada", false, false);
        await Assert.ThrowsAsync<ConflictException>(() => dois.SalvarAsync(default));

        await using var leitura = banco.AbrirContexto();
        var registro = await Registros(leitura).SingleAsync(item =>
            item.RecursoId == inicial.Id && item.Operacao == "Alterar");
        Assert.Contains("\"Ativa\": true", registro.Antes);
        Assert.Contains("\"Ativa\": false", registro.Depois);
        Assert.DoesNotContain("renomeada", registro.Depois);
    }

    private ServiceProvider MontarServicos(RejeitarInsercaoAuditoria? interceptor = null)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<ICurrentUser, SessaoAdministrativa>();
        services.AddDbContext<RapidWikiDbContext>(options =>
        {
            banco.Configurar(options);
            if (interceptor is not null)
                options.AddInterceptors(interceptor);
        });
        services.AddIdentityCore<IdentityUser<Guid>>().AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<RapidWikiDbContext>();
        services.AddScoped<RoleService>();
        services.AddScoped<IdentityService>();
        return services.BuildServiceProvider();
    }

    private static IQueryable<Registro> Registros(RapidWikiDbContext db) =>
        db.Database.SqlQueryRaw<Registro>("SELECT * FROM AuditoriaAdministrativa");

    private sealed record Registro(Guid Id, Guid OperacaoId, Guid AtorId, DateTime DataUtc,
        string Operacao, string Recurso, Guid RecursoId, string? Antes, string? Depois);

    private sealed class SessaoAdministrativa : ICurrentUser
    {
        public Guid Id => AtorId;
        public string Role => Roles.Admin;
        public bool IsInRole(string role) => role == Role;
    }

    private sealed class RejeitarInsercaoAuditoria : DbCommandInterceptor
    {
        private bool _primeiraInsercao = true;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO `AuditoriaAdministrativa`", StringComparison.Ordinal))
            {
                if (!_primeiraInsercao)
                    throw new InvalidOperationException("Falha simulada ao inserir auditoria.");

                _primeiraInsercao = false;
            }

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
