using System.ComponentModel.DataAnnotations;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;

namespace RapidWiki.Application.Gmuds;

/// <summary>
/// Corpo enviado pelo formulário ao criar ou editar uma GMUD. As datas devem vir em ISO 8601 com fuso.
/// </summary>
public record GmudFormulario : IValidatableObject
{
    public string Titulo { get; init; } = string.Empty;
    [EnumDataType(typeof(TipoGmud))]
    public TipoGmud Tipo { get; init; }
    [EnumDataType(typeof(PrioridadeGmud))]
    public PrioridadeGmud Prioridade { get; init; }
    public string? OQueSeraFeito { get; init; }
    public string? Justificativa { get; init; }
    public List<string> ProtocolosIxc { get; init; } = [];
    public List<string> AmbientesAfetados { get; init; } = [];
    public List<Guid>? AmbienteIds { get; init; }
    public List<Guid>? DepartamentoImpactadoIds { get; init; }
    private Guid? _impactoOpcaoId;
    private bool _impactoInformado;
    public Guid? ImpactoOpcaoId
    {
        get => _impactoOpcaoId;
        init
        {
            _impactoOpcaoId = value;
            _impactoInformado = true;
        }
    }

    public GmudCatalogSelection ParaSelecaoCatalogo() =>
        new(AmbienteIds, ImpactoOpcaoId, _impactoInformado, AmbientesAfetados ?? [],
            HaveraIndisponibilidade, ImpactaClientes);
    public List<string> Documentacoes { get; init; } = [];
    public bool HaveraIndisponibilidade { get; init; }
    public int? DuracaoIndisponibilidadeMinutos { get; init; }
    public bool ImpactaClientes { get; init; }
    public int? QuantidadeClientes { get; init; }
    public string? ObservacaoClientes { get; init; }
    [EnumDataType(typeof(NivelRisco))]
    public NivelRisco Risco { get; init; }
    public string? RiscoExecucao { get; init; }
    public string? RiscoNaoImplementacao { get; init; }
    public DateTime? InicioPrevisto { get; init; }
    public DateTime? FimPrevisto { get; init; }
    public DateTime? Deadline { get; init; }
    public DateTime? DataAlternativa { get; init; }
    public bool PrecisaBackup { get; init; }
    public string? BackupResponsavel { get; init; }
    public DateTime? BackupEm { get; init; }
    public Guid? ResponsavelTecnicoId { get; init; }
    public List<Guid> ExecutorIds { get; init; } = [];
    public List<Guid> ValidadorIds { get; init; } = [];
    public List<Guid> GestorIds { get; init; } = [];
    public string? RecursosNecessarios { get; init; }
    public List<DadosPasso> PassosExecucao { get; init; } = [];
    public List<DadosComunicacao> Comunicacoes { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var comunicacao in Comunicacoes ?? [])
        {
            if (comunicacao is null ||
                (comunicacao.Canal is { } canal && !Enum.IsDefined(canal)) ||
                (comunicacao.Momento is { } momento && !Enum.IsDefined(momento)))
            {
                yield return new ValidationResult("Informe um canal e um momento de comunicação válidos.", [nameof(Comunicacoes)]);
                yield break;
            }
        }
    }

    public DadosGmud ParaDados() => new(
        Titulo,
        Tipo,
        Prioridade,
        OQueSeraFeito ?? string.Empty,
        Justificativa ?? string.Empty,
        ProtocolosIxc ?? [],
        AmbientesAfetados ?? [],
        HaveraIndisponibilidade,
        DuracaoIndisponibilidadeMinutos,
        ImpactaClientes,
        QuantidadeClientes,
        ObservacaoClientes,
        Risco,
        RiscoExecucao,
        RiscoNaoImplementacao,
        InicioPrevisto,
        FimPrevisto,
        Deadline,
        DataAlternativa,
        PrecisaBackup,
        BackupResponsavel,
        BackupEm,
        ResponsavelTecnicoId,
        ExecutorIds ?? [],
        ValidadorIds ?? [],
        RecursosNecessarios,
        PassosExecucao ?? [],
        Comunicacoes ?? [],
        Documentacoes ?? [],
        GestorIds ?? []);
}
