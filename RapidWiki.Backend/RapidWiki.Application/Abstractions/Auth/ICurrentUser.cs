namespace RapidWiki.Application.Interfaces;
public interface ICurrentUser
{
    Guid Id { get; }
    Guid? IdAutenticado => Id;
    bool HasPermission(string permission) => false;
    bool IsInRole(string role);
    string? Nivel => null;
    string Role { get; }
}