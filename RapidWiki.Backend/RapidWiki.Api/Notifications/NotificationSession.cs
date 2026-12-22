using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using RapidWiki.Api.Controllers;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Infrastructure.Services;

namespace RapidWiki.Api.Notifications;

internal sealed record NotificationSession(Guid Id, DateTimeOffset ExpiresAt)
{
    private const string Property = ".rapidwiki.notification-session";

    public static void Register(IServiceCollection services)
    {
        services.AddScoped<NotificationSessionRevocations>();
        services.AddSingleton<NotificationConnections>();
        services.AddSingleton<INotificationSignal, NotificationSignal>();
        services.ConfigureApplicationCookie(options =>
        {
            var checkSliding = options.Events.OnCheckSlidingExpiration;
            options.Events.OnCheckSlidingExpiration = async context =>
            {
                await checkSliding(context);
                if (IsBackgroundRequest(context.Request))
                    context.ShouldRenew = false;
            };

            // Keep Identity's SecurityStampValidator, including rejection of stale stamps.
            var validateIdentity = options.Events.OnValidatePrincipal;
            options.Events.OnValidatePrincipal = async context =>
            {
                var original = context.Principal;
                var issued = context.Properties.IssuedUtc;
                await validateIdentity(context);
                if (context.Principal is not null && original is not null &&
                    !context.Properties.Items.ContainsKey(Property))
                {
                    // Old tickets can be renewed without signing in again. Use a stable ID
                    // so concurrent upgrades of the same ticket share a revocation.
                    var key = string.Join(':', original.FindFirstValue(ClaimTypes.NameIdentifier),
                        original.FindFirstValue("AspNet.Identity.SecurityStamp"),
                        issued?.ToString("O", CultureInfo.InvariantCulture));
                    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
                    context.Properties.Items[Property] = new Guid(hash.AsSpan(0, 16)).ToString();
                    context.ShouldRenew = true;
                }

                else if (IsBackgroundRequest(context.Request))
                {
                    // Periodic refreshes and reconnects leave the cookie expiry tied to ordinary use of the app.
                    context.ShouldRenew = false;
                }

                if (context.Principal is not null && FromProperties(context.Properties) is { } session)
                    context.HttpContext.Features.Set(session);
            };
            var signIn = options.Events.OnSigningIn;
            options.Events.OnSigningIn = async context =>
            {
                await signIn(context);
                context.Properties.Items.TryAdd(Property, Guid.NewGuid().ToString());
            };
            options.Events.OnSigningOut = async context =>
            {
                if (context.HttpContext.Features.Get<NotificationSession>() is { } session)
                {
                    // A renewed ticket for this session may exist in another tab.
                    var expiresAt = DateTimeOffset.UtcNow.Add(options.ExpireTimeSpan);
                    if (session.ExpiresAt > expiresAt)
                        expiresAt = session.ExpiresAt;

                    await context.HttpContext.RequestServices.GetRequiredService<NotificationSessionRevocations>()
                        .RevokeAsync(session.Id, expiresAt.UtcDateTime, CancellationToken.None);
                }
            };
        });
    }

    public static async Task<NotificationSession?> FromHttpAsync(HttpContext http)
    {
        var auth = await http.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        return auth.Succeeded ? FromProperties(auth.Properties!) : null;
    }

    private static NotificationSession? FromProperties(AuthenticationProperties properties) =>
        properties.ExpiresUtc is { } expires &&
        properties.Items.TryGetValue(Property, out var value) && Guid.TryParse(value, out var id)
            ? new NotificationSession(id, expires)
            : null;

    public async Task<bool> IsCurrentAsync(NotificationSessionRevocations revocations, CancellationToken ct) =>
        ExpiresAt > DateTimeOffset.UtcNow && !await revocations.ContainsAsync(Id, ct);

    private static bool IsBackgroundRequest(HttpRequest request) =>
        request.Path.StartsWithSegments(NotificationHub.Path) ||
        HttpMethods.IsGet(request.Method) &&
        (request.Path.StartsWithSegments("/app/v1/notifications") ||
         request.Path.StartsWithSegments("/" + ApiHealthController.Path));

    public static bool Protects(string permission) => permission is Permissions.Comunicacao.ConsultarNotificacoes
        or Permissions.Comunicacao.MarcarNotificacoesLidas or Permissions.Comunicacao.ReceberNotificacoes;
}
