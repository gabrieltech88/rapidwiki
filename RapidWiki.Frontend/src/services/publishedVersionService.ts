import { api } from "@/api/api";
import type { MindMapDocument } from "@/types/MindMap";

export type VersionSummary = {
    numero: number;
    publicadoEm: string | null;
    publicador: string | null;
    capturadoEm: string | null;
    legado: boolean;
};
export type PublishedVersion = {
    publicacao: VersionSummary;
    titulo: string;
    descricao: string;
    conteudo: string;
    mapa: MindMapDocument | null;
};

export async function listPublishedVersions(path: string, before: number | undefined, signal: AbortSignal) {
    return (await api.get<VersionSummary[]>(path, { signal, params: { antesDe: before } })).data;
}

export async function getPublishedVersion(path: string, number: number, signal: AbortSignal) {
    return (await api.get<PublishedVersion>(`${path}/${number}`, { signal })).data;
}
