import { api } from "@/api/api";

export type ContentKind = "procedimentos" | "mapas-mentais" | "arquivos";

interface ContentVisibility {
    nivelMinimo: number;
    nivelMaximo: number;
    podeAlterar: boolean;
}

export async function getContentVisibility(tipo: ContentKind, id: string, signal: AbortSignal) {
    const response = await api.get<ContentVisibility>(`/conteudo/${tipo}/${id}/visibilidade`, { signal });
    return response.data;
}

export async function saveContentVisibility(tipo: ContentKind, id: string, nivelMinimo: number) {
    const response = await api.put<ContentVisibility>(`/conteudo/${tipo}/${id}/visibilidade`, { nivelMinimo });
    return response.data;
}
