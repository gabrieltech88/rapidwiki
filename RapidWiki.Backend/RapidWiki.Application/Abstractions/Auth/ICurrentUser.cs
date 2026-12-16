namespace RapidWiki.Application.Interfaces;
public interface ICurrentUser
{
    Guid Id { get; }
    bool HasPermission(string permission) => false;
    bool IsInRole(string role);
    string Role { get; }
}