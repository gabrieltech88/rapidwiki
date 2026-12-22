using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Interfaces;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Infrastructure.Services;

public sealed record RoleDetails(Guid Id, string Nome, string Nivel, string[] Permissoes);

public class RoleService(RoleManager<IdentityRole<Guid>> manager, RapidWikiDbContext db) : IRoleService
{
    public static string NativeLevel(string? name) => name switch
    {
        "ADMIN" => "admin",
        "EDITOR" => "editor",
        "GESTOR" => "gestor",
        _ => "leitor"
    };

    public async Task<Guid> CreateAsync(string roleName, string nivel)
    {
        if (string.IsNullOrWhiteSpace(roleName) || roleName.Trim().Length > 256 ||
            nivel is not ("leitor" or "editor" or "gestor"))
            throw new ConflictException("Informe um nome válido e selecione Leitor, Editor ou Gestor.");

        await using var transaction = await db.Database.BeginTransactionAsync();
        var role = new IdentityRole<Guid>(roleName.Trim()) { Id = Guid.NewGuid() };
        var result = await manager.CreateAsync(role);
        if (!result.Succeeded)
            throw new ConflictException(string.Join(", ", result.Errors.Select(error => error.Description)));

        AddClaims(role.Id, nivel);
        db.AuditarRole(null, new RoleDetails(role.Id, roleName.Trim(), nivel,
            Permissions.Padrao(nivel).Order(StringComparer.Ordinal).ToArray()));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return role.Id;
    }

    public async Task<IReadOnlyList<RoleDetails>> ListAsync(CancellationToken ct)
    {
        var roles = await db.Roles.AsNoTracking().OrderBy(role => role.Name).ToListAsync(ct);
        var claims = (await db.RoleClaims.AsNoTracking()
            .Where(claim => claim.ClaimType == Permissions.LevelClaim || claim.ClaimType == Permissions.Claim)
            .ToListAsync(ct)).ToLookup(claim => claim.RoleId);

        return roles.Select(role => new RoleDetails(role.Id, role.Name!,
            claims[role.Id].Single(claim => claim.ClaimType == Permissions.LevelClaim).ClaimValue!,
            claims[role.Id].Where(claim => claim.ClaimType == Permissions.Claim)
                .Select(claim => claim.ClaimValue!).Order().ToArray())).ToArray();
    }

    public async Task UpdateAsync(Guid id, string[] permissions, CancellationToken ct)
    {
        var allowed = Permissions.Padrao("gestor").ToHashSet(StringComparer.Ordinal);
        if (permissions is null || permissions.Any(permission => !allowed.Contains(permission)))
            throw new ConflictException("Selecione somente permissões disponíveis para esta role.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var role = (await db.Roles.FromSqlInterpolated(
            $"SELECT * FROM AspNetRoles WHERE Id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (role is null || role.NormalizedName == "ADMIN")
            throw new ConflictException("A role selecionada não pode ser editada.");

        var claims = await db.RoleClaims.AsNoTracking()
            .Where(claim => claim.RoleId == id && (claim.ClaimType == Permissions.LevelClaim || claim.ClaimType == Permissions.Claim))
            .ToListAsync(ct);
        var nivel = claims.Single(claim => claim.ClaimType == Permissions.LevelClaim).ClaimValue!;
        var antes = claims.Where(claim => claim.ClaimType == Permissions.Claim)
            .Select(claim => claim.ClaimValue!).Order(StringComparer.Ordinal).ToArray();
        var depois = permissions.Concat(Permissions.Leitor.Where(permission =>
            permission.StartsWith("sessao.", StringComparison.Ordinal)))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

        if (!antes.SequenceEqual(depois, StringComparer.Ordinal))
        {
            await db.RoleClaims.Where(claim => claim.RoleId == id && claim.ClaimType == Permissions.Claim)
                .ExecuteDeleteAsync(ct);
            AddPermissions(id, depois);
            db.AuditarRole(new RoleDetails(id, role.Name!, nivel, antes), new RoleDetails(id, role.Name!, nivel, depois));
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    internal async Task SeedAsync()
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        foreach (var name in new[] { "Admin", "Editor", "Gestor", "User" })
        {
            if (await manager.RoleExistsAsync(name))
                continue;
            var result = await manager.CreateAsync(new IdentityRole<Guid>(name) { Id = Guid.NewGuid() });
            if (!result.Succeeded)
                throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Description)));
        }

        var missing = await db.Roles.Where(role => !db.RoleClaims.Any(claim =>
            claim.RoleId == role.Id && claim.ClaimType == Permissions.LevelClaim)).ToListAsync();
        foreach (var role in missing)
            AddClaims(role.Id, NativeLevel(role.NormalizedName));

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private void AddClaims(Guid id, string nivel)
    {
        db.RoleClaims.Add(new IdentityRoleClaim<Guid>
            { RoleId = id, ClaimType = Permissions.LevelClaim, ClaimValue = nivel });
        AddPermissions(id, Permissions.Padrao(nivel));
    }

    private void AddPermissions(Guid id, IEnumerable<string> permissions) =>
        db.RoleClaims.AddRange(permissions.Select(permission => new IdentityRoleClaim<Guid>
            { RoleId = id, ClaimType = Permissions.Claim, ClaimValue = permission }));
}
