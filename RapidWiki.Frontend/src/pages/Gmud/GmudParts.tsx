import { Badge } from "@/design-system/Feedback";
import { AlertTriangle, CheckCircle2, CircleSlash, LoaderCircle, XCircle } from "lucide-react";

import { PRIORIDADE, RISCO, STATUS_GMUD } from "@/lib/gmud";
import type { GmudRegra, NivelRisco, PrioridadeGmud, StatusGmud, TipoGmud } from "@/types/Gmud";

import styles from "./Gmud.module.css";

const TOM_STATUS: Record<StatusGmud, NonNullable<Parameters<typeof Badge>[0]["tone"]>> = {
    Rascunho: "neutral",
    EmValidacao: "warning",
    Aprovada: "info",
    EmExecucao: "info",
    ValidacaoExecucao: "warning",
    Concluida: "success",
    Cancelada: "neutral",
};

const TOM_RISCO: Record<NivelRisco, NonNullable<Parameters<typeof Badge>[0]["tone"]>> = {
    Baixo: "neutral",
    Medio: "warning",
    Alto: "danger",
};

const TOM_PRIORIDADE: Record<PrioridadeGmud, NonNullable<Parameters<typeof Badge>[0]["tone"]>> = {
    Baixa: "neutral",
    Media: "neutral",
    Alta: "warning",
    Critica: "danger",
};

export function StatusBadge({ status }: { status: StatusGmud }) {
    return <Badge tone={TOM_STATUS[status]}>{STATUS_GMUD[status]}</Badge>;
}

export function GmudBadges({ status, tipo, tipoNome, prioridade, risco, aprovacaoPendente }: {
    status: StatusGmud;
    tipo: TipoGmud;
    tipoNome: string;
    prioridade: PrioridadeGmud;
    risco: NivelRisco;
    aprovacaoPendente: boolean;
}) {
    return (
        <span className={styles.badges}>
            <StatusBadge status={status} />
            <Badge tone={tipo === "Emergencial" ? "danger" : "neutral"}>{tipoNome || tipo}</Badge>
            {aprovacaoPendente && <Badge tone={"warning"}>Aguardando gerente</Badge>}
            <Badge tone={TOM_PRIORIDADE[prioridade]}>Prioridade {PRIORIDADE[prioridade].toLowerCase()}</Badge>
            <Badge tone={TOM_RISCO[risco]}>Risco {RISCO[risco].toLowerCase()}</Badge>
        </span>
    );
}

export function Carregando() {
    return (
        <div className={styles.loading} role="status" >
            <LoaderCircle size={22} className={styles.spin} aria-hidden="true" /> Carregando…
        </div>
    );
}

function IconeRegra({ situacao }: { situacao: GmudRegra["situacao"] }) {
    switch (situacao) {
        case "Ok":
            return <CheckCircle2 size={16} className={styles.iconOk} aria-label="Atendida" />;
        case "Erro":
            return <XCircle size={16} className={styles.iconErro} aria-label="Pendente" />;
        case "Alerta":
            return <AlertTriangle size={16} className={styles.iconAlerta} aria-label="Alerta" />;
        default:
            return <CircleSlash size={16} className={styles.iconNa} aria-label="Não se aplica" />;
    }
}

/** Lista de regras avaliadas pela API, com o que falta corrigir. */
export function RegrasLista({ regras }: { regras: GmudRegra[] }) {
    return (
        <ul className={styles.rules}>
            {regras.map((regra) => (
                <li key={regra.codigo} className={styles.rule}>
                    <IconeRegra situacao={regra.situacao} />
                    <span className={styles.ruleCode}>{regra.codigo}</span>
                    <span className={styles.ruleText}>
                        <strong>{regra.descricao}</strong>
                        {regra.mensagem && regra.situacao !== "Ok" && <span>{regra.mensagem}</span>}
                    </span>
                </li>
            ))}
        </ul>
    );
}
