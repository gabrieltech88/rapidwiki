import * as Popover from "@radix-ui/react-popover";
import { Bell } from "lucide-react";
import { useState } from "react";
import { useTheme } from "@/contexts/ThemeContext";

import { notificationPermissions } from "@/contexts/NotificationsContext";
import { useAuth } from "@/hooks/useAuth";
import { Button, ButtonLink } from "@/design-system/Controls";
import { useNotificationPage } from "@/hooks/useNotificationPage";

import { NotificationList } from "./NotificationList";
import styles from "./Notifications.module.css";

export function NotificationBell({ container }: { container?: HTMLElement | null }) {
    const { theme } = useTheme();
    const { can } = useAuth();
    const enabled = can(notificationPermissions.view);
    const [open, setOpen] = useState(false);
    const { data, error, unreadCount: count } = useNotificationPage(1, open ? 5 : 0, enabled);
    if (!enabled) return null;

    const label = count ? `Notificações (${count} não lidas)` : "Notificações";

    return (
        <Popover.Root open={open} onOpenChange={setOpen}>
            <Popover.Trigger asChild>
                <Button iconOnly variant="secondary" className={styles.chromeBell} aria-label={label}>
                    <Bell size={20} aria-hidden="true" />
                    {!!count && <span className={styles.badge} aria-hidden="true">{count > 99 ? "99+" : count}</span>}
                </Button>
            </Popover.Trigger>
            <Popover.Portal container={container ?? undefined}>
                <Popover.Content data-rw-theme={theme} align="end" sideOffset={8} collisionPadding={12} className={styles.panel}
                    aria-label="Prévia de notificações">
                    <header className={styles.panelHeader}>
                        <strong>Notificações</strong>
                        <ButtonLink variant="ghost" to="/notifications" onClick={() => setOpen(false)}>Ver histórico</ButtonLink>
                    </header>
                    <NotificationList data={data} error={error} onOpen={() => setOpen(false)} />
                </Popover.Content>
            </Popover.Portal>
        </Popover.Root>
    );
}
