namespace RapidWiki.Domain.Entities;

public sealed class ProcedimentoAprovacao
{
    public Guid Id { get; private set; }
    public Guid ProcedimentoId { get; private set; }
    public long Versao { get; private set; }
    public Guid SolicitanteId { get; private set; }
    public bool SomenteAdmin { get; private set; }
    public DateTime SolicitadoEm { get; private set; }
    public Guid? ReprovadoPorId { get; private set; }
    public string? Parecer { get; private set; }
    public DateTime? ReprovadoEm { get; private set; }
    public DateTime? PublicadoEm { get; private set; }
    public ICollection<ProcedimentoAprovacaoDepartamento> Aprovacoes { get; private set; } = [];

    private ProcedimentoAprovacao() { }

    public ProcedimentoAprovacao(Guid procedimentoId, long versao, Guid solicitanteId, DateTime agora, bool somenteAdmin = false)
    {
        Id = Guid.NewGuid();
        ProcedimentoId = procedimentoId;
        Versao = versao;
        SolicitanteId = solicitanteId;
        SolicitadoEm = agora;
        SomenteAdmin = somenteAdmin;
    }

    public void Aprovar(IEnumerable<Guid> departamentos, Guid gestorId, Guid roleId, string selo,
        bool automatica, DateTime agora)
    {
        foreach (var departamento in departamentos)
            Aprovacoes.Add(new(departamento, gestorId, roleId, selo, automatica, agora));
    }

    public void Reprovar(Guid gestorId, string parecer, DateTime agora)
    {
        ReprovadoPorId = gestorId;
        Parecer = parecer;
        ReprovadoEm = agora;
    }

    public void RegistrarDecisao(long versao) => Versao = versao;
    public void RegistrarPublicacao(DateTime agora) => PublicadoEm = agora;
}

public sealed class ProcedimentoAprovacaoDepartamento
{
    public Guid Id { get; private set; }
    public Guid DepartamentoId { get; private set; }
    public Guid GestorId { get; private set; }
    public Guid RoleId { get; private set; }
    public string Selo { get; private set; } = string.Empty;
    public bool Automatica { get; private set; }
    public DateTime DecididoEm { get; private set; }

    private ProcedimentoAprovacaoDepartamento() { }

    public ProcedimentoAprovacaoDepartamento(Guid departamentoId, Guid gestorId, Guid roleId, string selo,
        bool automatica, DateTime agora)
    {
        Id = Guid.NewGuid();
        DepartamentoId = departamentoId;
        GestorId = gestorId;
        RoleId = roleId;
        Selo = selo;
        Automatica = automatica;
        DecididoEm = agora;
    }
}
