import { isActivityTabChange } from "@/routes/activityNavigation";
import { ContentActivities, ContentSectionNav } from "@/components/ContentActivities/ContentActivities";
import { ContentVisibilityEditor } from "@/components/ContentVisibility/ContentVisibility";
import { ArrowLeft, GitBranch, Save, Send, Trash2, Undo2 } from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { Navigate, useBlocker, useNavigate, useParams, useSearchParams } from "react-router";

import { MindMapParticipants } from "@/components/MindMap/MindMapPresence";
import { MindMapExport } from "@/components/MindMap/MindMapExport";
import { MindMapCanvas } from "@/components/MindMap/MindMapCanvas";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink } from "@/design-system/Controls";
import { ConfirmDialog } from "@/design-system/Overlays";
import { Badge, Callout } from "@/design-system/Feedback";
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
    const { theme } = useTheme();
    const [search] = useSearchParams();
    const load = useCallback((signal: AbortSignal) => getEditableMindMap(id, signal), [id]);
    const state = useMindMapQuery(load, "Não foi possível abrir o mapa para edição.");
    if (state.loading) return <p className={styles.state} data-rw-theme={theme} role="status">Carregando mapa mental…</p>;

    if (!state.data) return (
        <div className={styles.state} data-rw-theme={theme} role="alert">
            <p>{state.error}</p>
            <ButtonLink to={mindMapBack(search)}>Voltar</ButtonLink>
            <Button onClick={state.retry}>Tentar novamente</Button>
        </div>
    );

    return <EditorWorkspace initial={state.data} search={search} />;
}

function EditorWorkspace({ initial, search }: { initial: EditableMindMap; search: URLSearchParams }) {
    const { theme } = useTheme();
    const [container, setContainer] = useState<HTMLDivElement | null>(null);
    const { can } = useAuth();
    const navigate = useNavigate();
    const departments = useMindMapQuery(getDepartments, "Não foi possível carregar os departamentos.");
    const [textPending, setTextPending] = useState(false);
    const editor = useMindMapEditor(initial, textPending);
    const skipBlocker = useRef(false);
    const dialog = useRef<HTMLDialogElement>(null);
    const back = mindMapBack(search, initial.rascunho?.departamentosIds[0] ?? initial.publicado?.departamentosIds[0]);
    const { server, local, busy, dirty, localPending, stale, canPublish, collaboration } = editor;
    const online = collaboration.state === "online";
    const feedback = collaboration.state === "reconnecting" ? "Reconectando"
        : collaboration.state === "offline" ? (localPending ? "Alterações não sincronizadas" : "Sem conexão")
        : collaboration.state === "connecting" ? "Conectando"
        : collaboration.state === "closed" ? "Sessão encerrada"
        : collaboration.state === "conflict" ? "Conflito de edição"
        : stale ? "Revisão desatualizada"
        : collaboration.sending ? "Salvando"
        : localPending ? "Alterações pendentes" : collaboration.publicationWait ?? "Todas as alterações salvas";

    const publicationDescription = canPublish ? "A revisão ficará disponível para quem tem acesso ao mapa."
        : `Publicação indisponível no momento. ${stale ? "Confira a versão do servidor" : feedback}.`;
    const blocker = useBlocker(({ currentLocation, nextLocation }) =>
        !skipBlocker.current && (localPending || busy) && !isActivityTabChange(currentLocation, nextLocation));

    useEffect(() => {
        const element = dialog.current;
        if (blocker.state === "blocked" && element && !element.open) element.showModal();
        else if (blocker.state !== "blocked" && element?.open) element.close();
    }, [blocker.state]);

    useEffect(() => {
        if (!localPending && !busy) return;
        function confirmUnload(event: BeforeUnloadEvent) {
            event.preventDefault();
            event.returnValue = "";
        }
        window.addEventListener("beforeunload", confirmUnload);
        return () => window.removeEventListener("beforeunload", confirmUnload);
    }, [localPending, busy]);

    const document = local?.conteudo ?? server.publicado?.conteudo;
    const title = local?.titulo || server.publicado?.mapa.titulo || "Mapa mental";
    const status = local ? (server.versaoPublicada ? "Em revisão" : "Rascunho") : server.versaoPublicada ? "Publicado" : "Rascunho";
    const accessibleDepartments = departments.data;
    const showingActivities = search.get("aba") === "atividades";

    return (
        <div className={styles.editorPage} data-rw-theme={theme} ref={setContainer}>
            <ButtonLink to={back} variant="ghost" className={styles.back}><ArrowLeft size={16} aria-hidden="true" /> Voltar ao catálogo</ButtonLink>
            <header className={styles.editorHeader}>
                <div className={styles.editorTitle}>
                    <h1>{title}</h1>
                    <div className={styles.editorMeta}>
                        <Badge tone={local ? "warning" : "success"}>{status}</Badge>
                        {local && <span role="status">{feedback}</span>}
                        <MindMapParticipants participants={collaboration.participants} self={collaboration.self} />
                    </div>
                </div>
                {!showingActivities && <div className={styles.editorActions}>
                    {document && <MindMapExport key={server.rascunho?.revisaoId ?? "publicado"} id={server.id}
                        disabled={busy}
                        source={local && server.rascunho
                            ? { revisaoId: server.rascunho.revisaoId,
                                confirm: () => online && !stale && !textPending ? collaboration.flush() : Promise.resolve(null) }
                            : { versao: server.versaoPublicada }} />}
                    {local && <>
                        <Button type="button"
                            disabled={busy || !dirty || stale || !online || textPending} onClick={() => void editor.save()}>
                            <Save size={16} /> Salvar rascunho
                        </Button>
                        <ConfirmDialog container={container}
                            trigger={<Button variant="primary" disabled={!canPublish}>
                                <Send size={16} aria-hidden="true" /> Publicar
                            </Button>}
                            title="Publicar mapa mental?" description={publicationDescription}
                            confirmLabel="Publicar mapa" confirmDisabled={!canPublish} onConfirm={() => void editor.save(true)} />
                    </>}
                    {!local && server.publicado && (
                        <Button variant="primary" disabled={busy || stale} onClick={() => void editor.start()}>
                            <GitBranch size={16} aria-hidden="true" /> Iniciar revisão
                        </Button>
                    )}
                    {local && server.versaoPublicada > 0 && <ConfirmDialog container={container} variant="danger"
                        trigger={<Button variant="ghost" disabled={busy || stale || !online}>
                            <Undo2 size={16} aria-hidden="true" /> Descartar revisão
                        </Button>}
                        title="Descartar revisão?" description="As alterações da revisão serão removidas. A versão publicada continuará disponível."
                        confirmLabel="Descartar revisão" onConfirm={() => void editor.discard()} />}
                    <ConfirmDialog container={container} variant="danger"
                        trigger={<Button variant="ghost" disabled={busy || stale || (local !== null && !online)}>
                            <Trash2 size={16} aria-hidden="true" /> Excluir mapa
                        </Button>}
                        title="Excluir mapa mental?" description={`“${title}” e sua revisão serão removidos permanentemente.`}
                        confirmLabel="Excluir mapa" onConfirm={() => void editor.remove(() => {
                            skipBlocker.current = true;
                            navigate(back, { replace: true });
                        })} />
                </div>}
            </header>


            {busy && <p className={styles.editorMeta} role="status">Processando operação…</p>}
            {editor.error && <Callout tone="danger" role="alert" title={editor.error}>
                {stale && (
                    <Button disabled={busy} onClick={() => {
                        if (!localPending || window.confirm("Recarregar o mapa e descartar as alterações locais?")) void editor.reload();
                    }}>Recarregar versão do servidor</Button>
                )}
            </Callout>}

            <ContentSectionNav label="Edição do mapa mental" primary="Edição" />
            {showingActivities && <ContentActivities path={`/mapamental/${server.id}`} />}
            <div hidden={showingActivities} className={styles.editingPanel}>
                <div className={styles.detailsBar}>
                    {local && <details className={styles.details}>
                        <summary>Detalhes do mapa</summary>
                        {departments.error && <div role="alert">
                            <p>{departments.error}</p>
                            <Button onClick={departments.retry}>Tentar novamente</Button>
                        </div>}
                        {departments.loading && <p role="status">Carregando departamentos…</p>}
                        {accessibleDepartments && (
                            <fieldset className={styles.formGroup} disabled={busy || stale || !online}>
                                <MindMapFields value={local} departments={accessibleDepartments}
                                    onChange={(details, typing) => editor.setLocal(current => current ? {
                                        ...current, titulo: details.titulo, descricao: details.descricao, departamentosIds: details.departamentosIds,
                                    } : current, typing ? "metadata" : undefined)}
                                    onTextBlur={() => editor.setLocal(current => current ? {
                                        ...current, titulo: current.titulo.trim(), descricao: current.descricao.trim(),
                                    } : current)} />
                            </fieldset>
                        )}
                    </details>}
                    {can("mapas-mentais.atualizar-revisao") && <ContentVisibilityEditor kind="mapas-mentais" id={server.id} />}
                </div>

                {document && <MindMapCanvas key={local ? `${server.rascunho?.revisaoId}-${editor.generation}` : `publicado-${server.versaoPublicada}`}
                    document={document} onTextPending={setTextPending} onCommitText={local ? editor.editDocument : undefined} presence={local ? collaboration : undefined} editing={local && !busy && online ? {
                        change: editor.editDocument, endGroup: editor.endGroup,
                        undo: editor.undo, redo: editor.redo, canUndo: editor.canUndo, canRedo: editor.canRedo,
                    } : undefined} />}
            </div>

            <dialog ref={dialog} className={styles.dialog} aria-labelledby="mind-map-leave-title" onCancel={event => {
                event.preventDefault();
                if (blocker.state === "blocked") blocker.reset();
            }}>
                <h2 id="mind-map-leave-title">{busy ? "Operação em andamento" : "Alterações não salvas"}</h2>
                <p>{busy ? "Aguarde a operação terminar antes de sair." : "Se você sair agora, suas alterações locais serão perdidas."}</p>
                <div className={styles.editorActions}>
                    <Button variant="primary" onClick={() => blocker.state === "blocked" && blocker.reset()}>Continuar aqui</Button>
                    <Button disabled={busy}
                        onClick={() => blocker.state === "blocked" && blocker.proceed()}>Sair sem salvar</Button>
                </div>
            </dialog>
        </div>
    );
}
