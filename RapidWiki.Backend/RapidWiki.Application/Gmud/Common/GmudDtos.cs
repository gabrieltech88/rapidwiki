using RapidWiki.Application.Common.Dto;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Gmuds;

namespace RapidWiki.Application.Gmuds;

public record GmudListItemDto
{
    required public Guid Id { get; init; }
    public string? Codigo { get; init; }
    required public string Titulo { get; init; }
    required public TipoGmud Tipo { get; init; }
    public string TipoNome { get; init; } = string.Empty;
    required public PrioridadeGmud Prioridade { get; init; }
    required public StatusGmud Status { get; init; }
    required public NivelRisco Risco { get; init; }
    public DateTime? InicioPrevisto { get; init; }
    public DateTime? FimPrevisto { get; init; }
    required public bool ImpactaClientes { get; init; }
    public int? QuantidadeClientes { get; init; }
    required public bool AprovacaoPendente { get; init; }
    required public UsuarioResumoDto Solicitante { get; init; }
    public UsuarioResumoDto? ResponsavelTecnico { get; init; }
    required public IReadOnlyList<string> AmbientesAfetados { get; init; }
    required public int QuantidadeOcorrencias { get; init; }
    required public DateTime AtualizadoEm { get; init; }
}

public record GmudDetalheDto
{
    public string TipoNome { get; init; } = string.Empty;
    public IReadOnlyList<GmudDepartamentoDto> DepartamentosImpactados { get; init; } = [];
    required public Guid Id { get; init; }
    public string? Codigo { get; init; }
    required public string Titulo { get; init; }
    required public TipoGmud Tipo { get; init; }
    required public PrioridadeGmud Prioridade { get; init; }
    required public StatusGmud Status { get; init; }
    required public UsuarioResumoDto Solicitante { get; init; }

    required public string OQueSeraFeito { get; init; }
    required public string Justificativa { get; init; }
    required public IReadOnlyList<string> ProtocolosIxc { get; init; }
    required public IReadOnlyList<string> AmbientesAfetados { get; init; }
    public IReadOnlyList<GmudEnvironmentDto> AmbientesSelecionados { get; init; } = [];
    public Guid? ImpactoOpcaoId { get; init; }
    public string? ImpactoOpcaoNome { get; init; }
    required public IReadOnlyList<string> Documentacoes { get; init; }

    required public bool HaveraIndisponibilidade { get; init; }
    public int? DuracaoIndisponibilidadeMinutos { get; init; }
    required public bool ImpactaClientes { get; init; }
    public int? QuantidadeClientes { get; init; }
    required public string ObservacaoClientes { get; init; }

    required public NivelRisco Risco { get; init; }
    required public string RiscoExecucao { get; init; }
    required public string RiscoNaoImplementacao { get; init; }

    public DateTime? InicioPrevisto { get; init; }
    public DateTime? FimPrevisto { get; init; }
    public DateTime? Deadline { get; init; }
    public DateTime? DataAlternativa { get; init; }

    required public bool PrecisaBackup { get; init; }
    required public string BackupResponsavel { get; init; }
    public DateTime? BackupEm { get; init; }

    public UsuarioResumoDto? ResponsavelTecnico { get; init; }
    required public IReadOnlyList<UsuarioResumoDto> Executores { get; init; }
    required public IReadOnlyList<UsuarioResumoDto> GestoresEnvolvidos { get; init; }
    required public string RecursosNecessarios { get; init; }

    public UsuarioResumoDto? Aprovador { get; init; }
    public DateTime? AprovadoEm { get; init; }
    public string? ParecerAprovacao { get; init; }
    required public bool AprovacaoPendente { get; init; }

    public DateTime? InicioReal { get; init; }
    public DateTime? FimReal { get; init; }
    public ResultadoGmud? Resultado { get; init; }
    required public string ObservacoesEncerramento { get; init; }
    public DateTime? ConcluidaEm { get; init; }
    public DateTime? OcorrenciasAte { get; init; }

    public GmudReferenciaDto? GmudOrigem { get; init; }
    required public IReadOnlyList<GmudReferenciaDto> Correcoes { get; init; }

    required public DateTime CriadoEm { get; init; }
    required public DateTime AtualizadoEm { get; init; }

    required public IReadOnlyList<GmudValidadorDto> Validadores { get; init; }
    required public IReadOnlyList<GmudPassoDto> PassosExecucao { get; init; }
    required public IReadOnlyList<GmudComunicacaoDto> Comunicacoes { get; init; }
    required public IReadOnlyList<GmudHistoricoDto> Historico { get; init; }
    required public IReadOnlyList<GmudOcorrenciaDto> Ocorrencias { get; init; }

    required public IReadOnlyList<GmudRegraDto> RegrasEnvio { get; init; }
    required public IReadOnlyList<GmudRegraDto> RegrasValidacao { get; init; }
    required public IReadOnlyList<GmudRegraDto> RegrasEncerramento { get; init; }
    required public IReadOnlyList<GmudRegraDto> RegrasConclusao { get; init; }
    required public GmudAcoes Acoes { get; init; }
}

public record GmudValidadorDto(
    Guid Id,
    UsuarioResumoDto Usuario,
    StatusValidacao StatusValidacao,
    string? ObservacaoValidacao,
    DateTime? ValidadoEm,
    StatusAvaliacao StatusAvaliacao,
    string? ComentarioAvaliacao,
    DateTime? AvaliadoEm);

public record GmudPassoDto(
    Guid Id,
    int Ordem,
    string Descricao,
    string Responsavel,
    Guid? ResponsavelUsuarioId,
    UsuarioResumoDto? ResponsavelUsuario,
    StatusPassoGmud Status,
    DateTime? ExecutadoEm,
    UsuarioResumoDto? ExecutadoPor);

public record GmudComunicacaoDto(
    Guid Id,
    int Ordem,
    string Parte,
    string Contato,
    CanalComunicacao? Canal,
    MomentoComunicacao? Momento,
    Guid? UsuarioId,
    bool Enviada,
    DateTime? EnviadaEm,
    UsuarioResumoDto? EnviadaPor);

public record GmudHistoricoDto(
    Guid Id,
    AcaoGmud Acao,
    PapelGmud Papel,
    StatusGmud? StatusAnterior,
    StatusGmud StatusNovo,
    string? Comentario,
    DateTime Data,
    UsuarioResumoDto Usuario);

/// <param name="Gestor">Tem permissão efetiva para validar GMUDs.</param>
/// <param name="NivelGestor">Possui uma role de nível Gestor e pode acompanhar uma GMUD sem receber direitos operacionais.</param>
/// <summary>
/// Usuário ativo oferecido no formulário. E-mail e telefone preenchem o contato da comunicação.
/// </summary>
public record UsuarioGmudDto(Guid Id, string Nome, bool Gestor, string Email, string? Telefone, bool NivelGestor);

public record GmudReferenciaDto(Guid Id, string? Codigo, string Titulo, StatusGmud Status);

public record GmudOcorrenciaDto(
    Guid Id,
    TipoOcorrencia Tipo,
    string Descricao,
    DepartamentoDto? Departamento,
    UsuarioResumoDto RegistradaPor,
    DateTime RegistradaEm);

/// <summary>
/// Resultado de regra com enums como texto, inclusive na resposta 422 do handler de exceções.
/// </summary>
public record GmudRegraDto(string Codigo, string Etapa, string Descricao, string Situacao, string? Mensagem)
{
    public static GmudRegraDto De(RegraResultado regra) =>
        new(regra.Codigo, regra.Etapa.ToString(), regra.Descricao, regra.Situacao.ToString(), regra.Mensagem);
}
