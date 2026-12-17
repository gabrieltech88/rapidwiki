import clsx from "clsx";
import { Check, CheckCheck } from "lucide-react";
import { useState } from "react";
import { useNavigate } from "react-router";

import { getOperationError } from "@/api/operationError";
import { notificationPermissions, useNotifications } from "@/contexts/NotificationsContext";
import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";
import { markAllNotificationsRead, markNotificationRead, openNotification } from "@/services/notificationService";
import type { NotificationPage } from "@/types/Notification";

import styles from "./Notifications.module.css";

const dateFormat = new Intl.DateTimeFormat("pt-BR", { dateStyle: "short", timeStyle: "short" });

interface NotificationListProps {
    data?: NotificationPage;
    error?: string;
    onOpen?: () => void;
}

export function NotificationList({ data, error, onOpen }: NotificationListProps) {
    const { can } = useAuth();
    const { refresh } = useNotifications();
    const notify = useToast();
    const navigate = useNavigate();
    const [busy, setBusy] = useState(false);
    const canMark = can(notificationPermissions.mark);

    async function act(action: () => Promise<void>, success?: string) {
        setBusy(true);
        try {
            await action();
            if (success) notify({ type: "success", message: success });
        } catch (error) {
            const message = getOperationError(error, "Não foi possível atualizar a notificação.");
            if (message) notify({ type: "error", message });
        } finally {
            refresh();
            setBusy(false);
        }
    }

    if (error) return (
        <div className={styles.message}>
            <p role="alert">{error}</p>
            <button type="button" className={styles.action} onClick={refresh}>Tentar novamente</button>
        </div>
    );
    if (!data) return <p className={styles.message} role="status">Carregando notificações…</p>;

    return (
        <div>
            {canMark && data.unreadCount > 0 && (
                <div className={styles.actions}>
                    <button type="button" className={styles.action} disabled={busy}
                        onClick={() => void act(markAllNotificationsRead, "Notificações marcadas como lidas.")}>
                        <CheckCheck size={16} aria-hidden="true" /> Marcar todas como lidas
                    </button>
                </div>
            )}
            {data.items.length === 0 ? (
                <p className={styles.message}>Nenhuma notificação nesta página.</p>
            ) : (
                <ul className={styles.items}>
                    {data.items.map((item) => (
                        <li key={item.id} className={clsx(styles.item, !item.isRead && styles.unread)}>
                            <div className={styles.details}>
                                {item.canOpen && canMark ? (
                                    <button type="button" className={styles.subject} disabled={busy}
                                        onClick={() => void act(async () => {
                                            const path = await openNotification(item.id);
                                            onOpen?.();
                                            void navigate(path);
                                        })}>
                                        {item.subject}
                                    </button>
                                ) : <strong>{item.subject}</strong>}
                                <p>{item.preview}</p>
                                <small>
                                    {!item.isRead && "Não lida · "}
                                    <time dateTime={item.createdAt}>{dateFormat.format(new Date(item.createdAt))}</time>
                                </small>
                            </div>
                            {!item.isRead && canMark && (
                                <button type="button" className={styles.iconButton}
                                    aria-label={`Marcar como lida: ${item.subject}`}
                                    disabled={busy} onClick={() => void act(() => markNotificationRead(item.id), "Notificação marcada como lida.")}>
                                    <Check size={18} aria-hidden="true" />
                                </button>
                            )}
                        </li>
                    ))}
                </ul>
            )}
        </div>
    );
}
