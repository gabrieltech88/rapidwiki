import { useEffect, useRef, useState } from "react";
import { useLocation, useNavigate } from "react-router";
import { getOperationError } from "@/api/operationError";
import { Button, Field, Textarea } from "@/design-system/Controls";
import { Badge, Callout } from "@/design-system/Feedback";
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
    const { state: navigationState } = useLocation();
    const submitting = useRef(false);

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
        if (submitting.current) return;
        submitting.current = true;
        setBusy(true);
        setError("");
        try {
            const result = await action();
            notify({ type: "success", message });
            if (!result) {
                navigate(`/procedures/${id}`, { state: navigationState });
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
            submitting.current = false;
            setBusy(false);
        }
    }

    if (state?.situacao === "SemRascunho" && state.versao === version) return null;

    const stale = state !== null && state.versao !== version;
    const locked = disabled || busy || stale;

    return <section className={styles.panel} aria-label="Aprovação do procedimento">
        <h2>Aprovação</h2>
        {error && <Callout tone="danger" role="alert" title={error} />}
        {(stale || error) && <Button type="button" disabled={disabled || busy} onClick={reload}>Recarregar revisão</Button>}
        {stale && <p role="status">A revisão mudou desde que esta página foi aberta.</p>}
        {!state && !error && <p role="status">Carregando aprovação…</p>}
        {state && !stale && <>
            <p role="status"><Badge tone={state.situacao === "Aprovada" ? "success" : state.situacao === "Reprovada" ? "danger" : "info"}>{labels[state.situacao]}</Badge></p>
            {state.somenteAdmin && <p>Revisão encaminhada para aprovação de um administrador.</p>}
            {state.parecer && <p className={styles.parecer}>{state.parecer}</p>}
            <ul className={styles.departments}>
                {state.departamentos.map(department => <li key={department.id}>
                    <span>{department.nome}</span>
                    <Badge tone={department.aprovado || department.aprovacaoAutomatica ? "success" : "warning"}>
                        {department.aprovacaoAutomatica ? "Aprovação automática" : department.aprovado ? "Aprovado" : "Pendente"}
                    </Badge>
                </li>)}
            </ul>
            {disabled && <Callout tone="info" title="Salve o rascunho para liberar as ações de aprovação." />}
            {busy && <p role="status">Registrando decisão…</p>}
            {rejecting && <Field label="Parecer de reprovação" required>
                {props => <Textarea {...props} value={opinion} maxLength={2000} rows={3}
                    onChange={event => setOpinion(event.target.value)} disabled={locked} />}
            </Field>}
            <div className={styles.actions}>
                {state.podeEnviar && <Button variant="primary" disabled={locked} onClick={() =>
                    void run(() => sendProcedureForApproval(id, version), "Revisão enviada para aprovação.")}>
                    {state.situacao === "Reprovada" ? "Reenviar para aprovação" : "Enviar para aprovação"}
                </Button>}
                {state.podeAutoaprovar && <Button variant="primary" disabled={locked} onClick={() =>
                    void run(() => sendProcedureForApproval(id, version, "Autoaprovar"), "Aprovação registrada.")}>
                    Aprovar minha revisão
                </Button>}
                {state.podeEncaminharAdmin && <Button disabled={locked} onClick={() =>
                    void run(() => sendProcedureForApproval(id, version, "Admin"), "Revisão enviada para um administrador.")}>
                    Encaminhar para um administrador
                </Button>}
                {state.podeDecidir && !rejecting && <>
                    <Button type="button" disabled={locked} onClick={() =>
                        void run(() => decideProcedureApproval(id, version, true), "Aprovação registrada.")}>
                        Aprovar departamentos pendentes
                    </Button>
                    <Button type="button" disabled={locked} onClick={() => setRejecting(true)}>Reprovar</Button>
                </>}
                {rejecting && <>
                    <Button variant="danger" disabled={locked || !opinion.trim()} onClick={() =>
                        void run(() => decideProcedureApproval(id, version, false, opinion.trim()), "Reprovação registrada.")}>
                        Confirmar reprovação
                    </Button>
                    <Button type="button" disabled={busy} onClick={() => setRejecting(false)}>Cancelar</Button>
                </>}
                {state.podePublicar && <Button variant="primary" disabled={locked || rejecting} onClick={() =>
                    void run(() => publishApprovedProcedure(id, version), "Procedimento publicado.")}>Publicar revisão</Button>}
            </div>
        </>}
    </section>;
}
