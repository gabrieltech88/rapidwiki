import { useSearchParams } from "react-router";

import { NotificationList } from "@/components/Notifications/NotificationList";
import { notificationPermissions } from "@/contexts/NotificationsContext";
import { useTheme } from "@/contexts/ThemeContext";
import { Pagination } from "@/design-system/DataTable";
import { Badge, Callout } from "@/design-system/Feedback";
import { listPage, withListPage } from "@/routes/contentNavigation";
import { useAuth } from "@/hooks/useAuth";
import { useNotificationPage } from "@/hooks/useNotificationPage";

import styles from "@/components/Notifications/Notifications.module.css";

export function Notifications() {
    const { can } = useAuth();
    const [params, setParams] = useSearchParams();
    const { theme } = useTheme();
    const page = listPage(params);
    const enabled = can(notificationPermissions.view);
    const { data, error } = useNotificationPage(page, 20, enabled);

    return (
        <section className={styles.history} data-rw-theme={theme} aria-labelledby="notification-heading">
            <header>
                <h1 id="notification-heading">Notificações</h1>
                {data && <Badge tone={data.unreadCount ? "info" : "neutral"}>{data.unreadCount} não lidas</Badge>}
            </header>
            {enabled ? <NotificationList data={data} error={error} /> :
                <Callout tone="danger" title="Você não tem acesso à central de notificações." role="alert" />}
            {enabled && (page > 1 || data?.hasNext) && (
                <Pagination label="Páginas de notificações" page={page} hasNext={data?.hasNext}
                    onChange={value => setParams(withListPage(params, value))} />
            )}
        </section>
    );
}
