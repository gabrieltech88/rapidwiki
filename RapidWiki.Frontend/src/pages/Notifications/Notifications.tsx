import { useSearchParams } from "react-router";

import { NotificationList } from "@/components/Notifications/NotificationList";
import { notificationPermissions } from "@/contexts/NotificationsContext";
import { useAuth } from "@/hooks/useAuth";
import { useNotificationPage } from "@/hooks/useNotificationPage";

import styles from "@/components/Notifications/Notifications.module.css";

export function Notifications() {
    const { can } = useAuth();
    const [params, setParams] = useSearchParams();
    const requestedPage = Number(params.get("page"));
    const page = Number.isInteger(requestedPage) && requestedPage > 0 && requestedPage <= 2_147_483_647
        ? requestedPage
        : 1;
    const enabled = can(notificationPermissions.view);
    const { data, error } = useNotificationPage(page, 20, enabled);

    return (
        <section className={styles.history} aria-labelledby="notification-heading">
            <header>
                <h1 id="notification-heading">Notificações</h1>
                {data && <p>Não lidas · {data.unreadCount}</p>}
            </header>
            <NotificationList data={data} error={enabled ? error : "Você não tem acesso à central de notificações."} />
            {enabled && (page > 1 || data?.hasNext) && (
                <nav aria-label="Páginas de notificações" className={styles.pagination}>
                    <button type="button" disabled={page === 1} className={styles.action}
                        onClick={() => setParams({ page: String(page - 1) })}>Anterior</button>
                    <span>Página {page}</span>
                    <button type="button" disabled={!data?.hasNext} className={styles.action}
                        onClick={() => setParams({ page: String(page + 1) })}>Próxima</button>
                </nav>
            )}
        </section>
    );
}
