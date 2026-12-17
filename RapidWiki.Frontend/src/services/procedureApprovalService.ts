import { api } from "@/api/api";

export interface ProcedureApprovalState {
    versao: number;
    situacao: "SemRascunho" | "Rascunho" | "EmAprovacao" | "Aprovada" | "Reprovada";
    parecer: string | null;
    departamentos: { id: string; nome: string; aprovado: boolean; aprovacaoAutomatica: boolean }[];
    podeEnviar: boolean;
    podeDecidir: boolean;
    podePublicar: boolean;
}

const path = (id: string) => `/procedimento/${id}/aprovacao`;

export async function getProcedureApproval(id: string, signal: AbortSignal) {
    return (await api.get<ProcedureApprovalState>(path(id), { signal })).data;
}

export async function sendProcedureForApproval(id: string, versao: number) {
    return (await api.post<ProcedureApprovalState>(`${path(id)}/enviar`, { versao })).data;
}

export async function decideProcedureApproval(id: string, versao: number, aprovar: boolean, parecer?: string) {
    return (await api.post<ProcedureApprovalState>(`${path(id)}/decisao`, { versao, aprovar, parecer })).data;
}

export async function publishApprovedProcedure(id: string, versao: number) {
    await api.post(`${path(id)}/publicar`, { versao });
}
