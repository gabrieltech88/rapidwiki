using RapidWiki.Domain.Enums;

namespace RapidWiki.Domain.Entities;

public sealed record ContextoAtividade(Guid? ProcedimentoId, Guid? MapaMentalId, Guid AutorId, int NivelAutor,
    int NivelMinimo, Guid? RestritoPorId, Guid? RevisaoId, long Versao, long NumeroPublicacao,
    IEnumerable<Departamento> Departamentos)
{
    public static ContextoAtividade De(Procedimento procedimento, ProcedimentoRascunho? revisao = null) =>
        new(procedimento.Id, null, procedimento.AutorId, procedimento.NivelAutor, procedimento.NivelMinimo,
            procedimento.RestritoPorId, revisao?.Id ?? (procedimento.Status == StatusProcedimento.Rascunho ? procedimento.Id : null),
            procedimento.Versao, procedimento.NumeroPublicacao, revisao?.Departamentos ?? procedimento.Departamentos);

    public static ContextoAtividade De(MapaMental mapa, MapaMentalRascunho? revisao = null) =>
        new(null, mapa.Id, mapa.AutorId, mapa.NivelAutor, mapa.NivelMinimo, mapa.RestritoPorId, revisao?.Id,
            mapa.Versao, mapa.VersaoPublicada, revisao?.Departamentos ?? mapa.Departamentos);
}

public sealed class AtividadeConteudo
{
    private AtividadeConteudo() { }

    public AtividadeConteudo(ContextoAtividade contexto, Guid atorId, string ator, DateTime ocorridoEm,
        AcaoAtividade acao, bool exigeEdicao, string? metadados)
    {
        ProcedimentoId = contexto.ProcedimentoId;
        MapaMentalId = contexto.MapaMentalId;
        AutorId = contexto.AutorId;
        NivelAutor = contexto.NivelAutor;
        NivelMinimo = contexto.NivelMinimo;
        RestritoPorId = contexto.RestritoPorId;
        RevisaoId = contexto.RevisaoId;
        Versao = contexto.Versao;
        NumeroPublicacao = contexto.NumeroPublicacao > 0 ? contexto.NumeroPublicacao : null;
        Departamentos = contexto.Departamentos.Select(d => new DepartamentoDaAtividade(d.Id)).ToList();
        AtorId = atorId;
        Ator = ator;
        OcorridoEm = ocorridoEm;
        Acao = acao;
        ExigeEdicao = exigeEdicao;
        Metadados = metadados;
    }

    public long Id { get; private set; }
    public Guid? ProcedimentoId { get; private set; }
    public Guid? MapaMentalId { get; private set; }
    public Guid AutorId { get; private set; }
    public int NivelAutor { get; private set; }
    public int NivelMinimo { get; private set; }
    public Guid? RestritoPorId { get; private set; }
    public Guid? RevisaoId { get; private set; }
    public long Versao { get; private set; }
    public long? NumeroPublicacao { get; private set; }
    public Guid AtorId { get; private set; }
    public string Ator { get; private set; } = null!;
    public DateTime OcorridoEm { get; private set; }
    public AcaoAtividade Acao { get; private set; }
    public bool Legado { get; private set; }
    public bool ExigeEdicao { get; private set; }
    public string? Metadados { get; private set; }
    public IReadOnlyCollection<DepartamentoDaAtividade> Departamentos { get; private set; } = new List<DepartamentoDaAtividade>();
}

public sealed record DepartamentoDaAtividade(Guid DepartamentoId);
