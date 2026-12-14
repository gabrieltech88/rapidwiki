import {
    Background, BackgroundVariant, ConnectionMode, ControlButton, Controls, ReactFlow, SelectionMode, ViewportPortal, useKeyPress,
    type Connection, type EdgeChange, type NodeChange, type OnConnectEnd, type ReactFlowInstance,
} from "@xyflow/react";
import { ArrowUpRight, Focus, GitBranchPlus, Hand, Link2, Minus, MousePointer2, Pencil, Redo2, Shapes, SlidersHorizontal, StickyNote, Trash2, Type, Undo2, Workflow } from "lucide-react";
import { useCallback, useEffect, useMemo, useRef, useState, type PointerEvent } from "react";

import type { MapParticipant, MapPreview } from "@/hooks/useMindMapCollaboration";
import { useToast } from "@/contexts/ToastContext";
import { useTheme } from "@/contexts/ThemeContext";
import { addCanvasNode, addMindMapBranch, canvasCoordinate, copyCanvasItems, mindMapLimits, orderCanvasItems,
    mindMapPortPoint, pasteCanvasItems, removeMindMapBranch, shapeNames, updateMindMapNode, type CanvasClipboard } from "@/lib/mind-map-document";
import type { MindMapLayout } from "@/lib/mind-map-layout";
import type { CanvasPoint, MindMapConnection, MindMapDocument } from "@/types/MindMap";

import { MindMapFlowEdge } from "./MindMapFlowEdge";
import { MindMapCanvasActions } from "./MindMapCanvasActions";
import { useMindMapGeometry } from "./useMindMapGeometry";
import { MindMapFlowNode } from "./MindMapFlowNode";
import { CanvasOrderActions, EdgeProperties } from "./MindMapProperties";
import { MindMapRemoteOverlay } from "./MindMapPresence";
import { MindMapInspector } from "./MindMapInspector";
import { MindMapShape } from "./MindMapShape";
import {
    applyMindMapGeometry, closestPort, emptySelection, getMindMapPort, toFlowEdges, toFlowNodes,
    type FlowMindMapEdge, type FlowMindMapNode, type FlowSelection,
} from "./mindMapFlow";

import "@xyflow/react/dist/style.css";
import styles from "./MindMapCanvas.module.css";

const nodeTypes = { mindMapNode: MindMapFlowNode };
const edgeTypes = { mindMapEdge: MindMapFlowEdge };
const labels = {
    "controls.ariaLabel": "Navegação no mapa",
    "controls.zoomIn.ariaLabel": "Aumentar zoom",
    "controls.zoomOut.ariaLabel": "Diminuir zoom",
    "controls.fitView.ariaLabel": "Enquadrar mapa completo",
};
const fitViewOptions = { padding: 0.2, maxZoom: 1.15 };

type InsertTool = "central" | "texto" | "nota" | "linha" | "seta" | keyof typeof shapeNames;

function insertBounds(start: CanvasPoint, end: CanvasPoint, square: boolean) {
    const size = (value: number) => Math.max(16, Math.min(4096, Math.round(Math.abs(value))));
    const width = square ? size(Math.max(Math.abs(end.x - start.x), Math.abs(end.y - start.y))) : size(end.x - start.x);
    const height = square ? width : size(end.y - start.y);
    return { x: end.x < start.x ? start.x - width : start.x, y: end.y < start.y ? start.y - height : start.y, width, height };
}

interface CanvasEditing {
    change: (update: (current: MindMapDocument) => MindMapDocument, group?: string) => void;
    endGroup: (group: string) => void;
    undo: () => void;
    redo: () => void;
    canUndo: boolean;
    canRedo: boolean;
}

const layoutModes: { key: MindMapLayout; label: string }[] = [
    { key: "horizontal", label: "Horizontal" },
    { key: "vertical", label: "Vertical" },
    { key: "bilateral", label: "Bilateral" },
];

export interface CanvasPresence {
    participants: MapParticipant[];
    self: string;
    cursor: (position: CanvasPoint | null) => void;
    select: (ids: string[]) => void;
    lease: (id: string | null) => void;
    preview: (nodes: MapPreview[]) => void;
}

export function MindMapCanvas({ document, editing, presence, onTextPending }: {
    document: MindMapDocument; editing?: CanvasEditing; presence?: CanvasPresence;
    onTextPending?: (pending: boolean) => void;
}) {
    const { theme } = useTheme();
    const notify = useToast();
    const onChange = editing?.change;
    const [selection, setSelection] = useState<FlowSelection>(emptySelection);
    const [hiddenInspector, setHiddenInspector] = useState<string | null>(null);
    const [tool, setTool] = useState<InsertTool | null>(null);
    const [shapeMenu, setShapeMenu] = useState(false);
    const [insertStart, setInsertStart] = useState<CanvasPoint | null>(null);
    const [insertPreview, setInsertPreview] = useState<CanvasPoint | null>(null);
    const insertPointer = useRef<number | null>(null);
    const clipboard = useRef<CanvasClipboard>(null);
    const [panMode, setPanMode] = useState(false);
    const spaceHeld = useKeyPress("Space");
    const [linkSource, setLinkSource] = useState<string | null>(null);
    const [textId, setTextId] = useState<string | null>(null);
    const [connectingFrom, setConnectingFrom] = useState<string | null>(null);
    const insertFrame = useRef(0);
    const flow = useRef<ReactFlowInstance<FlowMindMapNode, FlowMindMapEdge>>(null);
    const layoutRequest = useRef<AbortController>(null);
    const [organizing, setOrganizing] = useState(false);
    const current = useRef({ document, editable: Boolean(onChange) });
    const canEdit = Boolean(onChange);
    const canInteract = canEdit && !panMode && !tool;
    const participants = presence?.participants;
    const self = presence?.self;
    const lease = presence?.lease;
    const others = participants?.filter(person => person.conexao !== self) ?? [];
    const lockIds = others.flatMap(person => person.bloqueio ? [person.bloqueio] : []).sort().join(" ");
    const selectedIds = others.flatMap(person => person.selecionados).sort().join(" ");
    const remotelyLocked = useMemo(() => new Set(lockIds ? lockIds.split(" ") : []), [lockIds]);
    const warnGestureConflict = useCallback(() => notify({ type: "warning",
        message: "Outro colaborador alterou o elemento durante o gesto. Tente novamente." }), [notify]);
    const geometry = useMindMapGeometry(document, canInteract ? onChange : undefined, presence?.preview,
        remotelyLocked, warnGestureConflict);
    const nodes = useMemo(() => {
        const shown = applyMindMapGeometry(document, geometry.view.changes);
        return toFlowNodes(shown, selection, canInteract).map(node => {
            if (!remotelyLocked.has(node.id) && node.id !== textId) return node;
            return { ...node, draggable: false, data: { ...node.data, editable: !remotelyLocked.has(node.id) } };
        });
    }, [document, geometry.view.changes, selection, canInteract, remotelyLocked, textId]);
    const edges = useMemo(() => toFlowEdges(document, selection, new Set(selectedIds.split(" "))), [document, selection, selectedIds]);
    const selectedNode = selection.nodes.size === 1 ? document.nos.find(node => selection.nodes.has(node.id)) : undefined;
    const selectedEdge = selection.nodes.size === 0 && selection.edges.size === 1
        ? document.conexoes.find(edge => selection.edges.has(edge.id)) : undefined;
    const canDelete = document.nos.some(node => selection.nodes.has(node.id)) ||
        document.conexoes.some(edge => selection.edges.has(edge.id));
    const inspectedId = selectedNode?.id ?? selectedEdge?.id;
    const showInspector = Boolean(inspectedId && inspectedId !== hiddenInspector);
    const shapeTool = tool && tool in shapeNames ? tool as keyof typeof shapeNames : null;
    const fixedInsert = tool === "quadrado" || tool === "circulo";
    const bounds = insertStart && insertPreview ? insertBounds(insertStart, insertPreview, fixedInsert) : null;
    const workspace = useRef<HTMLElement>(null);
    const scopedHotkeys = useRef<(event: KeyboardEvent) => void>(null);
    const connectionLimit = document.conexoes.length >= mindMapLimits.connections;

    useEffect(() => {
        current.current = { document, editable: canEdit };
    }, [document, canEdit]);

    useEffect(() => () => {
        layoutRequest.current?.abort();
        cancelAnimationFrame(insertFrame.current);
    }, []);

    const selectPresence = presence?.select;
    useEffect(() => {
        selectPresence?.([...selection.nodes, ...selection.edges]);
    }, [selection, selectPresence]);

    useEffect(() => {
        if (!editing) return;
        function handleShortcut(event: KeyboardEvent) {
            if (event.defaultPrevented || event.isComposing || event.altKey ||
                (event.target instanceof HTMLElement && (event.target.isContentEditable ||
                    event.target.closest("input, textarea, select, [role=textbox], dialog"))) ||
                window.document.querySelector("dialog[open]")) return;

            scopedHotkeys.current?.(event);
            if (event.defaultPrevented || (!event.ctrlKey && !event.metaKey)) return;
            const key = event.key.toLowerCase();
            if (key === "z") {
                event.preventDefault();
                if (event.shiftKey) editing?.redo();
                else editing?.undo();
            } else if (event.ctrlKey && !event.metaKey && !event.shiftKey && key === "y") {
                event.preventDefault();
                editing?.redo();
            }
        }
        window.addEventListener("keydown", handleShortcut, true);
        return () => window.removeEventListener("keydown", handleShortcut, true);
    }, [editing]);

    async function organize(mode: MindMapLayout) {
        if (!onChange || layoutRequest.current) return;
        const controller = new AbortController();
        layoutRequest.current = controller;
        setOrganizing(true);
        try {
            const { layoutMindMap } = await import("@/lib/mind-map-layout");
            const result = await layoutMindMap(document, mode, AbortSignal.any([controller.signal, AbortSignal.timeout(20000)]));
            if (controller.signal.aborted) return;
            if (current.current.document !== document || !current.current.editable) {
                notify({ type: "warning", message: "O mapa mudou durante o cálculo. Execute a organização novamente." });
                return;
            }

            onChange(latest => latest === document ? result : latest);
            requestAnimationFrame(() => requestAnimationFrame(() => {
                if (!controller.signal.aborted) void flow.current?.fitView({ ...fitViewOptions, duration: 250 });
            }));
        } catch {
            if (!controller.signal.aborted) notify({ type: "error", message: "Não foi possível organizar o mapa." });
        } finally {
            layoutRequest.current = null;
            if (!controller.signal.aborted) setOrganizing(false);
        }
    }

    function selectChanges(type: "node" | "edge", changes: (NodeChange<FlowMindMapNode> | EdgeChange<FlowMindMapEdge>)[]) {
        if (!changes.some(change => change.type === "select")) return;
        const field = type === "node" ? "nodes" : "edges";
        setSelection(previous => {
            const next = new Set(previous[field]);
            for (const change of changes) {
                if (change.type !== "select" || change.id.startsWith("anchor/")) continue;
                if (change.selected) next.add(change.id);
                else next.delete(change.id);
            }
            return { ...previous, [field]: next };
        });
    }

    function changeNodes(changes: NodeChange<FlowMindMapNode>[]) {
        selectChanges("node", changes);
        if (!canInteract) return;
        geometry.handle(changes, flow.current?.getZoom() ?? 1);
    }

    function validConnection(connection: Connection | FlowMindMapEdge) {
        return canInteract && !connectionLimit && connection.source !== connection.target && !connection.source.startsWith("anchor/") && !connection.target.startsWith("anchor/") &&
            !remotelyLocked.has(connection.source) && !remotelyLocked.has(connection.target) &&
            !document.conexoes.some(edge =>
                edge.origemId === connection.source && edge.destinoId === connection.target &&
                (edge.pontoOrigem ?? "direita") === (connection.sourceHandle ?? "direita") &&
                (edge.pontoDestino ?? "esquerda") === (connection.targetHandle ?? "esquerda"));
    }

    function connect(connection: Connection) {
        if (!validConnection(connection)) return;
        const id = crypto.randomUUID();
        onChange?.(current => ({
            ...current,
            conexoes: [...current.conexoes, {
                id, origemId: connection.source, destinoId: connection.target, tipo: "personalizada",
                pontoOrigem: getMindMapPort(connection.sourceHandle),
                pontoDestino: getMindMapPort(connection.targetHandle),
            }],
        }));
        setSelection({ nodes: new Set(), edges: new Set([id]) });
        setLinkSource(null);
    }

    const endConnection: OnConnectEnd = (event, state) => {
        setConnectingFrom(null);
        if (state.isValid !== null || !state.fromNode || !state.fromHandle) return;
        const pointer = "changedTouches" in event ? event.changedTouches[0] : event;
        if (!pointer) return;
        const hit = window.document.elementFromPoint(pointer.clientX, pointer.clientY);
        const node = hit?.closest<HTMLElement>(".react-flow__node[data-id]");
        if (!node?.dataset.id || !workspace.current?.contains(node)) return;
        const handle = closestPort(node, pointer.clientX, pointer.clientY);
        if (handle?.dataset.mapPort) connect({
            source: state.fromNode.id, target: node.dataset.id, sourceHandle: state.fromHandle.id ?? null,
            targetHandle: handle.dataset.mapPort,
        });
    };

    function focusText(id: string) {
        if (!canEdit || remotelyLocked.has(id) || id.startsWith("anchor/")) return;
        setSelection({ nodes: new Set([id]), edges: new Set() });
        setTextId(id);
        lease?.(id);
    }

    const finishText = useCallback((id: string, text?: string, original?: string) => {
        if (text !== undefined && text !== original) {
            const stillCurrent = (latest: MindMapDocument) => latest.nos.find(node => node.id === id)?.texto === original;
            if (remotelyLocked.has(id) || !stillCurrent(current.current.document)) warnGestureConflict();
            else onChange?.(latest => {
                if (!stillCurrent(latest)) return latest;
                const next = updateMindMapNode(latest, id, { texto: text });
                return next === latest ? latest : { ...next, schemaVersion: 2 };
            });
        }
        setTextId(current => current === id ? null : current);
        lease?.(null);
        onTextPending?.(false);
    }, [lease, onChange, onTextPending, remotelyLocked, warnGestureConflict]);

    function addBranch() {
        const parent = selectedNode?.tipo === "central" || selectedNode?.tipo === "secundario"
            ? selectedNode : document.nos.find(node => node.id === document.noCentralId);
        if (!parent || connectionLimit || document.nos.length >= mindMapLimits.nodes) return;
        const id = crypto.randomUUID();
        const edgeId = crypto.randomUUID();
        onChange?.(current => addMindMapBranch(current, parent, id, edgeId));
        focusText(id);
    }

    function removeSelection() {
        if (!canDelete || !onChange) return;
        const branches = document.nos.some(node => (node.tipo === "central" || node.tipo === "secundario") && selection.nodes.has(node.id)) ||
            document.conexoes.some(edge => edge.tipo === "ramificacao" && selection.edges.has(edge.id));
        if (branches && !window.confirm("Excluir a seleção, seus nós descendentes e as conexões relacionadas?")) return;
        onChange(current => {
            const ids = new Set(selection.nodes);
            for (const edge of current.conexoes) {
                if (edge.tipo === "ramificacao" && selection.edges.has(edge.id) && edge.destinoId) ids.add(edge.destinoId);
            }
            const next = [...ids].reduce(removeMindMapBranch, current);
            return { ...next, conexoes: next.conexoes.filter(edge => !selection.edges.has(edge.id)) };
        });
        setSelection(emptySelection());
        setLinkSource(null);
    }

    function paste(items: CanvasClipboard) {
        if (!items.nodes.length && !items.edges.length) return;
        const ids = new Map([...items.nodes, ...items.edges].map(item => [item.id, crypto.randomUUID()]));
        onChange?.(current => pasteCanvasItems(current, items, ids));
        setSelection({ nodes: new Set(items.nodes.map(item => ids.get(item.id)!)), edges: new Set(items.edges.map(item => ids.get(item.id)!)) });
    }

    useEffect(() => {
        scopedHotkeys.current = event => {
            if (!workspace.current?.contains(event.target as Node) &&
                !workspace.current?.contains(window.document.activeElement)) return;
            const key = event.key.toLowerCase();
            if (key === "escape") {
                if (event.target instanceof HTMLElement && event.target.closest("[data-edge-grip]")) return;
                insertPointer.current = null;
                cancelAnimationFrame(insertFrame.current);
                setTool(null); setShapeMenu(false); setInsertStart(null); setInsertPreview(null);
                setLinkSource(null); setSelection(emptySelection());
            } else if (key === "delete" || key === "backspace") {
                event.preventDefault(); removeSelection();
            } else if ((event.metaKey || event.ctrlKey) && ["c", "v", "d"].includes(key)) {
                event.preventDefault();
                if (key === "v") { if (clipboard.current) paste(clipboard.current); return; }
                const items = copyCanvasItems(document, selection.nodes, selection.edges);
                if (key === "c") clipboard.current = items;
                else paste(items);
            }
        };
    });

    function changeTool(next: InsertTool) {
        setTool(value => value === next ? null : next);
        setInsertStart(null); setLinkSource(null); setPanMode(false); setShapeMenu(false);
    }

    function beginInsert(event: PointerEvent<HTMLDivElement>) {
        if (!tool || !canEdit || event.button !== 0 || spaceHeld ||
            !(event.target instanceof Element) || !event.target.classList.contains("react-flow__pane")) return;
        const point = flow.current?.screenToFlowPosition({ x: event.clientX, y: event.clientY });
        if (!point) return;
        event.currentTarget.setPointerCapture(event.pointerId);
        insertPointer.current = event.pointerId;
        setInsertStart(point);
        setInsertPreview(point);
    }

    function finishInsert(event: PointerEvent<HTMLDivElement>) {
        if (event.pointerId !== insertPointer.current) return;
        insertPointer.current = null;
        if (!tool || !insertStart || !onChange) return;
        const end = flow.current?.screenToFlowPosition({ x: event.clientX, y: event.clientY }) ?? insertStart;
        const start = insertStart;
        const id = crypto.randomUUID();
        const dragged = Math.hypot(end.x - start.x, end.y - start.y) * (flow.current?.getZoom() ?? 1) > 7;
        cancelAnimationFrame(insertFrame.current);
        setTool(null);
        setInsertStart(null);
        setInsertPreview(null);
        const clamp = (point: CanvasPoint) => ({ x: canvasCoordinate(point.x), y: canvasCoordinate(point.y) });
        if (tool === "linha" || tool === "seta") {
            if (connectionLimit) return;
            onChange(current => ({ ...current, schemaVersion: 2, conexoes: [...current.conexoes, {
                id, tipo: "personalizada", origemId: null, destinoId: null,
                origemLivre: clamp(start), destinoLivre: clamp(dragged ? end : { x: start.x + 140, y: start.y + 45 }),
                trajeto: "reto", linha: "continua", setaFinal: tool === "seta",
            }] }));
            setSelection({ nodes: new Set(), edges: new Set([id]) });
        } else {
            const area = dragged ? insertBounds(start, end, fixedInsert) : undefined;
            onChange(current => addCanvasNode(current, tool, area ?? start, area, id));
            focusText(id);
        }
    }

    const updateEdge = useCallback(function updateEdge(id: string, patch: Partial<MindMapConnection>, group?: string) {
        if (remotelyLocked.has(id)) return;
        onChange?.(current => ({ ...current, schemaVersion: 2, conexoes: current.conexoes.map(edge =>
            edge.id === id ? { ...edge, ...patch } : edge) }), group);
    }, [onChange, remotelyLocked]);
    const preview = presence?.preview;
    const actions = useMemo(() => ({ textId, finishText, updateEdge: canInteract ? updateEdge : undefined,
        lease, preview, onTextPending, locked: remotelyLocked, onConflict: warnGestureConflict }),
    [textId, finishText, canInteract, updateEdge, lease, preview, onTextPending, remotelyLocked, warnGestureConflict]);

    function detach(side: "origem" | "destino") {
        if (!selectedEdge || selectedEdge.tipo === "ramificacao") return;
        const node = document.nos.find(node => node.id === (side === "origem" ? selectedEdge.origemId : selectedEdge.destinoId));
        if (!node) return;
        const port = side === "origem" ? selectedEdge.pontoOrigem ?? "direita" : selectedEdge.pontoDestino ?? "esquerda";
        const point = mindMapPortPoint(node, port);
        updateEdge(selectedEdge.id, side === "origem" ? { origemId: null, pontoOrigem: null, origemLivre: point }
            : { destinoId: null, pontoDestino: null, destinoLivre: point });
    }

    return (
        <MindMapCanvasActions.Provider value={actions}>
        <section ref={workspace} className={styles.workspace} data-inspector={showInspector} data-inserting={Boolean(tool)}
            data-connecting={Boolean(connectingFrom)} data-pan={panMode} aria-label="Canvas do mapa mental">
            <div className={styles.surface} onPointerDownCapture={event => { geometry.updateHold(event); beginInsert(event); }} onPointerUpCapture={finishInsert}
                onPointerMoveCapture={event => {
                    geometry.updateHold(event);
                    if (!presence && insertPointer.current !== event.pointerId) return;
                    const point = flow.current?.screenToFlowPosition({ x: event.clientX, y: event.clientY }) ?? null;
                    presence?.cursor(point);
                    if (insertPointer.current === event.pointerId) {
                        cancelAnimationFrame(insertFrame.current);
                        insertFrame.current = requestAnimationFrame(() => setInsertPreview(point));
                    }
                }}
                onPointerLeave={() => presence?.cursor(null)}
                onPointerCancel={() => {
                    insertPointer.current = null;
                    cancelAnimationFrame(insertFrame.current);
                    setInsertStart(null); setInsertPreview(null);
                }}>
                <ReactFlow nodes={nodes} edges={edges} nodeTypes={nodeTypes} edgeTypes={edgeTypes}
                    forceColorMode={theme} fitView fitViewOptions={fitViewOptions} minZoom={0.05} maxZoom={3}
                    proOptions={{ hideAttribution: true }} ariaLabelConfig={labels}
                    connectionMode={ConnectionMode.Loose} deleteKeyCode={null}
                    nodesDraggable={canInteract} nodesConnectable={canInteract && !connectionLimit}
                    edgesReconnectable={false} elementsSelectable={!panMode && !tool} zoomOnDoubleClick={false}
                    selectionOnDrag={canInteract} selectionMode={SelectionMode.Partial} multiSelectionKeyCode={["Shift", "Control", "Meta"]}
                    panOnDrag={spaceHeld || panMode || !canEdit ? true : tool ? false : [1, 2]} panActivationKeyCode="Space" zIndexMode="manual"
                    zoomOnScroll zoomOnPinch connectionRadius={25} connectOnClick={false}
                    connectionLineStyle={{ stroke: "var(--color-primary)", strokeWidth: 2 }}
                    onInit={instance => { flow.current = instance; }}
                    onNodesChange={changes => changeNodes(changes.toArray())}
                    onEdgesChange={changes => selectChanges("edge", changes.toArray())}
                    onPaneClick={() => { if (!tool && insertPointer.current === null) { setSelection(emptySelection()); setLinkSource(null); } }}
                    onNodeClick={(_, node) => {
                        if (linkSource && linkSource !== node.id) {
                            connect({ source: linkSource, target: node.id, sourceHandle: "base", targetHandle: "topo" });
                        }
                    }}
                    onEdgeClick={() => setLinkSource(null)}
                    onNodeDoubleClick={canInteract ? (_, node) => focusText(node.id) : undefined}
                    onConnect={connect} isValidConnection={validConnection}
                    onConnectStart={(_, action) => setConnectingFrom(action.nodeId)} onConnectEnd={endConnection}
                >
                    <Background variant={BackgroundVariant.Dots} gap={20} size={1.1} color="var(--map-grid)" />
                    <Controls position="bottom-left" showInteractive={false}>
                        {selection.nodes.size > 0 && <ControlButton title="Enquadrar seleção" aria-label="Enquadrar seleção"
                            onClick={() => void flow.current?.fitView({ ...fitViewOptions, nodes: [...selection.nodes].map(id => ({ id })), duration: 220 })}>
                            <Focus size={15} />
                        </ControlButton>}
                    </Controls>
                    {geometry.view.guides.length > 0 && <ViewportPortal>
                        <svg className={styles.alignmentGuides} aria-hidden="true">
                            {geometry.view.guides.map(guide => <line key={guide.axis}
                                x1={guide.axis === "x" ? guide.at : guide.from} x2={guide.axis === "x" ? guide.at : guide.to}
                                y1={guide.axis === "y" ? guide.at : guide.from} y2={guide.axis === "y" ? guide.at : guide.to} />)}
                        </svg>
                    </ViewportPortal>}
                    {tool && insertStart && insertPreview && <ViewportPortal>
                        {tool === "linha" || tool === "seta" ?
                            <svg className={styles.insertPreview} aria-hidden="true" data-insert-preview>
                                <line x1={insertStart.x} y1={insertStart.y} x2={insertPreview.x} y2={insertPreview.y} />
                            </svg>
                            : bounds && <div className={styles.insertGhost} aria-hidden="true" data-insert-preview
                                style={{ left: bounds.x, top: bounds.y, width: bounds.width, height: bounds.height }}>
                                <MindMapShape node={{
                                    id: "preview", tipo: "forma", estilo: shapeTool ?? "arredondado", texto: "",
                                    x: 0, y: 0, largura: bounds.width, altura: bounds.height,
                                    corFundo: "var(--color-primary-soft)", corBorda: "var(--color-primary)",
                                    aparencia: { linhaBorda: "tracejada" },
                                }} />
                            </div>}

                    </ViewportPortal>}
                    {presence && <MindMapRemoteOverlay document={document} participants={presence.participants} self={presence.self} />}
                </ReactFlow>

                {canEdit && (
                    <div className={styles.tools} role="group" aria-label="Ferramentas do mapa">
                        <button className={styles.iconButton} type="button" title="Selecionar" aria-label="Selecionar"
                            aria-pressed={!panMode && !tool && !linkSource} onClick={() => { setPanMode(false); setTool(null); setLinkSource(null); setShapeMenu(false); }}><MousePointer2 size={17} /></button>
                        <button className={styles.iconButton} type="button" title="Mover canvas" aria-label="Mover canvas"
                            aria-pressed={panMode} onClick={() => { setPanMode(true); setSelection(emptySelection()); setLinkSource(null); setTool(null); setShapeMenu(false); }}><Hand size={17} /></button>
                        <span aria-hidden="true" className={styles.separator} />
                        <button type="button" className={styles.iconButton} title="Desfazer (Ctrl/⌘+Z)" aria-label="Desfazer"
                            disabled={!editing?.canUndo} onClick={editing?.undo}><Undo2 size={17} /></button>
                        <button type="button" className={styles.iconButton} title="Refazer (Ctrl/⌘+Shift+Z)" aria-label="Refazer"
                            disabled={!editing?.canRedo} onClick={editing?.redo}><Redo2 size={17} /></button>
                        <button className={styles.iconButton} type="button" title={document.noCentralId ? "Adicionar ramificação" : "Inserir nó central"}
                            aria-label={document.noCentralId ? "Adicionar ramificação" : "Inserir nó central"}
                            disabled={panMode || connectionLimit || document.nos.length >= mindMapLimits.nodes}
                            onClick={() => document.noCentralId ? addBranch() : changeTool("central")}><GitBranchPlus size={18} /></button>
                        <button type="button" className={styles.iconButton} aria-label="Formas geométricas" title="Formas geométricas"
                            aria-pressed={Boolean(shapeTool)} aria-expanded={shapeMenu}
                            onClick={() => setShapeMenu(value => !value)}><Shapes size={17} /></button>
                        {shapeMenu && <div className={styles.shapeMenu} role="group" aria-label="Escolher forma">
                            {(Object.keys(shapeNames) as (keyof typeof shapeNames)[]).map(name =>
                                <button key={name} type="button" className={`${styles.iconButton} ${styles.shapeChoice}`}
                                    title={shapeNames[name]} aria-pressed={tool === name} onClick={() => changeTool(name)}>
                                    <span className={styles.shapeGlyph}><MindMapShape node={{
                                        id: name, estilo: name, tipo: "forma", texto: "", x: 0, y: 0, largura: 36, altura: 22,
                                        corBorda: "var(--color-primary)",
                                    }} /></span>
                                    {shapeNames[name]}
                                </button>
                            )}
                        </div>}
                        {([["texto", "Texto livre", Type], ["nota", "Nota adesiva", StickyNote], ["linha", "Linha livre", Minus],
                            ["seta", "Seta livre", ArrowUpRight]] as const).map(([name, label, Icon]) =>
                            <button key={name} type="button" className={styles.iconButton} title={label} aria-label={label}
                                aria-pressed={tool === name} onClick={() => changeTool(name)}><Icon size={17} /></button>)}
                        <button className={styles.iconButton} type="button" title="Propriedades da seleção"
                            aria-label="Propriedades da seleção" aria-pressed={showInspector} disabled={!inspectedId}
                            onClick={() => setHiddenInspector(showInspector ? inspectedId ?? null : null)}><SlidersHorizontal size={17} /></button>
                        <button className={styles.iconButton} type="button" title="Editar nó" aria-label="Editar nó"
                            disabled={!selectedNode || panMode} onClick={() => selectedNode && focusText(selectedNode.id)}><Pencil size={17} /></button>
                        <button className={styles.iconButton} type="button" title="Criar conexão personalizada" aria-label="Criar conexão personalizada"
                            disabled={!selectedNode || panMode || connectionLimit} aria-pressed={linkSource !== null}
                            onClick={() => setLinkSource(linkSource ? null : selectedNode?.id ?? null)}><Link2 size={18} /></button>
                        <button className={styles.iconButton} type="button" title="Excluir seleção" aria-label="Excluir seleção"
                            disabled={panMode || !canDelete}
                            onClick={removeSelection}><Trash2 size={17} /></button>
                        <label className={styles.layoutControl} title={organizing ? "Organizando…" : "Organizar mapa"}>
                            <Workflow size={17} aria-hidden="true" />
                            <select aria-label="Organizar mapa" value=""
                                disabled={organizing || document.nos.filter(node => node.tipo === "central" || node.tipo === "secundario").length < 2}
                                onChange={event => {
                                    const mode = layoutModes.find(item => item.key === event.target.value);
                                    if (mode) void organize(mode.key);
                                }}>
                                <option value="" disabled>{organizing ? "Organizando…" : "Organizar mapa"}</option>
                                {layoutModes.map(mode => <option key={mode.key} value={mode.key}>{mode.label}</option>)}
                            </select>
                        </label>
                    </div>
                )}
                {tool && <p className={styles.canvasHint} role="status">
                    {shapeTool ? `${shapeNames[shapeTool]}. ` : ""}Clique ou arraste para inserir. Esc cancela.
                </p>}
                {linkSource && <p className={styles.canvasHint} role="status">Selecione o nó de destino da conexão.</p>}
            </div>

            {showInspector && selectedNode && (
                <MindMapInspector key={selectedNode.id} node={selectedNode}
                    edit={canInteract && !remotelyLocked.has(selectedNode.id)} inline={textId === selectedNode.id}
                    editText={() => focusText(selectedNode.id)}
                    onLease={active => presence?.lease(active ? selectedNode.id : null)}
                    onUpdate={(update, group) => onChange?.(current => {
                        const next = updateMindMapNode(current, selectedNode.id, update);
                        return next === current ? current : { ...next, schemaVersion: 2 };
                    }, group)}
                    onEndGroup={group => editing?.endGroup(group)}
                    actions={editing && <CanvasOrderActions duplicate={() => paste(copyCanvasItems(document, selection.nodes, selection.edges))}
                        order={action => onChange?.(current => orderCanvasItems(current, selection.nodes, selection.edges, action))} />}
                    onClose={() => canEdit ? setHiddenInspector(selectedNode.id) : setSelection(emptySelection())} />
            )}
            {showInspector && selectedEdge && <EdgeProperties edge={selectedEdge} onLease={active => presence?.lease(active ? selectedEdge.id : null)} update={onChange && !remotelyLocked.has(selectedEdge.id)
                ? (patch, group) => updateEdge(selectedEdge.id, patch, group) : undefined}
                close={() => canEdit ? setHiddenInspector(selectedEdge.id) : setSelection(emptySelection())} detach={detach}
                endGroup={group => editing?.endGroup(group)} />}
            {editing && (selection.nodes.size > 0 || selection.edges.size > 0) && !(showInspector && selectedNode) && <div className={styles.orderTray}>
                <CanvasOrderActions duplicate={() => paste(copyCanvasItems(document, selection.nodes, selection.edges))}
                    order={action => onChange?.(current => orderCanvasItems(current, selection.nodes, selection.edges, action))} />
            </div>}
        </section>
        </MindMapCanvasActions.Provider>
    );
}
