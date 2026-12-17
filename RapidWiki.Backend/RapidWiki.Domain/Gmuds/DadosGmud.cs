using RapidWiki.Domain.Enums;

namespace RapidWiki.Domain.Gmuds;

/// <summary>
/// Dados editáveis de uma GMUD. A ordem das listas de passos, comunicações e documentações é a ordem de exibição.
/// </summary>
public sealed record DadosGmud(
    string Titulo,
    TipoGmud Tipo,
    PrioridadeGmud Prioridade,
    string OQueSeraFeito,
    string Justificativa,
    IReadOnlyList<string> ProtocolosIxc,
    IReadOnlyList<string> AmbientesAfetados,
    bool HaveraIndisponibilidade,
    int? DuracaoIndisponibilidadeMinutos,
    bool ImpactaClientes,
    int? QuantidadeClientes,
    string? ObservacaoClientes,
    NivelRisco Risco,
    string? RiscoExecucao,
    string? RiscoNaoImplementacao,
    DateTime? InicioPrevisto,
    DateTime? FimPrevisto,
    DateTime? Deadline,
    DateTime? DataAlternativa,
    bool PrecisaBackup,
    string? BackupResponsavel,
    DateTime? BackupEm,
    Guid? ResponsavelTecnicoId,
    IReadOnlyList<Guid> ExecutorIds,
    IReadOnlyList<Guid> ValidadorIds,
    string? RecursosNecessarios,
    IReadOnlyList<DadosPasso> PassosExecucao,
    IReadOnlyList<DadosComunicacao> Comunicacoes,
    IReadOnlyList<string>? Documentacoes = null,
    IReadOnlyList<Guid>? GestorIds = null);

public sealed record DadosPasso(
    string? Descricao,
    string? Responsavel,
    Guid? ResponsavelUsuarioId = null);

/// <summary>
/// Parte a comunicar. <paramref name="UsuarioId"/> liga a comunicação a um usuário da wiki; o contato é guardado como texto.
/// </summary>
public sealed record DadosComunicacao(
    string? Parte,
    string? Contato,
    CanalComunicacao? Canal,
    MomentoComunicacao? Momento,
    Guid? UsuarioId = null);
