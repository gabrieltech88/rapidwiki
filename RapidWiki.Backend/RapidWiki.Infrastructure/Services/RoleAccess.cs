using System.Security.Claims;
using RapidWiki.Application.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Infrastructure.Services;

public sealed class RoleAccess(RapidWikiDbContext db, IOptions<IdentityOptions> identity)
{
    public async Task<bool> Allows(ClaimsPrincipal principal, string permission, CancellationToken ct)
    {
        if (!Guid.TryParse(principal.FindFirstValue(identity.Value.ClaimsIdentity.UserIdClaimType), out var id))
            return false;

        var stamp = principal.FindFirstValue(identity.Value.ClaimsIdentity.SecurityStampClaimType);
        if (stamp is null)
            return false;

        return await AllowsUserAsync(id, permission, ct, stamp);
    }

    internal async Task<bool> AllowsUserAsync(Guid id, string permission, CancellationToken ct, string? stamp = null)
    {
        var query = from user in db.Users
                    join membership in db.UserRoles on user.Id equals membership.UserId
                    join role in db.Roles on membership.RoleId equals role.Id
                    join claim in db.RoleClaims on role.Id equals claim.RoleId
                    where user.Id == id && user.EmailConfirmed && (stamp == null || user.SecurityStamp == stamp) &&
                          claim.ClaimType == Permissions.Claim && claim.ClaimValue == permission
                    select role.NormalizedName;

        return Permissions.Admin.Contains(permission)
            ? await query.AnyAsync(name => name == "ADMIN", ct)
            : await query.AnyAsync(ct);
    }
}

internal static class RoleAccessRegistration
{
    internal static IServiceCollection AddRoleAccess(this IServiceCollection services)
    {
        services.AddScoped<RoleAccess>();
        services.AddScoped<RoleService>();
        services.AddScoped<IRoleService>(
            provider => provider.GetRequiredService<RoleService>());
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        return services;
    }
}
