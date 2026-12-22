import { api } from "@/api/api";
import type { GmudCatalog, GmudCatalogInput, GmudCatalogKind, GmudCatalogOption, GmudTipoCatalogo } from "@/types/GmudCatalog";

const adminPath = (tipo: GmudCatalogKind | "tipos") => `/administracao/gmud/${tipo}`;

export async function getGmudCatalog(signal?: AbortSignal) {
    const { data } = await api.get<GmudCatalog>("/gmud/catalogos", { signal });
    return data;
}

export async function listGmudOptions(tipo: GmudCatalogKind, signal?: AbortSignal) {
    const { data } = await api.get<GmudCatalogOption[]>(adminPath(tipo), { signal });
    return data;
}

export async function saveGmudOption(tipo: GmudCatalogKind, input: GmudCatalogInput, id?: string) {
    const path = adminPath(tipo);
    const { data } = id
        ? await api.put<GmudCatalogOption>(`${path}/${id}`, input)
        : await api.post<GmudCatalogOption>(path, input);
    return data;
}

export async function setGmudOptionStatus(tipo: GmudCatalogKind, id: string, ativa: boolean) {
    const { data } = await api.put<GmudCatalogOption>(`${adminPath(tipo)}/${id}/status`, { ativa });
    return data;
}

export async function deleteGmudOption(tipo: GmudCatalogKind, id: string) {
    await api.delete(`${adminPath(tipo)}/${id}`);
}

export async function listGmudTypes(signal?: AbortSignal) {
    const { data } = await api.get<GmudTipoCatalogo[]>(adminPath("tipos"), { signal });
    return data;
}

export async function updateGmudType(id: string, nome: string, descricao: string) {
    const { data } = await api.put<GmudTipoCatalogo>(`${adminPath("tipos")}/${id}`, { nome, descricao });
    return data;
}

export async function setGmudTypeStatus(id: string, ativa: boolean) {
    const { data } = await api.put<GmudTipoCatalogo>(`${adminPath("tipos")}/${id}/status`, { ativa });
    return data;
}
