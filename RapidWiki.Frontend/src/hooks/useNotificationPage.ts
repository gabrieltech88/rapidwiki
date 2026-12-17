import { isAxiosError } from "axios";
import { useEffect, useState } from "react";

import { useNotifications } from "@/contexts/NotificationsContext";
import { listNotifications } from "@/services/notificationService";
import type { NotificationPage } from "@/types/Notification";

type Result = { data: NotificationPage; error?: never } | { data?: never; error: string };

export function useNotificationPage(page: number, size: number, enabled = true) {
    const { revision } = useNotifications();
    const [snapshot, setSnapshot] = useState<{ page: number; size: number; revision: number; result: Result }>();

    useEffect(() => {
        if (!enabled) return;
        const controller = new AbortController();
        void listNotifications(page, size, controller.signal).then(
            (data) => {
                if (!controller.signal.aborted) setSnapshot({ page, size, revision, result: { data } });
            },
            (error: unknown) => {
                if (controller.signal.aborted) return;
                const status = isAxiosError(error) ? error.response?.status : undefined;
                const message = status === 401 || status === 403
                    ? "A sessão não tem acesso à central de notificações."
                    : "Não foi possível carregar as notificações.";
                setSnapshot({ page, size, revision, result: { error: message } });
            },
        );
        return () => controller.abort();
    }, [enabled, page, size, revision]);

    const current = enabled && snapshot?.page === page && snapshot.size === size && snapshot.revision === revision ? snapshot : undefined;
    return { data: current?.result.data, error: current?.result.error };
}
