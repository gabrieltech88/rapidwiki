using RapidWiki.Application.Common.Authorization;
using System.Security.Claims;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Api.Authentication;

public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal User => _httpContextAccessor.HttpContext?.User
        ?? throw new UnauthorizedAccessException(
            "Usuário não autenticado."
        );

    public Guid? IdAutenticado => _httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true ? Id : null;

    public Guid Id
    {
        get
        {
            var value = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!Guid.TryParse(value, out var userId))
            {
                throw new UnauthorizedAccessException();
            }

            return userId;
        }
    }

    public string Role
    {
        get
        {
            var role = User.FindFirstValue(
                ClaimTypes.Role
            );

            if (string.IsNullOrWhiteSpace(role))
            {
                throw new UnauthorizedAccessException(
                    "Role do usuário não encontrada."
                );
            }

            return role;
        }
    }

    public string? Nivel => User.FindFirstValue(Permissions.LevelClaim);

    public bool HasPermission(string permission) => User.HasClaim(Permissions.Claim, permission);

    public bool IsInRole(string role)
    {
        return User.IsInRole(role) ||
            role == Roles.Editor && User.FindFirstValue(Permissions.LevelClaim) is "editor" or "gestor";
    }
}