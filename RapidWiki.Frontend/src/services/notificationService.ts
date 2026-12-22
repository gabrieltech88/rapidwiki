import { api } from "@/api/api";
import type { NotificationPage } from "@/types/Notification";

const endpoint = "/notifications";

export async function listNotifications(page: number, size: number, signal: AbortSignal) {
    const { data } = await api.get<NotificationPage>(endpoint, { params: { page, size }, signal });
    return data;
}

export async function markNotificationRead(id: string) {
    await api.put(`${endpoint}/${id}/read`);
}

export async function markAllNotificationsRead() {
    await api.put(`${endpoint}/read-all`);
}

export async function openNotification(id: string) {
    const { data } = await api.put<{ path: string }>(`${endpoint}/${id}/open`);
    return data.path;
}
