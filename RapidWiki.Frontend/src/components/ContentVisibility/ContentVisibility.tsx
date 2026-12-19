import { useEffect, useState } from "react";
import { getOperationError } from "@/api/operationError";
import { useToast } from "@/contexts/ToastContext";
import { Button, Field } from "@/design-system/Controls";
import { Select } from "@/design-system/Selectors";
import { Callout } from "@/design-system/Feedback";
import { useAuth } from "@/hooks/useAuth";
import { getContentVisibility, saveContentVisibility, type ContentKind } from "@/services/contentVisibilityService";
import styles from "./ContentVisibility.module.css";

const labels = ["Leitor e superiores", "Editor e superiores", "Gestor e Admin", "Admin"];

export function InitialVisibility({ value, onChange, disabled }: {
    value: number;
    onChange: (value: number) => void;
    disabled?: boolean;
}) {
    const { user } = useAuth();
    const max = ["leitor", "editor", "gestor", "admin"].indexOf(user?.nivel ?? "");
    return max > 0 && <VisibilityField value={value} max={max} onChange={onChange} disabled={disabled} />;
}

function VisibilityField({ value, max, onChange, disabled }: {
    value: number;
    max: number;
    onChange: (value: number) => void;
    disabled?: boolean;
}) {
    return <Field label="Nível mínimo de visualização">
        {props => <Select {...props} value={value} disabled={disabled} onValueChange={choice => onChange(Number(choice))}
            options={labels.slice(0, max + 1).map((label, index) => ({ value: index, label }))} />}
    </Field>;
}

export function ContentVisibilityEditor({ kind, id }: { kind: ContentKind; id: string }) {
    const [open, setOpen] = useState(false);
    return <details className={styles.details} onToggle={event => setOpen(event.currentTarget.open)}>
        <summary>Visibilidade</summary>
        {open && <VisibilitySettings key={id} kind={kind} id={id} />}
    </details>;
}

function VisibilitySettings({ kind, id }: { kind: ContentKind; id: string }) {
    const notify = useToast();
    const [config, setConfig] = useState<Awaited<ReturnType<typeof getContentVisibility>> | null>(null);
    const [value, setValue] = useState(0);
    const [error, setError] = useState("");
    const [saving, setSaving] = useState(false);

    useEffect(() => {
        const controller = new AbortController();
        getContentVisibility(kind, id, controller.signal).then(current => {
            if (controller.signal.aborted) return;
            setConfig(current);
            setValue(current.nivelMinimo);
        }).catch(failure => {
            if (!controller.signal.aborted) {
                setError(getOperationError(failure, "Visibilidade indisponível para este conteúdo.") ?? "");
            }
        });
        return () => controller.abort();
    }, [kind, id]);

    async function save() {
        setSaving(true);
        try {
            const current = await saveContentVisibility(kind, id, value);
            setConfig(current);
            setValue(current.nivelMinimo);
            notify({ type: "success", message: "Visibilidade atualizada." });
        } catch (failure) {
            const message = getOperationError(failure, "Não foi possível atualizar a visibilidade.");
            if (message) notify({ type: "error", message });
        } finally {
            setSaving(false);
        }
    }

    if (error) return <Callout tone="danger" role="alert" title={error} />;
    if (!config) return <p role="status">Carregando visibilidade…</p>;
    if (!config.podeAlterar) return <p>{labels[config.nivelMinimo]}. A alteração requer um nível superior.</p>;

    return <div className={styles.settings}>
        <VisibilityField value={value} max={config.nivelMaximo} onChange={setValue} disabled={saving} />
        <Button loading={saving} disabled={value === config.nivelMinimo && !saving} onClick={() => void save()}>
            {saving ? "Aplicando…" : "Aplicar visibilidade"}
        </Button>
        <small>{kind === "arquivos"
            ? "A alteração vale imediatamente para a listagem e o download."
            : "A alteração vale imediatamente para a publicação e os rascunhos."}</small>
    </div>;
}
