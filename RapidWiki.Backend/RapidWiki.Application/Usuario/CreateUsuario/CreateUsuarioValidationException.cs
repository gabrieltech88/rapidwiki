namespace RapidWiki.Application.CreateUsuario;

public sealed class CreateUsuarioValidationException(string field, string[] messages, bool conflict = false)
    : Exception("Não foi possível validar o cadastro do usuário.")
{
    public string Field { get; } = field;
    public string[] Messages { get; } = messages;
    public bool Conflict { get; } = conflict;
}
