import * as Popover from "@radix-ui/react-popover";
import { Bell } from "lucide-react";
import { useState } from "react";
import { Link } from "react-router";

import { notificationPermissions, useNotifications } from "@/contexts/NotificationsContext";
import { useAuth } from "@/hooks/useAuth";
import { useNotificationPage } from "@/hooks/useNotificationPage";

import { NotificationList } from "./NotificationList";
import styles from "./Notifications.module.css";

export function NotificationBell() {
    const { can } = useAuth();
    const enabled = can(notificationPermissions.view);
    const { refresh } = useNotifications();
    const { data, error } = useNotificationPage(1, 5, enabled);
    const [open, setOpen] = useState(false);
    if (!enabled) return null;

    const count = data?.unreadCount;
    const label = count ? `Notificações (${count} não lidas)` : "Notificações";

    return (
        <Popover.Root open={open} onOpenChange={(value) => {
            setOpen(value);
            if (value) refresh();
        }}>
            <Popover.Trigger className={styles.bell} aria-label={label}>
                <Bell size={20} aria-hidden="true" />
                {!!count && <span className={styles.badge} aria-hidden="true">{count > 99 ? "99+" : count}</span>}
            </Popover.Trigger>
            <Popover.Portal>
                <Popover.Content align="end" sideOffset={8} collisionPadding={12} className={styles.panel}
                    aria-label="Prévia de notificações">
                    <header className={styles.panelHeader}>
                        <strong>Notificações</strong>
                        <Link to="/notifications" onClick={() => setOpen(false)}>Ver histórico</Link>
                    </header>
                    <NotificationList data={data} error={error} onOpen={() => setOpen(false)} />
                </Popover.Content>
            </Popover.Portal>
        </Popover.Root>
    );
}
