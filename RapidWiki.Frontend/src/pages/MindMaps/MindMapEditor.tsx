import { ContentVisibilityEditor } from "@/components/ContentVisibility/ContentVisibility";
import { ArrowLeft, GitBranch, Save, Send, Trash2, Undo2 } from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { Link, Navigate, useBlocker, useNavigate, useParams, useSearchParams } from "react-router";

import { MindMapParticipants } from "@/components/MindMap/MindMapPresence";
import { MindMapExport } from "@/components/MindMap/MindMapExport";
import { MindMapCanvas } from "@/components/MindMap/MindMapCanvas";
import { useAuth } from "@/hooks/useAuth";
import { useMindMapEditor } from "@/hooks/useMindMapEditor";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { getDepartments } from "@/services/departmentService";
import { getEditableMindMap } from "@/services/mindMapService";
import type { EditableMindMap } from "@/types/MindMap";

import { MindMapFields } from "./MindMapFields";
import { mindMapBack } from "./mindMapNavigation";
import styles from "./MindMaps.module.css";

export function MindMapEditor() {
    const { mindMapId } = useParams();
    const { can, hasRole } = useAuth();
    return mindMapId && (can("mapas-mentais.consultar-edicao") && (hasRole("Admin") || hasRole("Editor")))
        ? <EditorLoader key={mindMapId} id={mindMapId} />
        : <Navigate to="/departments" replace />;
}

function EditorLoader({ id }: { id: string }) {
    const [search] = useSearchParams();
    const load = useCallback((signal: AbortSignal) => getEditableMindMap(id, signal), [id]);
    const state = useMindMapQuery(load, "Não foi possível abrir o mapa para edição.");
    if (state.loading) return <p className={styles.state} role="status">Carregando mapa mental…</p>;

    if (!state.data) return (
        <div className={styles.state} role="alert">
            <p>{state.error}</p>
            <Link className={styles.button} to={mindMapBack(search)}>Voltar</Link>
            <button className={styles.button} onClick={state.retry}>Tentar novamente</button>
        </div>
    );

    return <EditorWorkspace initial={state.data} search={search} />;
}

function EditorWorkspace({ initial, search }: { initial: EditableMindMap; search: URLSearchParams }) {
    const { can } = useAuth();
    const navigate = useNavigate();
    const departments = useMindMapQuery(getDepartments, "Não foi possível carregar os departamentos.");
    const editor = useMindMapEditor(initial);
    const skipBlocker = useRef(false);
    const [textPending, setTextPending] = useState(false);
    const dialog = useRef<HTMLDialogElement>(null);
    const back = mindMapBack(search, initial.rascunho?.departamentosIds[0] ?? initial.publicado?.departamentosIds[0]);
    const { server, local, busy, dirty, stale, collaboration } = editor;
    const online = collaboration.state === "online";
    const feedback = collaboration.state === "reconnecting" ? "Reconectando"
        : collaboration.state === "offline" ? (dirty ? "Alterações não sincronizadas" : "Sem conexão")
        : collaboration.state === "connecting" ? "Conectando"
        : collaboration.state === "closed" ? "Sessão encerrada"
        : collaboration.state === "conflict" ? "Conflito de edição"
        : collaboration.sending ? "Salvando"
        : dirty || textPending ? "Alterações pendentes" : "Todas as alterações salvas";

    const hasPending = dirty || textPending || collaboration.unconfirmed;
    const blocker = useBlocker(() => !skipBlocker.current && (hasPending || busy));

    useEffect(() => {
        const element = dialog.current;
        if (blocker.state === "blocked" && element && !element.open) element.showModal();
        else if (blocker.state !== "blocked" && element?.open) element.close();
    }, [blocker.state]);

    useEffect(() => {
        if (!hasPending && !busy) return;
        function confirmUnload(event: BeforeUnloadEvent) {
            event.preventDefault();
            event.returnValue = "";
        }
        window.addEventListener("beforeunload", confirmUnload);
        return () => window.removeEventListener("beforeunload", confirmUnload);
    }, [hasPending, busy]);

    const document = local?.conteudo ?? server.publicado?.conteudo;
    const title = local?.titulo || server.publicado?.mapa.titulo || "Mapa mental";
    const status = local ? (server.versaoPublicada ? "Em revisão" : "Rascunho") : server.versaoPublicada ? "Publicado" : "Rascunho";
    const accessibleDepartments = departments.data;

    return (
        <div className={styles.editorPage}>
            <Link to={back} className={styles.back}><ArrowLeft size={16} /> Voltar</Link>
            <header className={styles.editorHeader}>
                <div className={styles.editorTitle}>
                    <h1>{title}</h1>
                    <div className={styles.editorMeta}>
                        <span className={styles.badge}>{status}</span>
                        {local && <span role="status">{feedback}</span>}
                        <MindMapParticipants participants={collaboration.participants} self={collaboration.self} />
                    </div>
                </div>
                <div className={styles.editorActions}>
                    {document && <MindMapExport key={server.rascunho?.revisaoId ?? "publicado"} id={server.id}
                        buttonClass={styles.button} disabled={busy}
                        source={local && server.rascunho
                            ? { revisaoId: server.rascunho.revisaoId,
                                confirm: () => online && !stale && !textPending ? collaboration.flush() : Promise.resolve(null) }
                            : { versao: server.versaoPublicada }} />}
                    {local && <>
                        <button type="button" className={styles.button}
                            disabled={busy || !dirty || stale || !online} onClick={() => void editor.save()}>
                            <Save size={16} /> Salvar rascunho
                        </button>
                        <button type="button" className={styles.primary} disabled={busy || stale || !online} onClick={() => void editor.save(true)}>
                            <Send size={16} /> Publicar
                        </button>
                    </>}
                    {!local && server.publicado && (
                        <button type="button" className={styles.primary} disabled={busy || stale} onClick={() => void editor.start()}>
                            <GitBranch size={16} /> Iniciar revisão
                        </button>
                    )}
                    {local && server.versaoPublicada > 0 && (
                        <button type="button" className={styles.danger} disabled={busy || stale || !online} onClick={() => {
                            if (window.confirm("Descartar esta revisão e suas alterações? A versão publicada será mantida.")) void editor.discard();
                        }}><Undo2 size={16} /> Descartar revisão</button>
                    )}
                    <button type="button" className={styles.danger} disabled={busy || stale || (local !== null && !online)} onClick={() => {
                        if (!window.confirm(`Excluir o mapa mental “${title}” e sua revisão?`)) return;
                        void editor.remove(() => {
                            skipBlocker.current = true;
                            navigate(back, { replace: true });
                        });
                    }}><Trash2 size={16} /> Excluir mapa</button>
                </div>
            </header>

            {can("mapas-mentais.atualizar-revisao") && <ContentVisibilityEditor kind="mapas-mentais" id={server.id} />}

            {busy && <p className={styles.editorMeta} role="status">Processando operação…</p>}
            {editor.error && <div className={styles.callout} role="alert">
                <p>{editor.error}</p>
                {stale && (
                    <button className={styles.button} disabled={busy} onClick={() => {
                        if (!dirty || window.confirm("Recarregar o mapa e descartar as alterações locais?")) void editor.reload();
                    }}>Recarregar versão do servidor</button>
                )}
            </div>}

            {local && <details className={styles.details}>
                <summary>Detalhes do mapa</summary>
                {departments.error && <div role="alert">
                    <p>{departments.error}</p>
                    <button className={styles.button} onClick={departments.retry}>Tentar novamente</button>
                </div>}
                {departments.loading && <p role="status">Carregando departamentos…</p>}
                {accessibleDepartments && (
                    <fieldset className={styles.formGroup} disabled={busy || !online}>
                        <MindMapFields value={local} departments={accessibleDepartments}
                            onChange={details => editor.setLocal(current => current ? {
                                ...current, titulo: details.titulo, descricao: details.descricao, departamentosIds: details.departamentosIds,
                            } : current)} />
                    </fieldset>
                )}
            </details>}

            {document && <MindMapCanvas key={local ? server.rascunho?.revisaoId : `publicado-${server.versaoPublicada}`}
                document={document} onTextPending={setTextPending} presence={local ? collaboration : undefined} editing={local && !busy && online ? {
                    change: editor.editDocument, endGroup: editor.endGroup,
                    undo: editor.undo, redo: editor.redo, canUndo: editor.canUndo, canRedo: editor.canRedo,
                } : undefined} />}

            <dialog ref={dialog} className={styles.dialog} aria-labelledby="mind-map-leave-title" onCancel={event => {
                event.preventDefault();
                if (blocker.state === "blocked") blocker.reset();
            }}>
                <h2 id="mind-map-leave-title">{busy ? "Operação em andamento" : "Alterações não salvas"}</h2>
                <p>{busy ? "Aguarde a operação terminar antes de sair." : "Se você sair agora, suas alterações locais serão perdidas."}</p>
                <div className={styles.editorActions}>
                    <button className={styles.primary} onClick={() => blocker.state === "blocked" && blocker.reset()}>Continuar aqui</button>
                    <button className={styles.button} disabled={busy}
                        onClick={() => blocker.state === "blocked" && blocker.proceed()}>Sair sem salvar</button>
                </div>
            </dialog>
        </div>
    );
}
