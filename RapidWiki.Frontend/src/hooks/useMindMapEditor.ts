import { isAxiosError } from "axios";
import { useCallback, useRef, useState } from "react";

import { getOperationError } from "@/api/operationError";
import { useToast } from "@/contexts/ToastContext";
import {
    deleteMindMap, discardMindMapRevision, getEditableMindMap, publishMindMap,
    startMindMapRevision,
} from "@/services/mindMapService";
import { useMindMapCollaboration } from "@/hooks/useMindMapCollaboration";
import { canReplayMindMapEdit, createMindMapHistory, recordMindMapEdit, replayMindMapEdit, sameMindMapDraft } from "@/lib/mind-map-history";
import type { EditableMindMap, MindMapData, MindMapDocument, MindMapDraft, MindMapRevision } from "@/types/MindMap";

function draftData(draft: MindMapDraft | null): MindMapData | null {
    if (!draft) return null;
    const { titulo, descricao, departamentosIds, conteudo } = draft;
    return { titulo, descricao, departamentosIds, conteudo };
}

function token(state: EditableMindMap): MindMapRevision {
    if (!state.rascunho) throw new Error("Revisão indisponível.");
    return { revisaoId: state.rascunho.revisaoId, versao: state.versao };
}

const conflictMessage = "Outra alteração foi gravada neste mapa. Seu conteúdo local foi preservado. Confira antes de recarregar a versão do servidor.";

export function useMindMapEditor(initial: EditableMindMap, textPending: boolean) {
    const notify = useToast();
    const [server, setServer] = useState(initial);
    const [history, setHistory] = useState(() => createMindMapHistory(draftData(initial.rascunho)));
    const { local } = history;
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");
    const [stale, setStale] = useState(false);
    const pending = useRef(false);
    const [generation, setGeneration] = useState(0);
    const [kind, setKind] = useState<"editar" | "desfazer" | "refazer">("editar");

    const saved = draftData(server.rascunho);
    const dirty = local !== null && (!saved || !sameMindMapDraft(local, saved));

    const collaboration = useMindMapCollaboration({
        mapId: server.id, revisionId: server.rascunho?.revisaoId, local, saved,
        version: server.versao, group: history.group, textPending, kind, generation,
        confirm: (snapshot, data) => {
            setServer(current => current.rascunho ? { ...current, versao: snapshot.versao,
                rascunho: { ...current.rascunho, ...snapshot.dados } } : current);
            setHistory(current => current.local ? { ...current, local: data } : current);
        },
        problem: (message, stale) => {
            setError(message);
            if (stale) setStale(true);
            notify({ type: "warning", message });
        },
    });
    const localPending = dirty || textPending || collaboration.unconfirmed || collaboration.previewPending;
    const canPublish = Boolean(local && !busy && !stale && collaboration.state === "online" &&
        !localPending && !collaboration.sending && !collaboration.publicationWait);

    function setLocal(update: (current: MindMapData | null) => MindMapData | null, group?: string) {
        setKind("editar");
        setHistory(current => ({ ...current, group, local: update(current.local) }));
    }

    const editDocument = useCallback((update: (document: MindMapDocument) => MindMapDocument, group?: string) => {
        if (pending.current) return;
        setKind("editar");
        setHistory(current => recordMindMapEdit(current, update, group));
    }, []);

    const endGroup = useCallback((group: string) => {
        setHistory(current => current.group === group ? { ...current, group: undefined } : current);
    }, []);

    function apply(state: EditableMindMap) {
        setServer(state);
        setHistory(createMindMapHistory(draftData(state.rascunho)));
        setStale(false);
    }

    async function run(action: () => Promise<void>, fallback: string) {
        if (pending.current) return;
        pending.current = true;
        setBusy(true);
        setError("");
        try {
            await action();
        } catch (error) {
            // After success, Closed can still arrive before the old channel is disposed.
            collaboration.expectClose(false);
            const conflict = isAxiosError(error) && error.response?.status === 409;
            if (conflict && error.response?.data?.type === "urn:rapidwiki:mind-map-room-pending") {
                collaboration.recheckRoom();
                notify({ type: "warning", message: "Aguarde a sala ficar estável e tente novamente." });
                return;
            }
            const unavailableReference = isAxiosError(error) && error.response?.status === 400 &&
                error.response.data?.title === "Um ou mais procedimentos vinculados estão indisponíveis.";
            const message = conflict ? conflictMessage : getOperationError(error, fallback,
                unavailableReference ? "Um procedimento vinculado está indisponível para esta publicação." : undefined);
            if (message) {
                setError(message);
                if (conflict) setStale(true);
                notify({ type: conflict ? "warning" : "error", message });
            }
        } finally {
            pending.current = false;
            setBusy(false);
        }
    }

    function validate() {
        if (!local?.titulo.trim() || !local.departamentosIds.length) {
            setError("Informe o título e selecione pelo menos um departamento em Detalhes do mapa.");
            return false;
        }
        if (local.conteudo.schemaVersion === 1 && local.conteudo.nos.some(node => !node.texto.trim())) {
            setError("Preencha o texto de todos os nós.");
            return false;
        }
        if (new TextEncoder().encode(JSON.stringify(local.conteudo)).byteLength > 256 * 1024) {
            setError("O documento deve ter no máximo 256 KiB.");
            return false;
        }
        return true;
    }

    function start() {
        return run(async () => {
            apply(await startMindMapRevision(server.id, server.versao));
            notify({ type: "success", message: "Revisão iniciada com sucesso." });
        }, "Não foi possível iniciar a revisão.");
    }

    function save(publish = false) {
        if (!local || !server.rascunho || stale || (publish && !canPublish) || !validate()) return;
        return run(async () => {
            const version = await collaboration.flush();
            if (version === null) return;
            if (publish) {
                collaboration.expectClose(true);
                apply(await publishMindMap(server.id, token({ ...server, versao: version }), collaboration.self));
                notify({ type: "success", message: "Mapa mental publicado com sucesso." });
            } else {
                notify({ type: "success", message: "Todas as alterações foram salvas." });
            }
        }, publish ? "Não foi possível publicar o mapa mental." : "Não foi possível salvar o rascunho.");
    }

    function discard() {
        return run(async () => {
            const version = await collaboration.flush();
            if (version === null) return;
            collaboration.expectClose(true);
            await discardMindMapRevision(server.id, token({ ...server, versao: version }), collaboration.self);
            notify({ type: "success", message: "Revisão descartada com sucesso." });
            setHistory(createMindMapHistory(null));
            setStale(true);
            apply(await getEditableMindMap(server.id));
        }, "Não foi possível carregar o mapa após a operação.");
    }

    function remove(onDeleted: () => void) {
        return run(async () => {
            const version = server.rascunho ? await collaboration.flush() : server.versao;
            if (version === null) return;
            collaboration.expectClose(true);
            await deleteMindMap(server.id, version, collaboration.self);
            notify({ type: "success", message: "Mapa mental excluído com sucesso." });
            onDeleted();
        }, "Não foi possível excluir o mapa mental.");
    }

    function reload() {
        return run(async () => {
            apply(await getEditableMindMap(server.id));
            setGeneration(value => value + 1);
        }, "Não foi possível recarregar o mapa.");
    }

    function replay(reverse: boolean) {
        if (collaboration.state !== "online") return;
        if (!canReplayMindMapEdit(history, reverse)) {
            if ((reverse ? history.past : history.future).length)
                notify({ type: "warning", message: "O elemento mudou desde a operação. Não é possível reaplicá-la com segurança." });
            return;
        }
        setKind(reverse ? "desfazer" : "refazer");
        setHistory(current => canReplayMindMapEdit(current, reverse) ? replayMindMapEdit(current, reverse) : current);
    }

    return {
        collaboration, server, local, generation, setLocal, editDocument, endGroup, busy, dirty, localPending, canPublish,
        error, stale, start, save, discard, remove, reload,
        canUndo: history.past.length > 0,
        canRedo: history.future.length > 0,
        undo: () => replay(true),
        redo: () => replay(false),
    };
}
