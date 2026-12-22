export type MindMapPort = "topo" | "direita" | "base" | "esquerda";
export type MindMapNodeStyle = "retangular" | "arredondado" | "quadrado" | "circulo" | "elipse" |
    "losango" | "triangulo" | "hexagono" | "paralelogramo" | "cilindro" | "documento" | "terminador";

export interface CanvasPoint { x: number; y: number }

export interface MindMapAppearance {
    espessuraBorda?: number | null;
    linhaBorda?: MindMapConnection["linha"];
    opacidade?: number | null;
    fonte?: number | null;
    alinhamento?: "esquerda" | "centro" | "direita" | null;
    negrito?: boolean | null;
    italico?: boolean | null;
    sublinhado?: boolean | null;
}

export interface MindMapNode {
    id: string;
    tipo: "central" | "secundario" | "forma" | "texto" | "nota";
    texto: string;
    x: number;
    y: number;
    largura: number;
    altura: number;
    descricao?: string | null;
    corFundo?: string | null;
    corTexto?: string | null;
    corBorda?: string | null;
    estilo?: MindMapNodeStyle | null;
    procedimentoId?: string | null;
    aparencia?: MindMapAppearance | null;
    ordem?: number | null;
}

export interface MindMapConnection {
    id: string;
    origemId: string | null;
    destinoId: string | null;
    origemLivre?: CanvasPoint | null;
    destinoLivre?: CanvasPoint | null;
    pontoTrajeto?: CanvasPoint | null;
    tipo: "ramificacao" | "personalizada";
    pontoOrigem?: MindMapPort | null;
    pontoDestino?: MindMapPort | null;
    linha?: "continua" | "tracejada" | "pontilhada" | null;
    cor?: string | null;
    espessura?: number | null;
    rotulo?: string | null;
    marcador?: "nenhum" | "seta" | "setaDupla" | null;
    trajeto?: "reto" | "curvo" | "ortogonal" | "suave" | null;
    opacidade?: number | null;
    setaInicial?: boolean | null;
    setaFinal?: boolean | null;
    ordem?: number | null;
}

export interface MindMapDocument {
    schemaVersion: 1 | 2;
    noCentralId: string | null;
    nos: MindMapNode[];
    conexoes: MindMapConnection[];
    visual?: { direcao: "direita" | "esquerda" | "abaixo" | "acima" | null } | null;
}

export interface MindMapDetails {
    titulo: string;
    descricao: string;
    departamentosIds: string[];
}

export interface MindMapData extends MindMapDetails {
    nivelMinimo?: number;
    conteudo: MindMapDocument;
}

export interface MindMapItem {
    id: string;
    titulo: string;
    descricao: string;
    autor: { id: string; nome: string };
    criadoEm: string;
    atualizadoEm: string;
    versaoPublicada: number;
}

export interface MindMapPage {
    items: MindMapItem[];
    page: number;
    pageSize: number;
    totalItems: number;
}

export interface PublishedMindMap {
    mapa: MindMapItem;
    departamentosIds: string[];
    conteudo: MindMapDocument;
}

export interface MindMapRevision {
    revisaoId: string;
    versao: number;
}

export interface MindMapDraft extends MindMapData {
    revisaoId: string;
    editorId: string;
    criadoEm: string;
    atualizadoEm: string;
}

export interface EditableMindMap {
    id: string;
    versao: number;
    versaoPublicada: number;
    publicado: PublishedMindMap | null;
    rascunho: MindMapDraft | null;
}
