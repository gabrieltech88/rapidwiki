import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr";
import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";

import { createMindMapId } from "@/lib/mind-map-document";
import { diffMapData, applyProjection, rebaseMapData, type MapOperation, type MapProjection } from "@/lib/mind-map-operations";
import type { CanvasPoint, MindMapData } from "@/types/MindMap";

type LinkState = "connecting" | "online" | "reconnecting" | "offline" | "closed" | "conflict";
export interface MapPreview extends CanvasPoint { id: string; largura: number; altura: number }
export interface MapParticipant {
    conexao: string;
    nome: string;
    cursor: CanvasPoint | null;
    selecionados: string[];
    previa: MapPreview[];
    pendente: boolean;
    bloqueio?: string | null;
}

interface Snapshot { versao: number; dados: MindMapData }
interface Pulse extends Pick<Snapshot, "versao"> {
    participantes: MapParticipant[];
    self: string;
    salaPendente: boolean;
    vinculosVisiveis: string[];
}
interface Pending { operation: MapOperation; target: MindMapData }
interface Input {
    mapId: string;
    revisionId?: string;
    local: MindMapData | null;
    saved: MindMapData | null;
    version: number;
    group?: string;
    textPending: boolean;
    kind: MapOperation["tipo"];
    generation: number;
    confirm: (snapshot: Snapshot, local: MindMapData) => void;
    problem: (message: string, stale: boolean) => void;
}

interface Channel {
    flush: () => Promise<number | null>;
    lease: (id: string | null) => void;
    schedule: () => void;
    expectClose: (value: boolean) => void;
    recheckRoom: () => void;
}

const initialPresence = { participantes: [] as MapParticipant[], self: "", versao: 0, salaPendente: null as boolean | null };
const disconnected: Channel = {
    flush: async () => null, lease: () => {}, schedule: () => {}, expectClose: () => {}, recheckRoom: () => {},
};
const hubUrl = `${String(import.meta.env.VITE_API_URL ?? "/app/v1").replace(/\/$/, "")}/hubs/mind-maps`;

function readyToSave(dados: MindMapData) {
    return Boolean(dados.titulo.trim()) && dados.departamentosIds.length > 0 &&
        new TextEncoder().encode(JSON.stringify(dados.conteudo)).byteLength <= 256 * 1024;
}

function commandError(error: unknown) {
    const message = error instanceof Error ? error.message : "";
    if (message.endsWith("because user is unauthorized")) return "acesso";
    return ["conflito", "acesso", "sessao", "invalido", "bloqueado", "limite"].find(code => message.endsWith(code));
}

export function useMindMapCollaboration(input: Input) {
    const { mapId, revisionId, generation, local, group } = input;
    const latest = useRef(input);
    const channel = useRef<Channel>(disconnected);
    const presenceOut = useRef({ cursor: null as CanvasPoint | null, selecionados: [] as string[], previa: [] as MapPreview[] });
    const lease = useCallback((id: string | null) => channel.current.lease(id), []);
    const [previewPending, setPreviewPending] = useState(false);
    const preview = useCallback((nodes: MapPreview[]) => {
        presenceOut.current.previa = nodes;
        setPreviewPending(nodes.length > 0);
    }, []);
    const select = useCallback((ids: string[]) => { presenceOut.current.selecionados = ids; }, []);
    const [presence, setPresence] = useState(initialPresence);
    const [state, setState] = useState<LinkState>("connecting");
    const [sending, setSending] = useState(false);
    const [unconfirmed, setUnconfirmed] = useState(false);

    useLayoutEffect(() => { latest.current = input; }, [input]);

    useEffect(() => {
        if (!revisionId) return;
        const revision = revisionId;
        const initial = latest.current;
        if (!initial.saved || !initial.local) return;
        let live = true;
        let ready = false;
        let stopped = false;
        let pulseBusy = false;
        let roomCheck = 0;
        let ownClosure = false;
        let closureMessage: string | undefined;
        let base: Snapshot = { dados: initial.saved, versao: initial.version };
        let optimistic = initial.local;
        let pending: Pending | null = null;
        let inFlight: Promise<number | null> | null = null;
        let debounce: number | undefined;
        let retry: number | undefined;
        let held: string | null = null;
        let renewedAt = 0;
        let deferred: MapProjection[] = [];
        const name = new HubConnectionBuilder().withUrl(hubUrl, { withCredentials: true })
            .withAutomaticReconnect([0, 1000, 2500, 6000, 10000]).configureLogging(LogLevel.None).build();

        function fail(message: string, next: "conflict" | "closed" = "conflict") {
            if (!live || stopped) return;
            stopped = true;
            ready = false;
            setPresence(initialPresence);
            setState(next);
            latest.current.problem(message, true);
            void name.stop();
        }

        function close(message: string) {
            if (!live || stopped) return;
            if (!ownClosure) {
                fail(message, "closed");
                return;
            }
            closureMessage = message;
            ready = false;
            setState("closed");
        }

        function sync(snapshot: Snapshot, from: MindMapData, desired: MindMapData) {
            const result = rebaseMapData(snapshot.dados, diffMapData(from, desired));
            if (!result) {
                fail("O mesmo elemento mudou na revisão. Suas alterações locais foram preservadas para recuperação.");
                return false;
            }
            base = snapshot;
            optimistic = result;
            latest.current.confirm(snapshot, result);
            setState("online");
            return true;
        }

        function receive(event: MapProjection) {
            if (!ready || event.versao <= base.versao) return;
            if (inFlight || event.versaoAnterior !== base.versao) {
                deferred.push(event);
                setPresence(current => ({ ...current, versao: Math.max(current.versao, event.versao) }));
                return;
            }
            const next = { dados: applyProjection(base.dados, event), versao: event.versao };
            sync(next, base.dados, optimistic);
        }

        async function recover() {
            const previous = base;
            const fresh = await name.invoke<Snapshot>("Snapshot");
            if (!live || !ready || stopped || inFlight || base !== previous) return;
            if (sync(fresh, base.dados, optimistic)) deferred = [];
        }

        async function send() {
            if (!live || !ready || stopped || name.state !== HubConnectionState.Connected) return null;

            if (!pending) {
                if (!readyToSave(optimistic)) return null;
                const changes = diffMapData(base.dados, optimistic);
                if (!changes.length) return base.versao;
                setUnconfirmed(true);
                pending = { operation: { id: createMindMapId(), versaoEsperada: base.versao,
                    tipo: latest.current.kind, alteracoes: changes }, target: optimistic };
            }
            const request = pending;
            setSending(true);
            try {
                const event = await name.invoke<MapProjection | null>("Apply", request.operation);
                if (!live || stopped || !ready || name.state !== HubConnectionState.Connected) return null;
                // Apply only adjacent events. Reconnection and delayed acks reconcile against an authorized snapshot.
                let confirmed: Snapshot;
                if (event && event.versaoAnterior === base.versao && !deferred.some(item => item.versao > event!.versao)) {
                    confirmed = { dados: applyProjection(base.dados, event), versao: event.versao };
                } else {
                    confirmed = await name.invoke<Snapshot>("Snapshot");
                }
                pending = null;
                setUnconfirmed(false);
                deferred = [];
                return sync(confirmed, request.target, optimistic) ? base.versao : null;
            } catch (error) {
                const problem = commandError(error);
                if (problem === "acesso") fail("O acesso a esta revisão foi revogado.", "closed");
                else if (problem === "conflito" || problem === "bloqueado" || problem === "invalido") {
                    fail(problem === "bloqueado" ? "Um colaborador está editando este elemento. A alteração local foi preservada."
                        : "A operação não pôde ser aplicada à revisão atual. Suas alterações locais foram preservadas.");
                } else if (live && !stopped && name.state === HubConnectionState.Connected) {
                    ready = false;
                    setState("reconnecting");
                    // Keep the operation ID when its acknowledgement might have been lost.
                    retry = window.setTimeout(() => void join(), 900);
                }
                return null;
            } finally {
                if (live) setSending(false);
            }
        }

        function flushOne(): Promise<number | null> {
            if (!inFlight) inFlight = send().finally(() => {
                inFlight = null;
                if (live && ready && !stopped) schedule();
            });
            return inFlight;
        }

        async function flush() {
            window.clearTimeout(debounce);
            if (!ready || stopped) return null;
            do {
                const version = await flushOne();
                if (version === null) return null;
            } while (diffMapData(base.dados, optimistic).length && live && ready && !stopped);
            return live && ready && !stopped ? base.versao : null;
        }

        function schedule() {
            window.clearTimeout(debounce);
            if (!live || !ready || stopped || inFlight || ["drag", "resize", "metadata"].includes(latest.current.group ?? ""))
                return;
            if (pending || (readyToSave(optimistic) && diffMapData(base.dados, optimistic).length))
                debounce = window.setTimeout(() => { void flushOne(); }, latest.current.group ? 650 : 220);
        }

        async function join() {
            if (!live || stopped || name.state !== HubConnectionState.Connected) return;
            roomCheck++;
            setPresence(initialPresence);
            try {
                const fresh = await name.invoke<Snapshot>("Join", mapId, revision);
                if (!live || stopped) return;
                ready = true;
                setState("online");
                deferred = [];
                if (pending) {
                    base = fresh;
                    void flushOne();
                } else {
                    setUnconfirmed(false);
                    if (sync(fresh, base.dados, optimistic)) schedule();
                }
            } catch (error) {
                const problem = commandError(error);
                if (problem === "acesso" || problem === "conflito") {
                    close(problem === "acesso" ? "Você não tem mais acesso a esta revisão." : "A revisão foi encerrada.");
                } else if (live && !stopped) {
                    setState("offline");
                    retry = window.setTimeout(() => void join(), 4000);
                }
            }
        }

        async function connect() {
            if (!live || stopped) return;
            try {
                await name.start();
                await join();
            } catch {
                if (live && !stopped) {
                    setState("offline");
                    retry = window.setTimeout(() => void connect(), 4000);
                }
            }
        }

        async function lease(id: string | null) {
            const previous = held;
            held = id;
            if (!ready || stopped) return;
            try {
                if (previous && previous !== id) await name.invoke("Release", previous);
                if (id && (base.dados.conteudo.nos.some(node => node.id === id) ||
                    base.dados.conteudo.conexoes.some(edge => edge.id === id))) {
                    const granted = await name.invoke<boolean>("Lease", id);
                    if (!granted && held === id) {
                        held = null;
                        latest.current.problem("Este elemento está reservado para outro colaborador.", false);
                    } else renewedAt = Date.now();
                }
            } catch { /* Pulse revalidates the current connection. */ }
        }

        function recheckRoom() {
            // A pulse already in flight can describe the room before the HTTP conflict.
            roomCheck++;
            setPresence(current => ({ ...current, salaPendente: null }));
        }

        async function pulse() {
            if (!ready || stopped || pulseBusy || name.state !== HubConnectionState.Connected) return;
            pulseBusy = true;
            const check = roomCheck;
            try {
                const outgoing = presenceOut.current;
                const status = await name.invoke<Pulse>("Pulse", {
                    ...outgoing, pendente: Boolean(latest.current.textPending || outgoing.previa.length ||
                        pending || diffMapData(base.dados, optimistic).length),
                    previa: outgoing.previa.slice(0, 300),
                });
                if (!live || !ready || stopped || check !== roomCheck) return;
                setPresence(current => ({ ...status, versao: Math.max(current.versao, status.versao) }));
                if (held && Date.now() - renewedAt > 4000) void lease(held);
                const visible = new Set(status.vinculosVisiveis);
                const prior = base.dados.conteudo.nos.filter(node => node.procedimentoId).map(node => node.id);
                const visibilityChanged = visible.size !== prior.length || prior.some(id => !visible.has(id));
                if (!pending && !inFlight && (deferred.length || status.versao > base.versao || visibilityChanged)) await recover();
            } catch (error) {
                const problem = commandError(error);
                if (problem === "acesso" || problem === "conflito") close("A revisão foi encerrada ou seu acesso foi revogado.");
                else if (problem === "sessao" && live && !stopped) {
                    ready = false;
                    setState("reconnecting");
                    void join();
                } else if (live && !stopped && check === roomCheck) recheckRoom();
            } finally {
                pulseBusy = false;
            }
        }

        channel.current = {
            flush, lease: id => { void lease(id); },
            expectClose: value => {
                ownClosure = value;
                if (!value && closureMessage) fail(closureMessage, "closed");
            },
            schedule: () => { optimistic = latest.current.local ?? optimistic; schedule(); },
            recheckRoom,
        };
        name.on("Applied", receive);
        name.on("Closed", () => close("A revisão foi encerrada ou seu acesso mudou. Alterações pendentes não foram publicadas."));
        name.onreconnecting(() => {
            if (!live || stopped) return;
            ready = false;
            setState("reconnecting");
            setPresence(initialPresence);
        });
        name.onreconnected(() => { if (live) void join(); });
        name.onclose(() => {
            if (!live || stopped) return;
            ready = false;
            setState("offline");
            setPresence(initialPresence);
            retry = window.setTimeout(() => void connect(), 4000);
        });
        const heartbeat = window.setInterval(() => { void pulse(); }, 450);
        void connect();

        return () => {
            live = false;
            channel.current = disconnected;
            window.clearTimeout(debounce);
            window.clearTimeout(retry);
            window.clearInterval(heartbeat);
            void name.stop();
        };
    }, [mapId, revisionId, generation]);

    useEffect(() => { channel.current.schedule(); }, [local, group]);
    const collaboratorPending = presence.salaPendente && presence.participantes.some(participant =>
        participant.conexao !== presence.self && (participant.pendente || participant.previa.length > 0));
    const publicationWait = collaboratorPending ? "Operações colaborativas pendentes"
        : presence.salaPendente !== false || presence.versao > input.version ? "Aguardando estabilidade da sala" : null;
    return {
        state: revisionId ? state : "idle" as const, sending, unconfirmed: Boolean(revisionId && unconfirmed),
        previewPending, publicationWait,
        participants: revisionId ? presence.participantes : [],
        self: presence.self,
        flush: () => channel.current.flush(),
        expectClose: (value: boolean) => channel.current.expectClose(value),
        recheckRoom: () => channel.current.recheckRoom(),
        lease, preview, select,
        cursor: (cursor: CanvasPoint | null) => {
            presenceOut.current.cursor = cursor && Math.abs(cursor.x) <= 200000 && Math.abs(cursor.y) <= 200000 ? cursor : null;
        },
    };
}
