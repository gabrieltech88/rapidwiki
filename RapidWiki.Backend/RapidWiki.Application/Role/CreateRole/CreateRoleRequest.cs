using MediatR;

namespace RapidWiki.Application.CreateRole;

public class CreateRoleRequest : IRequest<Guid>
{
    public string Nivel { get; set; } = "leitor";
    public required string RoleName { get; set; }
}
