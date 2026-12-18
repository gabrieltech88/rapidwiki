import { isAxiosError } from "axios";
import { api } from "@/api/api";
import { getOperationError } from "@/api/operationError";
import type { AvisoDetalhe, AvisoInput, HistoricoCiencia, IndicadoresAviso, OpcoesAviso, PaginaAvisos, VersaoAvisoResumo } from "@/types/Aviso";

const path = "/avisos";

export async function listarAvisos(params: URLSearchParams, signal: AbortSignal) {
    const { data } = await api.get<PaginaAvisos>(path, { params, signal });
    return data;
}

export async function obterAviso(id: string, signal: AbortSignal) {
    const { data } = await api.get<AvisoDetalhe>(`${path}/${id}`, { signal });
    return data;
}

export async function obterOpcoesAviso(signal: AbortSignal) {
    const { data } = await api.get<OpcoesAviso>(`${path}/opcoes`, { signal });
    return data;
}

export async function salvarAviso(input: AvisoInput, id?: string) {
    if (id) {
        await api.put(`${path}/${id}`, input);
        return id;
    }
    const { data } = await api.post<{ id: string }>(path, input);
    return data.id;
}

export async function publicarAviso(id: string) {
    await api.post(`${path}/${id}/publicar`);
}

export async function fixarAviso(id: string, fixado: boolean) {
    await api.put(`${path}/${id}/fixacao`, { fixado });
}

export async function excluirAviso(id: string) {
    await api.delete(`${path}/${id}`);
}

export function erroAviso(error: unknown, fallback: string) {
    if (isAxiosError<{ detail?: unknown }>(error)) {
        const status = error.response?.status;
        const detail = error.response?.data?.detail;
        if ((status === 400 || status === 409) && typeof detail === "string") return detail;
    }
    return getOperationError(error, fallback);
}

export async function registrarVisualizacao(id: string, versao: number, signal: AbortSignal) {
    await api.post(`${path}/${id}/versoes/${versao}/visualizar`, undefined, { signal });
}

export async function confirmarCiencia(id: string, versao: number) {
    await api.put(`${path}/${id}/versoes/${versao}/ciencia`);
}

export async function listarVersoesAviso(id: string, signal: AbortSignal) {
    const { data } = await api.get<VersaoAvisoResumo[]>(`${path}/${id}/versoes`, { signal });
    return data;
}

export async function obterIndicadoresAviso(id: string, versao: number, pagina: number, signal: AbortSignal) {
    const { data } = await api.get<IndicadoresAviso>(`${path}/${id}/versoes/${versao}/indicadores`, { signal, params: { pagina } });
    return data;
}

export async function obterHistoricoCiencia(id: string, usuarioId: string, signal: AbortSignal) {
    const { data } = await api.get<HistoricoCiencia>(`${path}/${id}/destinatarios/${usuarioId}/historico`, { signal });
    return data;
}
