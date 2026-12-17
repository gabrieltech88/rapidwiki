import { useEffect, useState, useSyncExternalStore } from "react";
import { Menu } from "lucide-react";
import { Outlet } from "react-router";
import clsx from "clsx";

import { NotificationBell } from "@/components/Notifications/NotificationBell";
import { notificationPermissions } from "@/contexts/NotificationsContext";
import { NotificationsProvider } from "@/contexts/NotificationsProvider";
import { Sidebar } from "@/components/Sidebar/Sidebar";
import { DepartmentFavoritesProvider } from "@/contexts/DepartmentFavoritesProvider";
import { useAuth } from "@/hooks/useAuth";

import styles from "./AppLayout.module.css";

const mobileQuery = window.matchMedia("(max-width: 1024px)");

function subscribeToMobileLayout(onChange: () => void) {
    mobileQuery.addEventListener("change", onChange);
    return () => mobileQuery.removeEventListener("change", onChange);
}

function isMobileLayout() {
    return mobileQuery.matches;
}

function MobileNavigation() {
    const [dialog, setDialog] = useState<HTMLDialogElement | null>(null);
    const [isOpen, setIsOpen] = useState(false);

    useEffect(() => {
        if (!isOpen) {
            return;
        }

        const previousOverflow = document.body.style.overflow;
        document.body.style.overflow = "hidden";

        return () => {
            document.body.style.overflow = previousOverflow;
        };
    }, [isOpen]);

    function closeSidebar() {
        dialog?.close();
    }

    return (
        <>
            <header className={styles.mobileHeader}>
                <button
                    type="button"
                    className={styles.menuButton}
                    aria-label="Abrir menu"
                    aria-controls="mobile-navigation"
                    aria-expanded={isOpen}
                    onClick={() => {
                        dialog?.showModal();
                        setIsOpen(true);
                    }}
                >
                    <Menu size={20} aria-hidden="true" />
                </button>
                <span className={styles.mobileBrand}>RapidWiki</span>
                <NotificationBell />
            </header>

            <dialog
                id="mobile-navigation"
                ref={setDialog}
                className={styles.mobileDrawer}
                aria-label="Menu da RapidWiki"
                onClose={() => setIsOpen(false)}
                onClick={(event) => {
                    if (event.target === event.currentTarget) {
                        closeSidebar();
                    }
                }}
            >
                <Sidebar onClose={closeSidebar} menuContainer={dialog} />
            </dialog>
        </>
    );
}

function NavigationLayout() {
    const { can } = useAuth();
    const [collapsed, setCollapsed] = useState(false);
    const isMobile = useSyncExternalStore(subscribeToMobileLayout, isMobileLayout);

    return (
        <div className={clsx(styles.layout, !isMobile && collapsed && styles.collapsed)}>
            {isMobile ? (
                <MobileNavigation />
            ) : (
                <Sidebar collapsed={collapsed} onToggleCollapsed={() => setCollapsed((value) => !value)} />
            )}

            <main className={styles.content}>
                {!isMobile && can(notificationPermissions.view) && (
                    <div className={styles.notificationBar}><NotificationBell /></div>
                )}
                <Outlet />
            </main>
        </div>
    );
}

export function AppLayout() {
    const { user } = useAuth();

    return (
        <DepartmentFavoritesProvider key={user?.id}>
            <NotificationsProvider>
                <NavigationLayout />
            </NotificationsProvider>
        </DepartmentFavoritesProvider>
    );
}
