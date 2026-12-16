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
                        HttpContext http => http.RequestServices.GetRequiredService<RoleAccess>()
                            .Allows(context.User, permission, http.RequestAborted),
                        Microsoft.AspNetCore.SignalR.HubInvocationContext hub =>
                            hub.ServiceProvider.GetRequiredService<RoleAccess>()
                                .Allows(context.User, permission, hub.Context.ConnectionAborted),
                        _ => Task.FromResult(false)
                    }));
            }
            foreach (var permission in Permissions.Reservadas)
                options.AddPolicy(permission, policy => policy.RequireAssertion(_ => false));
        });
    }
}
