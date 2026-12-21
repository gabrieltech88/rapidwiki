import { useEffect, useRef, useState } from "react";
import type { NodeChange } from "@xyflow/react";

import type { MapPreview } from "@/hooks/useMindMapCollaboration";
import { canvasCoordinate } from "@/lib/mind-map-document";
import type { MindMapDocument, MindMapNode } from "@/types/MindMap";
import { applyMindMapGeometry, type FlowMindMapNode } from "./mindMapFlow";

type Change = NodeChange<FlowMindMapNode>;
type Guide = { axis: "x" | "y"; at: number; from: number; to: number };
const empty = { changes: [] as Change[], guides: [] as Guide[] };

function align(nodes: MindMapNode[], changes: Change[], zoom: number) {
    const positions = changes.filter(change => change.type === "position");
    const moving = new Set(positions.map(change => change.id));
    const first = positions[0];
    const anchor = nodes.find(node => node.id === first?.id);
    if (!first?.position || !anchor) return { changes, guides: [] };
    const point = first.position;
    const guides: Guide[] = [];
    const offset = { x: 0, y: 0 };

    for (const axis of ["x", "y"] as const) {
        const cross = axis === "x" ? "y" : "x";
        const size = axis === "x" ? "largura" : "altura";
        const span = axis === "x" ? "altura" : "largura";
        const anchorStart = point[cross], anchorEnd = anchorStart + anchor[span];
        let closest = 6 / zoom;
        let guide: Guide | undefined;
        for (const node of nodes) {
            if (moving.has(node.id) || Math.max(node[cross] - anchorEnd, anchorStart - node[cross] - node[span]) > 170 / zoom) continue;
            for (const step of [0, .5, 1]) {
                const at = node[axis] + Math.round(node[size] * step);
                for (const origin of [0, .5, 1]) {
                    const distance = at - point[axis] - Math.round(anchor[size] * origin);
                    if (Math.abs(distance) >= closest) continue;
                    closest = Math.abs(distance);
                    offset[axis] = distance;
                    guide = { axis, at, from: Math.min(anchorStart, node[cross]) - 10 / zoom,
                        to: Math.max(anchorEnd, node[cross] + node[span]) + 10 / zoom };
                }
            }
        }
        if (guide) guides.push(guide);
    }

    return { guides, changes: changes.map(change => change.type === "position" && change.position
        ? { ...change, position: { x: change.position.x + offset.x, y: change.position.y + offset.y } } : change) };
}

export function useMindMapGeometry(document: MindMapDocument,
    changeDocument: ((update: (current: MindMapDocument) => MindMapDocument) => void) | undefined,
    sendPreview?: (nodes: MapPreview[]) => void,
    locked?: ReadonlySet<string>,
    onConflict?: () => void,
) {
    const [view, setView] = useState(empty);
    const pending = useRef(new Map<string, Change>());
    const frame = useRef(0);
    const active = useRef<"drag" | "resize" | null>(null);
    const ignoreSnap = useRef(false);
    const baseline = useRef(new Map<string, MindMapNode>());
    useEffect(() => () => {
        cancelAnimationFrame(frame.current);
        sendPreview?.([]);
    }, [sendPreview]);

    function updateHold(event: { altKey: boolean }) { ignoreSnap.current = event.altKey; }

    function handle(changes: Change[], zoom: number) {
        if (!changeDocument) return;
        const startsResize = changes.some(change => change.type === "dimensions" && change.resizing === true);
        const startsDrag = changes.some(change => change.type === "position" && change.dragging === true);
        const ends = changes.some(change => (change.type === "position" && change.dragging === false) ||
            (change.type === "dimensions" && change.resizing === false));
        const geometry = changes.filter(change => (change.type === "position" && change.position) ||
            (change.type === "dimensions" && change.setAttributes && change.dimensions));
        if ((startsResize || startsDrag) && !active.current) {
            active.current = startsResize ? "resize" : "drag";
            baseline.current = new Map(document.nos.map(node => [node.id, node]));
        }
        if (!active.current) {
            if (geometry.length) changeDocument(current => applyMindMapGeometry(current, geometry));
            return;
        }

        for (const change of geometry) pending.current.set(`${change.type}:${change.id}`, change);
        function project() {
            const updates = [...pending.current.values()];
            return active.current === "drag" && !ignoreSnap.current
                ? align(document.nos, updates, zoom) : { changes: updates, guides: [] };
        }

        if (ends) {
            cancelAnimationFrame(frame.current);
            const result = project();
            pending.current.clear();
            active.current = null;
            setView(empty);
            sendPreview?.([]);
            const initial = baseline.current;
            const conflicts = (current: MindMapDocument) => {
                const nodes = new Map(current.nos.map(node => [node.id, node]));
                return result.changes.some(change => {
                    const before = initial.get(change.id);
                    const now = nodes.get(change.id);
                    if (!before || !now || locked?.has(change.id)) return true;
                    return change.type === "position" ? before.x !== now.x || before.y !== now.y
                        : before.largura !== now.largura || before.altura !== now.altura;
                });
            };
            baseline.current = new Map();
            if (conflicts(document)) onConflict?.();
            else changeDocument(current => conflicts(current) ? current : applyMindMapGeometry(current, result.changes));
        } else if (geometry.length) {
            cancelAnimationFrame(frame.current);
            frame.current = requestAnimationFrame(() => {
                const result = project();
                setView(result);
                if (!sendPreview) return;
                const ids = new Set(result.changes.map(change => change.id));
                const preview = applyMindMapGeometry(document, result.changes).nos.filter(node => ids.has(node.id));
                sendPreview(preview.map(node => ({ id: node.id, x: canvasCoordinate(node.x), y: canvasCoordinate(node.y),
                    largura: node.largura, altura: node.altura })));
            });
        }
    }

    return { handle, updateHold, view };
}
