import { useEffect, useState } from "react";
import { useNavigate } from "react-router";
import { getOperationError } from "@/api/operationError";
import { useToast } from "@/contexts/ToastContext";
import {
    decideProcedureApproval, getProcedureApproval, publishApprovedProcedure, sendProcedureForApproval,
    type ProcedureApprovalState,
} from "@/services/procedureApprovalService";
import styles from "./ProcedureApproval.module.css";

const labels: Record<ProcedureApprovalState["situacao"], string> = {
    SemRascunho: "Sem revisão pendente",
    Rascunho: "Rascunho",
    EmAprovacao: "Em aprovação",
    Aprovada: "Aprovada",
    Reprovada: "Reprovada",
};

export function ProcedureApproval({ id, version, disabled, onVersion, reload }: {
    id: string;
    version: number;
    disabled: boolean;
    onVersion: (version: number) => void;
    reload: () => void;
}) {
    const [state, setState] = useState<ProcedureApprovalState | null>(null);
    const [error, setError] = useState("");
    const [busy, setBusy] = useState(false);
    const [rejecting, setRejecting] = useState(false);
    const [opinion, setOpinion] = useState("");
    const notify = useToast();
    const navigate = useNavigate();

    useEffect(() => {
        const controller = new AbortController();
        getProcedureApproval(id, controller.signal).then(current => {
            if (!controller.signal.aborted) setState(current);
        }).catch(failure => {
            if (!controller.signal.aborted)
                setError(getOperationError(failure, "Não foi possível consultar a aprovação.") ?? "");
        });
        return () => controller.abort();
    }, [id]);

    async function run(action: () => Promise<ProcedureApprovalState | void>, message: string) {
        setBusy(true);
        setError("");
        try {
            const result = await action();
            notify({ type: "success", message });
            if (!result) {
                navigate(`/procedures/${id}`);
                return;
            }
            setState(result);
            onVersion(result.versao);
            setRejecting(false);
            setOpinion("");
        } catch (failure) {
            const message = getOperationError(failure, "Não foi possível concluir a operação.");
            if (message) {
                setError(message);
                notify({ type: "error", message });
            }
        } finally {
            setBusy(false);
        }
    }

    if (state?.situacao === "SemRascunho" && state.versao === version) return null;

    const stale = state !== null && state.versao !== version;
    const locked = disabled || busy || stale;

    return <section className={styles.panel} aria-label="Aprovação do procedimento">
        <h2>Aprovação</h2>
        {error && <p role="alert">{error}</p>}
        {(stale || error) && <button type="button" disabled={disabled || busy} onClick={reload}>Recarregar revisão</button>}
        {stale && <p role="status">A revisão mudou desde que esta página foi aberta.</p>}
        {!state && !error && <p role="status">Carregando aprovação…</p>}
        {state && !stale && <>
            <p role="status">{labels[state.situacao]}</p>
            {state.parecer && <p className={styles.parecer}>{state.parecer}</p>}
            <ul className={styles.departments}>
                {state.departamentos.map(department => <li key={department.id}>
                    <span>{department.nome}</span>
                    <strong>{department.aprovacaoAutomatica ? "Aprovação automática" : department.aprovado ? "Aprovado" : "Pendente"}</strong>
                </li>)}
            </ul>
            {disabled && <p>Salve o rascunho para usar as ações de aprovação.</p>}
            {rejecting && <label className={styles.opinion}>Parecer
                <textarea value={opinion} maxLength={2000} rows={3}
                    onChange={event => setOpinion(event.target.value)} disabled={locked} />
            </label>}
            <div className={styles.actions}>
                {state.podeEnviar && <button type="button" disabled={locked} onClick={() =>
                    void run(() => sendProcedureForApproval(id, version), "Revisão enviada para aprovação.")}>
                    {state.situacao === "Reprovada" ? "Reenviar para aprovação" : "Enviar para aprovação"}
                </button>}
                {state.podeDecidir && !rejecting && <>
                    <button type="button" disabled={locked} onClick={() =>
                        void run(() => decideProcedureApproval(id, version, true), "Aprovação registrada.")}>
                        Aprovar meus departamentos
                    </button>
                    <button type="button" disabled={locked} onClick={() => setRejecting(true)}>Reprovar</button>
                </>}
                {rejecting && <>
                    <button type="button" disabled={locked || !opinion.trim()} onClick={() =>
                        void run(() => decideProcedureApproval(id, version, false, opinion.trim()), "Reprovação registrada.")}>
                        Confirmar reprovação
                    </button>
                    <button type="button" disabled={busy} onClick={() => setRejecting(false)}>Cancelar</button>
                </>}
                {state.podePublicar && <button type="button" disabled={locked || rejecting} onClick={() =>
                    void run(() => publishApprovedProcedure(id, version), "Procedimento publicado.")}>Publicar revisão</button>}
            </div>
        </>}
    </section>;
}
