using RapidWiki.Domain.Enums;

namespace RapidWiki.Domain.Entities;

public class GmudComunicacao
{
    public Guid Id { get; private set; }
    public Guid GmudId { get; private set; }

    public int Ordem { get; private set; }
    public string Parte { get; private set; } = string.Empty;
    public string Contato { get; private set; } = string.Empty;
    public CanalComunicacao? Canal { get; private set; }
    public MomentoComunicacao? Momento { get; private set; }

    /// <summary>
    /// Usuário da wiki avisado, quando a parte é um usuário. O contato continua sendo o texto informado.
    /// </summary>
    public Guid? UsuarioId { get; private set; }
    public Usuario? Usuario { get; private set; }

    public bool Enviada { get; private set; }
    public DateTime? EnviadaEm { get; private set; }
    public Guid? EnviadaPorId { get; private set; }
    public Usuario? EnviadaPor { get; private set; }

    private GmudComunicacao()
    {
    }

    internal GmudComunicacao(int ordem, string parte, string contato, CanalComunicacao? canal, MomentoComunicacao? momento, Guid? usuarioId)
    {
        Id = Guid.NewGuid();
        Ordem = ordem;
        Parte = parte;
        Contato = contato;
        Canal = canal;
        Momento = momento;
        UsuarioId = usuarioId;
    }

    internal void RegistrarEnvio(bool enviada, Guid usuarioId)
    {
        Enviada = enviada;
        EnviadaEm = DateTime.UtcNow;
        EnviadaPorId = usuarioId;
    }
}
