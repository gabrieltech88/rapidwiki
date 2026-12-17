namespace RapidWiki.Domain.Entities;

public class GmudGestorEnvolvido
{
    public Guid Id { get; private set; }
    public Guid GmudId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public Usuario Usuario { get; private set; } = null!;

    private GmudGestorEnvolvido()
    {
    }

    internal GmudGestorEnvolvido(Guid usuarioId)
    {
        Id = Guid.NewGuid();
        UsuarioId = usuarioId;
    }
}
