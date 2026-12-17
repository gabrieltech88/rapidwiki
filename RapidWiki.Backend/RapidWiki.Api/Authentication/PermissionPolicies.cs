using System.Security.Claims;
using RapidWiki.Api.Notifications;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Infrastructure.Services;

namespace RapidWiki.Api.Authentication;

public static class PermissionPolicies
{
    public static IServiceCollection AddPermissionPolicies(this IServiceCollection services)
    {
        return services.AddAuthorization(options =>
        {
            foreach (var permission in Permissions.Padrao("admin"))
            {
                options.AddPolicy(permission, policy => policy.RequireAuthenticatedUser().RequireAssertion(context =>
                    context.Resource switch
                    {
                        HttpContext http => AllowsHttpAsync(http, context.User, permission),
                        Microsoft.AspNetCore.SignalR.HubInvocationContext hub when !NotificationSession.Protects(permission) =>
                            hub.ServiceProvider.GetRequiredService<RoleAccess>()
                                .Allows(context.User, permission, hub.Context.ConnectionAborted),
                        _ => Task.FromResult(false)
                    }));
            }
            foreach (var permission in Permissions.Reservadas)
                options.AddPolicy(permission, policy => policy.RequireAssertion(_ => false));
        });
    }

    private static async Task<bool> AllowsHttpAsync(HttpContext http, ClaimsPrincipal principal, string permission)
    {
        var services = http.RequestServices;
        if (!await services.GetRequiredService<RoleAccess>().Allows(principal, permission, http.RequestAborted))
            return false;

        return !NotificationSession.Protects(permission) ||
            await NotificationSession.FromHttpAsync(http) is { } session &&
            await session.IsCurrentAsync(services.GetRequiredService<NotificationSessionRevocations>(), http.RequestAborted);
    }
}
