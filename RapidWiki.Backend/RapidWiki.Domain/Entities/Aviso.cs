namespace RapidWiki.Domain.Entities;

public enum PrioridadeAviso { Normal, Importante, Urgente }
public enum RecursoAviso { Procedimento, Gmud }

public sealed class Aviso
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid AutorId { get; init; }
    public int NivelAutor { get; init; }
    public DateTime CriadoEm { get; init; }
    public string Titulo { get; set; } = "";
    public string Conteudo { get; set; } = "";
    public Guid CategoriaId { get; set; }
    public CategoriaAviso Categoria { get; private set; } = null!;
    public string? CategoriaPublicada { get; private set; }
    public PrioridadeAviso Prioridade { get; set; }
    public bool Geral { get; set; }
    public string FiltrosPublico { get; set; } = "";
    public RecursoAviso? RecursoTipo { get; set; }
    public Guid? RecursoId { get; set; }
    public DateTime? AgendadoPara { get; private set; }
    public DateTime? PublicadoEm { get; private set; }
    public string? FalhaAgendamento { get; private set; }
    public bool Fixado { get; set; }
    public List<DestinatarioAviso> Destinatarios { get; private set; } = [];

    public void Agendar(DateTime? data)
    {
        AgendadoPara = data;
        FalhaAgendamento = null;
    }

    public void RegistrarFalha(string mensagem)
    {
        AgendadoPara = null;
        FalhaAgendamento = mensagem;
    }

    public void Publicar(DateTime data, string categoria, IEnumerable<Guid> destinatarios)
    {
        if (PublicadoEm.HasValue)
            throw new InvalidOperationException("O aviso já foi publicado.");

        PublicadoEm = data;
        CategoriaPublicada = categoria;
        Agendar(null);
        Destinatarios.AddRange(destinatarios.Distinct().Select(id => new DestinatarioAviso(Id, id)));
    }
}

public sealed record DestinatarioAviso(Guid AvisoId, Guid UsuarioId);
