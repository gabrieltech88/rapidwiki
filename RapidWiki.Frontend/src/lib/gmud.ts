import type {
    AcaoGmud,
    CanalComunicacao,
    MomentoComunicacao,
    NivelRisco,
    PapelGmud,
    PrioridadeGmud,
    ResultadoGmud,
    StatusAvaliacao,
    StatusGmud,
    StatusPassoGmud,
    StatusValidacao,
    TipoGmud,
    TipoOcorrencia,
} from "@/types/Gmud";

export const STATUS_GMUD: Record<StatusGmud, string> = {
    Rascunho: "Rascunho",
    EmValidacao: "Em validação",
    Aprovada: "Aprovada",
    EmExecucao: "Em execução",
    ValidacaoExecucao: "Validação da execução",
    Concluida: "Concluída",
    Cancelada: "Cancelada",
};

export const TIPO_GMUD: Record<TipoGmud, string> = {
    Normal: "Normal",
    Emergencial: "Emergencial",
};

export const PRIORIDADE: Record<PrioridadeGmud, string> = {
    Baixa: "Baixa",
    Media: "Média",
    Alta: "Alta",
    Critica: "Crítica",
};

export const RISCO: Record<NivelRisco, string> = {
    Baixo: "Baixo",
    Medio: "Médio",
    Alto: "Alto",
};

export const STATUS_PASSO: Record<StatusPassoGmud, string> = {
    Pendente: "Pendente",
    Feito: "Feito",
    Pulado: "Pulado",
    Falhou: "Falhou",
};

export const STATUS_VALIDACAO: Record<StatusValidacao, string> = {
    Pendente: "Aguardando OK",
    DeAcordo: "De acordo",
    NaoDeAcordo: "Não de acordo",
};

export const STATUS_AVALIACAO: Record<StatusAvaliacao, string> = {
    Pendente: "Aguardando comentário",
    SemRessalvas: "Sem ressalvas",
    ComRessalvas: "Com ressalvas",
};

export const TIPO_OCORRENCIA: Record<TipoOcorrencia, string> = {
    Problema: "Problema",
    ImpactoAcimaDoPrevisto: "Impacto acima do previsto",
    Outro: "Outro",
};

export const CANAL: Record<CanalComunicacao, string> = {
    Email: "E-mail",
    Telefone: "Telefone",
    WhatsApp: "WhatsApp",
    Chamado: "Chamado",
};

export const MOMENTO: Record<MomentoComunicacao, string> = {
    Antes: "Antes",
    Inicio: "Início",
    Fim: "Fim",
    Rollback: "Rollback",
};

export const RESULTADO: Record<ResultadoGmud, string> = {
    Sucesso: "Sucesso",
    SucessoComRessalvas: "Sucesso com ressalvas",
    Revertida: "Revertida",
};

export const PAPEL: Record<PapelGmud, string> = {
    Solicitante: "Solicitante",
    Gerente: "Gerente",
    ResponsavelTecnico: "Responsável técnico",
    Executor: "Executor",
    Validador: "Validador",
};

export const ACAO: Record<AcaoGmud, string> = {
    DepartamentosImpactadosAlterados: "Departamentos impactados alterados",
    Criada: "Criou a GMUD",
    Editada: "Editou",
    Enviada: "Enviou para validação",
    ValidacaoRegistrada: "Registrou a validação",
    Aprovada: "Aprovou",
    Devolvida: "Devolveu para ajuste",
    Cancelada: "Cancelou",
    AlteradaAposAprovacao: "Alterou após a aprovação",
    ExecucaoIniciada: "Iniciou a execução",
    ExecucaoEncerrada: "Encerrou a execução",
    AvaliacaoRegistrada: "Comentou a execução",
    Concluida: "Concluiu",
    AtribuicoesAlteradas: "Alterou as atribuições",
};

/** Duração em horas e minutos, como 1h30 ou 0h30. */
export function formatarDuracao(minutos: number | null): string {
    if (minutos === null) {
        return "?";
    }

    const resto = minutos % 60;
    return `${Math.floor(minutos / 60)}h${resto ? String(resto).padStart(2, "0") : ""}`;
}

export function opcoes<T extends string>(rotulos: Record<T, string>): { value: T; label: string }[] {
    return (Object.keys(rotulos) as T[]).map((value) => ({ value, label: rotulos[value] }));
}

/** Data e hora no fuso do navegador, como 20/12/2026 23:00. */
export function formatarDataHora(iso: string | null | undefined): string {
    if (!iso) {
        return "—";
    }

    const data = new Date(iso);

    if (Number.isNaN(data.getTime())) {
        return iso;
    }

    return data.toLocaleString("pt-BR", {
        day: "2-digit",
        month: "2-digit",
        year: "numeric",
        hour: "2-digit",
        minute: "2-digit",
    });
}

/** Converte ISO UTC para o valor de um input datetime-local no fuso do navegador. */
export function paraInputLocal(iso: string | null | undefined): string {
    if (!iso) {
        return "";
    }

    const data = new Date(iso);

    if (Number.isNaN(data.getTime())) {
        return "";
    }

    const local = new Date(data.getTime() - data.getTimezoneOffset() * 60_000);
    return local.toISOString().slice(0, 16);
}

/** Converte o valor de um input datetime-local (horário local) para ISO UTC. */
export function deInputLocal(valor: string): string | null {
    if (!valor) {
        return null;
    }

    const data = new Date(valor);
    return Number.isNaN(data.getTime()) ? null : data.toISOString();
}

/** Converte uma data (AAAA-MM-DD) no início ou no fim do dia local para ISO UTC. */
export function diaParaIso(dia: string, fimDoDia: boolean): string | undefined {
    if (!dia) {
        return undefined;
    }

    const data = new Date(`${dia}T${fimDoDia ? "23:59:59" : "00:00:00"}`);
    return Number.isNaN(data.getTime()) ? undefined : data.toISOString();
}

export function codigoOuRascunho(codigo: string | null): string {
    return codigo ?? "Sem código";
}
