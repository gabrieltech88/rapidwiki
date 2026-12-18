using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Exceptions;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Services;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Authorization;

public sealed class HierarchicalRoleTests(GmudMySqlFixture database) : IClassFixture<GmudMySqlFixture>
{
    [MySqlGmudFact]
    public async Task HerancaIndependenteRevogacaoEAtribuicaoUnica()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDbContext<RapidWikiDbContext>(options => database.Configurar(options));
        services.AddIdentityCore<IdentityUser<Guid>>().AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<RapidWikiDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RapidWikiDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var manager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var roles = new RoleService(manager, db);
        var access = new RoleAccess(db, Microsoft.Extensions.Options.Options.Create(new IdentityOptions()));

        var first = await roles.CreateAsync("Equipe de edição", "editor");
        var second = await roles.CreateAsync("Equipe de gestão", "gestor");
        var initial = await roles.ListAsync(default);
        Assert.Equal(Permissions.Padrao("editor").Order(), initial.Single(role => role.Id == first).Permissoes);
        Assert.Equal("gestor", initial.Single(role => role.Id == second).Nivel);
        await Assert.ThrowsAsync<ConflictException>(() => roles.CreateAsync("Elevação", "admin"));
        await Assert.ThrowsAsync<ConflictException>(() => roles.UpdateAsync(first, [Permissions.Administracao.CriarRole], default));
        await Assert.ThrowsAsync<ConflictException>(() => roles.UpdateAsync(first, [Permissions.Administracao.ConsultarAuditoria], default));

        var user = new IdentityUser<Guid>("teste-roles@example.invalid")
            { Id = Guid.NewGuid(), EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, "Equipe de edição")).Succeeded);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new("AspNet.Identity.SecurityStamp", user.SecurityStamp!),
            new(ClaimTypes.Role, "Admin")
        ], "Teste"));
        Assert.True(await access.Allows(principal, Permissions.Procedimentos.Criar, default));
        Assert.False(await access.Allows(principal, Permissions.Administracao.CriarRole, default));
        Assert.True(await access.Allows(principal, Permissions.Comunicacao.CriarAviso, default));
        await roles.UpdateAsync(first, [], default);
        Assert.False(await access.Allows(principal, Permissions.Comunicacao.CriarAviso, default));
        Assert.False(await access.Allows(principal, Permissions.Procedimentos.Criar, default));
        Assert.Contains(Permissions.Procedimentos.Criar,
            (await roles.ListAsync(default)).Single(role => role.Id == second).Permissoes);

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            var identity = new IdentityService(users, db);
            await identity.UpdateUsuarioAsync(user.Id, user.UserName!, "Equipe de gestão", null);
            await transaction.CommitAsync();
        }
        Assert.Equal("Equipe de gestão", Assert.Single(await users.GetRolesAsync(user)));
        Assert.False(await access.Allows(principal, Permissions.Procedimentos.Criar, default));

        Assert.True((await manager.CreateAsync(new IdentityRole<Guid>("Admin") { Id = Guid.NewGuid() })).Succeeded);
        var admin = new IdentityUser<Guid>("admin-roles@example.invalid")
            { Id = Guid.NewGuid(), EmailConfirmed = true };
        Assert.True((await users.CreateAsync(admin)).Succeeded);
        Assert.True((await users.AddToRoleAsync(admin, "Admin")).Succeeded);
        var identityService = new IdentityService(users, db);
        await Assert.ThrowsAsync<ConflictException>(() => identityService.UpdateUsuarioStatusAsync(admin.Id, false));
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await Assert.ThrowsAsync<ConflictException>(() =>
                identityService.UpdateUsuarioAsync(admin.Id, admin.UserName!, "Equipe de gestão", null));
        }
        Assert.True(admin.EmailConfirmed);
        Assert.Equal("Admin", Assert.Single(await users.GetRolesAsync(admin)));

        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = first });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
