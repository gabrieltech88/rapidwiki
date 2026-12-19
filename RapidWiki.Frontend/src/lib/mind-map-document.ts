import shapes from "./mind-map-shapes.json";
import type { CanvasPoint, MindMapConnection, MindMapDocument, MindMapNode, MindMapNodeStyle, MindMapPort } from "@/types/MindMap";

// UUID v4 identifiers are also needed on HTTP origins where randomUUID is unavailable.
export function createMindMapId(): string {
    if (typeof crypto.randomUUID === "function") return crypto.randomUUID();

    const bytes = crypto.getRandomValues(new Uint8Array(16));
    bytes[6] = (bytes[6] & 0x0f) | 0x40;
    bytes[8] = (bytes[8] & 0x3f) | 0x80;
    const hex = Array.from(bytes, byte => byte.toString(16).padStart(2, "0")).join("");
    return [hex.slice(0, 8), hex.slice(8, 12), hex.slice(12, 16), hex.slice(16, 20), hex.slice(20)].join("-");
}

export const mindMapLimits = {
    nodes: 300,
    connections: 900,
    position: 100000,
    minSize: 16,
    maxSize: 4096,
};

export const mindMapPorts = ["topo", "direita", "base", "esquerda"] as const;

export function shapePort(style: MindMapNodeStyle | null | undefined, port: MindMapPort): { left: string; top: string } {
    // Intersections with the horizontal and vertical axes of the normalized SVG.
    const coordinate = shapes[style ?? "arredondado"].ports[mindMapPorts.indexOf(port)];
    return port === "topo" || port === "base"
        ? { left: "50%", top: `${coordinate}%` }
        : { left: `${coordinate}%`, top: "50%" };
}


export function mindMapPortPoint(node: MindMapNode, port: MindMapPort): CanvasPoint {
    const { left, top } = shapePort(node.estilo, port);
    return { x: canvasCoordinate(node.x + node.largura * parseFloat(left) / 100),
        y: canvasCoordinate(node.y + node.altura * parseFloat(top) / 100) };
}

export function createMindMapDocument(title: string, blank = false): MindMapDocument {
    if (blank) return { schemaVersion: 2, noCentralId: null, nos: [], conexoes: [] };
    const central: MindMapNode = {
        id: createMindMapId(), tipo: "central", texto: title,
        x: 0, y: 0, largura: 220, altura: 92, estilo: "arredondado",
    };
    return { schemaVersion: 1, noCentralId: central.id, nos: [central], conexoes: [] };
}

export function updateMindMapNode(document: MindMapDocument, id: string, update: Partial<MindMapNode>): MindMapDocument {
    const node = document.nos.find(item => item.id === id);
    if (!node || Object.entries(update).every(([key, value]) => node[key as keyof MindMapNode] === value)) {
        return document;
    }
    return { ...document, nos: document.nos.map(item => item.id === id ? { ...item, ...update } : item) };
}

export function addMindMapBranch(document: MindMapDocument, parent: MindMapNode, id: string, connectionId: string) {
    const siblings = document.conexoes.filter(edge => edge.tipo === "ramificacao" && edge.origemId === parent.id).length;
    const x = parent.x + parent.largura + 100;
    const initialY = parent.y + siblings * 110;
    let y = initialY > mindMapLimits.position ? parent.y - (siblings + 1) * 110 : initialY;
    if (y < -mindMapLimits.position) y = parent.y;

    const node: MindMapNode = {
        id, tipo: "secundario", texto: "Novo nó",
        x: x > mindMapLimits.position ? parent.x - 280 : x, y,
        largura: 180, altura: 76, estilo: "arredondado",
    };
    const edge: MindMapConnection = {
        id: connectionId, origemId: parent.id, destinoId: id, tipo: "ramificacao",
        pontoOrigem: x > mindMapLimits.position ? "esquerda" : "direita",
        pontoDestino: x > mindMapLimits.position ? "direita" : "esquerda",
    };
    return { ...document, nos: [...document.nos, node], conexoes: [...document.conexoes, edge] };
}

export function removeMindMapBranch(document: MindMapDocument, id: string): MindMapDocument {
    if (!document.nos.some(node => node.id === id)) return document;

    const removesCenter = id === document.noCentralId;
    const removed = new Set<string>([id]);
    const pending = [id];
    while (pending.length) {
        const parent = pending.pop();
        for (const edge of document.conexoes) {
            if (edge.tipo === "ramificacao" && edge.origemId === parent && edge.destinoId && !removed.has(edge.destinoId)) {
                removed.add(edge.destinoId);
                pending.push(edge.destinoId);
            }
        }
    }

    return {
        ...document,
        schemaVersion: removesCenter ? 2 : document.schemaVersion,
        noCentralId: removesCenter ? null : document.noCentralId,
        nos: document.nos.filter(node => !removed.has(node.id)),
        conexoes: document.conexoes.filter(edge => !removed.has(edge.origemId ?? "") && !removed.has(edge.destinoId ?? "")),
    };
}

export const shapeNames = {
    retangular: "Retângulo", arredondado: "Retângulo arredondado", quadrado: "Quadrado",
    circulo: "Círculo", elipse: "Elipse", losango: "Losango", triangulo: "Triângulo",
    hexagono: "Hexágono", paralelogramo: "Paralelogramo", cilindro: "Cilindro",
    documento: "Documento", terminador: "Terminador",
} as const;

export const stickyColors = {
    Amarelo: "#fef3a8", Azul: "#bfdbfe", Verde: "#bbf7d0", Rosa: "#fbcfe8",
    Roxo: "#ddd6fe", Laranja: "#fed7aa", Cinza: "#e2e8f0",
};

export function canvasCoordinate(value: number) {
    return Math.round(Math.max(-mindMapLimits.position, Math.min(mindMapLimits.position, value)));
}

export function addCanvasNode(document: MindMapDocument, tool: "central" | "texto" | "nota" | keyof typeof shapeNames,
    position: CanvasPoint, size?: { width: number; height: number }, id = createMindMapId()): MindMapDocument {
    if (document.nos.length >= mindMapLimits.nodes || (tool === "central" && document.noCentralId)) return document;
    const tipo = tool === "central" || tool === "texto" || tool === "nota" ? tool : "forma";
    const locked = tool === "quadrado" || tool === "circulo";
    const largura = size?.width ?? (tool === "texto" ? 220 : locked ? 140 : 168);
    const altura = locked ? largura : size?.height ?? (tool === "nota" ? 145 : tool === "texto" ? 62 : 100);
    return {
        ...document, schemaVersion: 2, noCentralId: tipo === "central" ? id : document.noCentralId,
        nos: [...document.nos, {
            id, tipo, texto: tipo === "central" ? "Nó central" : tipo === "texto" ? "Texto" : "",
            x: canvasCoordinate(position.x), y: canvasCoordinate(position.y), largura, altura,
            estilo: tipo === "forma" ? tool as keyof typeof shapeNames : undefined,
            corFundo: tipo === "nota" ? stickyColors.Amarelo : undefined,
            corTexto: tipo === "nota" ? "#172554" : undefined,
        }],
    };
}

export interface CanvasClipboard {
    nodes: MindMapNode[];
    edges: MindMapConnection[];
}

export function copyCanvasItems(document: MindMapDocument, selectedNodes: Set<string>, selectedEdges: Set<string>): CanvasClipboard {
    return {
        nodes: document.nos.filter(node => selectedNodes.has(node.id)),
        edges: document.conexoes.flatMap(edge => {
            const keepOrigin = edge.origemId && selectedNodes.has(edge.origemId);
            const keepTarget = edge.destinoId && selectedNodes.has(edge.destinoId);
            if (keepOrigin && keepTarget) return [edge];
            if (!selectedEdges.has(edge.id)) return [];

            const origin = edge.origemId && !keepOrigin ? document.nos.find(node => node.id === edge.origemId) : undefined;
            const target = edge.destinoId && !keepTarget ? document.nos.find(node => node.id === edge.destinoId) : undefined;
            return [{
                ...edge,
                ...(origin ? { origemId: null, pontoOrigem: null, origemLivre: mindMapPortPoint(origin, edge.pontoOrigem ?? "direita") } : {}),
                ...(target ? { destinoId: null, pontoDestino: null, destinoLivre: mindMapPortPoint(target, edge.pontoDestino ?? "esquerda") } : {}),
            }];
        }),
    };
}

export function pasteCanvasItems(document: MindMapDocument, clipboard: CanvasClipboard, ids: Map<string, string>): MindMapDocument {
    if (document.nos.length + clipboard.nodes.length > mindMapLimits.nodes ||
        document.conexoes.length + clipboard.edges.length > mindMapLimits.connections) return document;

    const translate = (point: CanvasPoint) => ({ x: canvasCoordinate(point.x + 36), y: canvasCoordinate(point.y + 36) });
    // The copied tree has no official root. Keep the connectors and treat the copy as free elements.
    const nodes = clipboard.nodes.map(node => ({
        ...node, ...translate(node), id: ids.get(node.id)!,
        tipo: node.tipo === "central" || node.tipo === "secundario" ? "forma" as const : node.tipo,
    }));
    const edges = clipboard.edges.map(edge => ({
        ...edge, id: ids.get(edge.id)!, tipo: "personalizada" as const,
        origemId: edge.origemId ? ids.get(edge.origemId) ?? null : null,
        destinoId: edge.destinoId ? ids.get(edge.destinoId) ?? null : null,
        pontoTrajeto: edge.pontoTrajeto ? translate(edge.pontoTrajeto) : null,
        origemLivre: edge.origemLivre ? translate(edge.origemLivre) : null,
        destinoLivre: edge.destinoLivre ? translate(edge.destinoLivre) : null,
    }));
    return { ...document, schemaVersion: 2, nos: [...document.nos, ...nodes], conexoes: [...document.conexoes, ...edges] };
}

export function orderCanvasItems(document: MindMapDocument, nodes: Set<string>, edges: Set<string>,
    action: "subir" | "descer" | "frente" | "fundo"): MindMapDocument {
    const ordered = [
        ...document.conexoes.map(edge => ({ id: edge.id, ordem: edge.ordem ?? -1, line: true })),
        ...document.nos.map(node => ({ id: node.id, ordem: node.ordem ?? 0, line: false })),
    ].sort((a, b) => a.ordem - b.ordem);
    const selected = (item: typeof ordered[number]) => (item.line ? edges : nodes).has(item.id);
    if (action === "frente" || action === "fundo") {
        ordered.sort((a, b) => (Number(selected(a)) - Number(selected(b))) * (action === "frente" ? 1 : -1));
    } else {
        const step = action === "subir" ? 1 : -1;
        for (let index = step === 1 ? ordered.length - 2 : 1; index >= 0 && index < ordered.length; index -= step) {
            const other = index + step;
            if (other >= 0 && other < ordered.length && selected(ordered[index]) && !selected(ordered[other])) {
                [ordered[index], ordered[other]] = [ordered[other], ordered[index]];
            }
        }
    }
    const order = new Map(ordered.map((item, index) => [item, index]));
    const byId = (line: boolean) => new Map(ordered.filter(item => item.line === line).map(item => [item.id, order.get(item)]));
    const nodeOrder = byId(false);
    const edgeOrder = byId(true);
    return { ...document, schemaVersion: 2,
        nos: document.nos.map(node => ({ ...node, ordem: nodeOrder.get(node.id) })),
        conexoes: document.conexoes.map(edge => ({ ...edge, ordem: edgeOrder.get(edge.id) })),
    };
}
