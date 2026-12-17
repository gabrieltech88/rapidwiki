import { api } from "@/api/api";
import type { NoticeCategory } from "@/types/NoticeCategory";

const path = "/administracao/categorias-avisos";

export async function listNoticeCategories(signal: AbortSignal) {
    const { data } = await api.get<NoticeCategory[]>(path, { signal });
    return data;
}

export async function saveNoticeCategory(nome: string, id?: string) {
    const response = id
        ? await api.put<NoticeCategory>(`${path}/${id}`, { nome })
        : await api.post<NoticeCategory>(path, { nome });
    return response.data;
}

export async function setNoticeCategoryStatus(id: string, ativa: boolean) {
    const { data } = await api.put<NoticeCategory>(`${path}/${id}/status`, { ativa });
    return data;
}

export async function deleteNoticeCategory(id: string) {
    await api.delete(`${path}/${id}`);
}
