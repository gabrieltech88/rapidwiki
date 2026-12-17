import { InitialVisibility } from "@/components/ContentVisibility/ContentVisibility";
import { ArrowLeft, Plus } from "lucide-react";
import { useRef, useState, type FormEvent } from "react";
import { Link, Navigate, useNavigate, useSearchParams } from "react-router";

import { getOperationError } from "@/api/operationError";
import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { createMindMapDocument } from "@/lib/mind-map-document";
import { getDepartments } from "@/services/departmentService";
import { createMindMap } from "@/services/mindMapService";
import type { Department } from "@/types/Department";
import type { MindMapDetails } from "@/types/MindMap";

import { MindMapFields } from "./MindMapFields";
import { mindMapBack, mindMapOrigin } from "./mindMapNavigation";
import styles from "./MindMaps.module.css";

export function MindMapCreate() {
    const { can, hasRole } = useAuth();
    const [search] = useSearchParams();
    const canEdit = can("mapas-mentais.criar") && (hasRole("Admin") || hasRole("Editor"));
    return canEdit ? <CreatePage key={search.toString()} search={search} /> : <Navigate to="/departments" replace />;
}

function CreatePage({ search }: { search: URLSearchParams }) {
    const navigate = useNavigate();
    const notify = useToast();
    const { data, error, loading, retry } = useMindMapQuery(getDepartments, "Não foi possível carregar os departamentos.");
    const origin = search.get("department");
    const back = mindMapBack(search);

    return (
        <div className={styles.formPage}>
            <Link to={back} className={styles.back}><ArrowLeft size={17} /> Voltar</Link>
            <header className={styles.header}>
                <div><h1>Novo mapa mental</h1><p>Crie um rascunho para começar a organizar o conteúdo.</p></div>
            </header>
            {loading && <p role="status" className={styles.state}>Carregando departamentos…</p>}
            {error && <div className={styles.state} role="alert"><p>{error}</p><button className={styles.button} onClick={retry}>Tentar novamente</button></div>}
            {data && <CreateForm departments={data} origin={origin} onCreated={id => {
                notify({ type: "success", message: "Rascunho criado com sucesso." });
                navigate(`/mind-maps/${id}/edit${mindMapOrigin(origin, search.get("from") === "drafts")}`, { replace: true });
            }} />}
        </div>
    );
}

function CreateForm({ departments, origin, onCreated }: {
    departments: Department[];
    origin: string | null;
    onCreated: (id: string) => void;
}) {
    const notify = useToast();
    const submitting = useRef(false);
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");
    const [nivelMinimo, setNivelMinimo] = useState(0);
    const [blank, setBlank] = useState(false);
    const [details, setDetails] = useState<MindMapDetails>(() => ({
        titulo: "", descricao: "", departamentosIds: origin && departments.some(department => department.id === origin) ? [origin] : [],
    }));

    async function submit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (submitting.current) return;
        const title = details.titulo.trim();
        if (!title || !details.departamentosIds.length) {
            setError("Informe o título e selecione pelo menos um departamento.");
            return;
        }

        submitting.current = true;
        setBusy(true);
        setError("");
        try {
            const result = await createMindMap({ ...details, nivelMinimo, titulo: title, conteudo: createMindMapDocument(title, blank) });
            onCreated(result.id);
        } catch (error) {
            const message = getOperationError(error, "Não foi possível criar o mapa mental.");
            if (message) {
                setError(message);
                notify({ type: "error", message });
            }
        } finally {
            submitting.current = false;
            setBusy(false);
        }
    }

    return (
        <form className={styles.form} onSubmit={submit}>
            <fieldset className={styles.formGroup} disabled={busy}>
                <MindMapFields value={details} departments={departments} onChange={setDetails} />
                <InitialVisibility value={nivelMinimo} onChange={setNivelMinimo} />
                <label className={styles.canvasChoice}>
                    <input type="checkbox" checked={blank} onChange={event => setBlank(event.target.checked)} />
                    Começar com canvas em branco
                </label>
                {error && <p role="alert" className={styles.error}>{error}</p>}
                <button className={styles.primary} type="submit">
                    <Plus size={16} /> {busy ? "Criando rascunho…" : "Criar rascunho"}
                </button>
            </fieldset>
        </form>
    );
}
