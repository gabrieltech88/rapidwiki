namespace RapidWiki.Domain.Enums;

/// <summary>
/// Rascunho → Em validação (validadores dão De acordo) → Aprovada → Em execução → Validação da execução
/// (validadores comentam a execução) → Concluída. A emergencial vai do rascunho direto para a execução.
/// </summary>
public enum StatusGmud
{
    Rascunho,
    EmValidacao,
    Aprovada,
    EmExecucao,
    ValidacaoExecucao,
    Concluida,
    Cancelada
}

public enum PrioridadeGmud
{
    Baixa,
    Media,
    Alta,
    Critica
}

public enum TipoGmud
{
    Normal = 0,
    Emergencial = 1
}

public enum NivelRisco
{
    Baixo,
    Medio,
    Alto
}

public enum StatusPassoGmud
{
    Pendente,
    Feito,
    Pulado,
    Falhou
}

/// <summary>
/// Posição do validador sobre o plano, registrada antes da execução.
/// </summary>
public enum StatusValidacao
{
    Pendente,
    DeAcordo,
    NaoDeAcordo
}

/// <summary>
/// Comentário do validador sobre a execução, registrado depois que ela é encerrada.
/// </summary>
public enum StatusAvaliacao
{
    Pendente,
    SemRessalvas,
    ComRessalvas
}

public enum TipoOcorrencia
{
    Problema,
    ImpactoAcimaDoPrevisto,
    Outro
}

public enum CanalComunicacao
{
    Email,
    Telefone,
    WhatsApp,
    Chamado
}

public enum MomentoComunicacao
{
    Antes,
    Inicio,
    Fim,
    Rollback
}

public enum ResultadoGmud
{
    Sucesso,
    SucessoComRessalvas,
    Revertida
}

/// <summary>
/// Papel de quem executou a ação registrada no histórico.
/// </summary>
public enum PapelGmud
{
    Solicitante,
    Gerente,
    ResponsavelTecnico,
    Executor,
    Validador
}

public enum AcaoGmud
{
    Criada,
    Editada,
    Enviada,
    ValidacaoRegistrada,
    Aprovada,
    Devolvida,
    Cancelada,
    AlteradaAposAprovacao,
    ExecucaoIniciada,
    ExecucaoEncerrada,
    AvaliacaoRegistrada,
    Concluida,
    AtribuicoesAlteradas,
    DepartamentosImpactadosAlterados
}
