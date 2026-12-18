import clsx from "clsx";
import { Check, CheckCheck } from "lucide-react";
import { useRef, useState } from "react";
import { useLocation, useNavigate } from "react-router";

import { getOperationError } from "@/api/operationError";
import { notificationPermissions, useNotifications } from "@/contexts/NotificationsContext";
import { useToast } from "@/contexts/ToastContext";
import { Button } from "@/design-system/Controls";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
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
    const location = useLocation();
    const lista = useRef<HTMLDivElement>(null);
    const processando = useRef(false);
    const [busy, setBusy] = useState(false);
    const canMark = can(notificationPermissions.mark);

    async function act(action: () => Promise<void>, success?: string) {
        if (processando.current) return;
        processando.current = true;
        setBusy(true);
        try {
            await action();
            if (success) notify({ type: "success", message: success });
        } catch (error) {
            const message = getOperationError(error, "Não foi possível atualizar a notificação.");
            if (message) notify({ type: "error", message });
        } finally {
            refresh();
            processando.current = false;
            setBusy(false);
        }
    }

    if (!data && !error) return <p className={styles.message} role="status">Carregando notificações…</p>;

    return (
        <div className={styles.body} ref={lista} tabIndex={-1}>
            {error && <Callout tone="danger" title={error} role="alert">
                <Button onClick={refresh}>Tentar novamente</Button>
            </Callout>}
            {data && <>
            {canMark && data.unreadCount > 0 && (
                <div className={styles.actions}>
                    <Button aria-disabled={busy}
                        onClick={() => void act(async () => {
                            await markAllNotificationsRead();
                            lista.current?.focus({ preventScroll: true });
                        }, "Notificações marcadas como lidas.")}>
                        <CheckCheck size={16} aria-hidden="true" /> Marcar todas como lidas
                    </Button>
                </div>
            )}
            {data.items.length === 0 ? (
                <EmptyState title="Nenhuma notificação nesta página" description="Quando houver novas entregas, elas aparecerão aqui." />
            ) : (
                <ul className={styles.items}>
                    {data.items.map((item) => (
                        <li key={item.id} tabIndex={-1} className={clsx(styles.item, !item.isRead && styles.unread)}>
                            <div className={styles.details}>
                                {item.canOpen && canMark ? (
                                    <Button variant="ghost" className={styles.subject} aria-disabled={busy}
                                        onClick={() => void act(async () => {
                                            const path = await openNotification(item.id);
                                            onOpen?.();
                                            const state = location.pathname === "/notifications"
                                                ? { avisoOrigem: location.pathname + location.search + location.hash } : undefined;
                                            void navigate(path, { state });
                                        })}>
                                        {item.subject}
                                    </Button>
                                ) : <strong>{item.subject}</strong>}
                                <p>{item.preview}</p>
                                <small>
                                    {!item.isRead && <Badge tone="info">Não lida</Badge>}
                                    <time dateTime={item.createdAt}>{dateFormat.format(new Date(item.createdAt))}</time>
                                </small>
                            </div>
                            {!item.isRead && canMark && (
                                <Button iconOnly variant="ghost" aria-label={`Marcar como lida: ${item.subject}`}
                                    aria-disabled={busy} onClick={event => {
                                        const row = event.currentTarget.closest("li");
                                        void act(async () => {
                                            await markNotificationRead(item.id);
                                            if (row?.contains(document.activeElement)) row.focus({ preventScroll: true });
                                        }, "Notificação marcada como lida.");
                                    }}>
                                    <Check size={18} aria-hidden="true" />
                                </Button>
                            )}
                        </li>
                    ))}
                </ul>
            )}
            </>}
        </div>
    );
}
