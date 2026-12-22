namespace RapidWiki.Domain.Entities;

public sealed class VersaoPublicada
{
    private VersaoPublicada() { }

    public VersaoPublicada(Procedimento procedimento, Guid publicador, DateTime data)
        : this(procedimento, procedimento.NumeroPublicacao, procedimento.Titulo, procedimento.Descricao,
            procedimento.Conteudo, publicador, data)
    {
        ProcedimentoId = procedimento.Id;
    }

    public VersaoPublicada(MapaMental mapa, Guid publicador)
        : this(mapa, mapa.VersaoPublicada, mapa.Titulo!, mapa.Descricao!, mapa.ConteudoPublicado!,
            publicador, mapa.PublicadoEm!.Value)
    {
        MapaMentalId = mapa.Id;
    }

    private VersaoPublicada(IConteudoDepartamental fonte, long numero, string titulo, string descricao,
        string conteudo, Guid publicador, DateTime data)
    {
        Numero = numero;
        Titulo = titulo;
        Descricao = descricao;
        Conteudo = conteudo;
        AutorId = fonte.AutorId;
        PublicadorId = publicador;
        PublicadoEm = data;
        NivelMinimo = fonte.NivelMinimo;
        NivelRestricao = fonte.NivelRestricao;
        RestritoPorId = fonte.RestritoPorId;
        Departamentos = fonte.Departamentos.Select(d => new DepartamentoDaVersao(d.Id, d.Nome)).ToList();
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? ProcedimentoId { get; private set; }
    public Guid? MapaMentalId { get; private set; }
    public long Numero { get; private set; }
    public string Titulo { get; private set; } = null!;
    public string Descricao { get; private set; } = null!;
    public string Conteudo { get; private set; } = null!;
    public Guid AutorId { get; private set; }
    public Guid? PublicadorId { get; private set; }
    public DateTime? PublicadoEm { get; private set; }
    public DateTime? CapturadoEm { get; private set; }
    public int NivelMinimo { get; private set; }
    public int NivelRestricao { get; private set; }
    public Guid? RestritoPorId { get; private set; }
    public IReadOnlyCollection<DepartamentoDaVersao> Departamentos { get; private set; } = new List<DepartamentoDaVersao>();
}

public sealed record DepartamentoDaVersao(Guid DepartamentoId, string Nome);
