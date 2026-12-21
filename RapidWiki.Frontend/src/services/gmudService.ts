import axios from "axios";

import { api } from "@/api/api";
import { downloadBlob, getDownloadFileName } from "@/lib/download";

import type {
    GmudDetalhe,
    GmudFiltros,
    GmudFormulario,
    GmudListItem,
    GmudPagina,
    GmudRegra,
    ResultadoGmud,
    StatusAvaliacao,
    StatusPassoGmud,
    StatusValidacao,
    TipoOcorrencia,
    UsuarioGmud,
} from "@/types/Gmud";

const BASE = "/gmud";

interface GetGmudsResponse {
    items: GmudListItem[];
    page: number;
    pageSize: number;
    totalItems: number;
}

interface ProblemDetails {
    title?: string;
    detail?: string;
    regras?: GmudRegra[];
}

/** Erro de uma operação de GMUD com a mensagem da API e, no 422, as regras avaliadas. */
export class GmudApiError extends Error {
    readonly status?: number;
    readonly regras: GmudRegra[];

    constructor(message: string, status?: number, regras: GmudRegra[] = []) {
        super(message);
        this.name = "GmudApiError";
        this.status = status;
        this.regras = regras;
    }
}

function paraGmudApiError(error: unknown, fallback: string): GmudApiError {
    if (axios.isAxiosError<ProblemDetails>(error)) {
        const status = error.response?.status;
        const data = error.response?.data;

        if (status === 422) {
            return new GmudApiError(data?.title ?? fallback, status, data?.regras ?? []);
        }

        if (status === 403) {
            return new GmudApiError(data?.detail || "Você não tem permissão para esta ação.", status);
        }

        return new GmudApiError(data?.detail || data?.title || fallback, status);
    }

    return new GmudApiError(fallback);
}

async function executar<T>(operacao: () => Promise<T>, fallback: string): Promise<T> {
    try {
        return await operacao();
    } catch (error) {
        if (axios.isCancel(error)) {
            throw error;
        }

        throw paraGmudApiError(error, fallback);
    }
}

export function getGmuds(filtros: GmudFiltros, signal?: AbortSignal): Promise<GmudPagina> {
    return executar(async () => {
        const { data } = await api.get<GetGmudsResponse>(`${BASE}/get_gmuds`, {
            params: {
                page: filtros.page,
                search: filtros.search?.trim() || undefined,
                status: filtros.status,
                tipo: filtros.tipo,
                ambiente: filtros.ambiente,
                departamentoImpactadoId: filtros.departamentoImpactadoId,
                de: filtros.de,
                ate: filtros.ate,
            },
            signal,
        });

        return { ...data, totalPages: Math.max(1, Math.ceil(data.totalItems / data.pageSize)) };
    }, "Não foi possível carregar as GMUDs.");
}

export function getGmud(id: string, signal?: AbortSignal): Promise<GmudDetalhe> {
    return executar(async () => {
        const { data } = await api.get<GmudDetalhe>(`${BASE}/get_gmud_by_id/${id}`, { signal });
        return data;
    }, "Não foi possível carregar a GMUD.");
}

export function getUsuariosGmud(signal?: AbortSignal): Promise<UsuarioGmud[]> {
    return executar(async () => {
        const { data } = await api.get<UsuarioGmud[]>(`${BASE}/get_usuarios`, { signal });
        return data;
    }, "Não foi possível carregar os usuários.");
}

export function getAmbientesGmud(signal?: AbortSignal, historico = false): Promise<string[]> {
    return executar(async () => {
        const { data } = await api.get<string[]>(`${BASE}/get_ambientes`, { signal, params: { historico } });
        return data;
    }, "Não foi possível carregar os ambientes.");
}

export function createGmud(formulario: GmudFormulario, gmudOrigemId?: string): Promise<string> {
    return executar(async () => {
        const { data } = await api.post<string>(`${BASE}/create_gmud`, { ...formulario, gmudOrigemId });
        return data;
    }, "Não foi possível criar a GMUD.");
}

export function updateGmud(id: string, formulario: GmudFormulario): Promise<void> {
    return executar(async () => {
        await api.put(`${BASE}/update_gmud`, { ...formulario, id });
    }, "Não foi possível salvar a GMUD.");
}

export function deleteGmud(id: string): Promise<void> {
    return executar(async () => {
        await api.delete(`${BASE}/delete_gmud/${id}`);
    }, "Não foi possível excluir a GMUD.");
}

function post(caminho: string, corpo: unknown, fallback: string): Promise<void> {
    return executar(async () => {
        await api.post(`${BASE}/${caminho}`, corpo);
    }, fallback);
}

function put(caminho: string, corpo: unknown, fallback: string): Promise<void> {
    return executar(async () => {
        await api.put(`${BASE}/${caminho}`, corpo);
    }, fallback);
}

export const enviarGmud = (id: string) =>
    post(`${id}/enviar`, undefined, "Não foi possível enviar a GMUD.");

export const aprovarEmergencialGmud = (id: string, parecer: string) =>
    post(`${id}/aprovar`, { parecer: parecer.trim() || null }, "Não foi possível registrar a aprovação.");

export const cancelarGmud = (id: string, motivo: string) =>
    post(`${id}/cancelar`, { motivo }, "Não foi possível cancelar a GMUD.");

export const iniciarExecucaoGmud = (id: string) =>
    post(`${id}/iniciar_execucao`, undefined, "Não foi possível iniciar a execução.");

export const registrarPassoGmud = (id: string, passoId: string, status: StatusPassoGmud) =>
    put(`${id}/passos/${passoId}`, { status }, "Não foi possível registrar o passo.");

export const registrarComunicacaoGmud = (id: string, comunicacaoId: string, enviada: boolean) =>
    put(`${id}/comunicacoes/${comunicacaoId}`, { enviada }, "Não foi possível registrar a comunicação.");

export const registrarValidacaoGmud = (id: string, status: StatusValidacao, observacao: string) =>
    put(`${id}/validacao`, { status, observacao: observacao.trim() || null }, "Não foi possível registrar a validação.");

export const registrarAvaliacaoGmud = (id: string, status: StatusAvaliacao, comentario: string) =>
    put(`${id}/avaliacao`, { status, comentario }, "Não foi possível registrar o comentário.");

export const encerrarExecucaoGmud = (id: string, fimReal: string, resultado: ResultadoGmud, observacoes: string) =>
    post(`${id}/encerrar_execucao`, { fimReal, resultado, observacoes }, "Não foi possível encerrar a execução.");

export const registrarOcorrenciaGmud = (id: string, tipo: TipoOcorrencia, descricao: string, departamentoId: string | null) =>
    post(`${id}/ocorrencias`, { tipo, descricao, departamentoId }, "Não foi possível registrar a ocorrência.");

export async function downloadGmudPdf(id: string, signal: AbortSignal): Promise<void> {
    const response = await api.get<Blob>(BASE + "/" + encodeURIComponent(id) + "/pdf", {
        responseType: "blob",
        signal,
    });

    if (response.data.type !== "application/pdf" || response.data.size === 0) {
        throw new Error("A API não retornou um PDF válido.");
    }

    downloadBlob(response.data, getDownloadFileName(response.headers["content-disposition"], "gmud.pdf"));
}
