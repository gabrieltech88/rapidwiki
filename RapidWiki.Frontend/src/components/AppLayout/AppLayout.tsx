import { useEffect, useRef, useState, useSyncExternalStore } from "react";
import { Menu } from "lucide-react";
import { Outlet, useLocation, useNavigation, useNavigationType } from "react-router";
import clsx from "clsx";

import { NotificationBell } from "@/components/Notifications/NotificationBell";
import { NotificationsProvider } from "@/contexts/NotificationsProvider";
import { Sidebar } from "@/components/Sidebar/Sidebar";
import { DepartmentFavoritesProvider } from "@/contexts/DepartmentFavoritesProvider";
import { useTheme } from "@/contexts/ThemeContext";
import { Button } from "@/design-system/Controls";
import "@/design-system/theme.css";
import { useAuth } from "@/hooks/useAuth";
import { AccountMenu } from "./AccountMenu";
import { Breadcrumbs } from "./Breadcrumbs";
import styles from "./AppLayout.module.css";

const mobileQuery = window.matchMedia("(max-width: 1024px)");

function subscribeToMobileLayout(onChange: () => void) {
    mobileQuery.addEventListener("change", onChange);
    return () => mobileQuery.removeEventListener("change", onChange);
}

function isMobileLayout() {
    return mobileQuery.matches;
}

function NavigationLayout() {
    const { theme } = useTheme();
    const [collapsed, setCollapsed] = useState(false);
    const [drawer, setDrawer] = useState<HTMLDialogElement | null>(null);
    const [header, setHeader] = useState<HTMLElement | null>(null);
    const [openDrawer, setOpenDrawer] = useState<HTMLDialogElement | null>(null);
    const isMobile = useSyncExternalStore(subscribeToMobileLayout, isMobileLayout);
    const isOpen = Boolean(drawer && openDrawer === drawer);
    const { pathname, hash } = useLocation();
    const navigation = useNavigation();
    const navigationType = useNavigationType();
    const main = useRef<HTMLElement>(null);
    const previousPath = useRef(pathname);

    useEffect(() => {
        if (!isMobile || !isOpen) return;
        const previousOverflow = document.body.style.overflow;
        document.body.style.overflow = "hidden";
        return () => { document.body.style.overflow = previousOverflow; };
    }, [isMobile, isOpen]);

    useEffect(() => {
        if (!isMobile && drawer?.open) drawer.close();
    }, [drawer, isMobile]);

    useEffect(() => {
        if (previousPath.current === pathname) return;
        previousPath.current = pathname;
        drawer?.close();
        if (!hash) {
            if (navigationType !== "POP") window.scrollTo({ top: 0, behavior: "instant" });
            main.current?.focus({ preventScroll: true });
        }
    }, [drawer, hash, navigationType, pathname]);

    return (
        <div className={clsx(styles.layout, !isMobile && collapsed && styles.collapsed)}>
            <a href="#conteudo-principal" className={styles.skip} data-rw-theme={theme}
                onClick={event => {
                    event.preventDefault();
                    main.current?.focus({ preventScroll: true });
                    main.current?.scrollIntoView({ block: "start" });
                }}>
                Ir para o conteúdo principal
            </a>

            {isMobile ? (
                <dialog id="mobile-navigation" ref={setDrawer} data-rw-theme={theme}
                    className={styles.mobileDrawer} aria-label="Menu da RapidWiki"
                    onClose={() => setOpenDrawer(null)}
                    onClick={event => { if (event.target === event.currentTarget) drawer?.close(); }}>
                    {drawer && <Sidebar onClose={() => drawer.close()} menuContainer={drawer} />}
                </dialog>
            ) : (
                <Sidebar collapsed={collapsed} onToggleCollapsed={() => setCollapsed(value => !value)} />
            )}

            <div className={styles.column}>
                <header ref={setHeader} data-rw-theme={theme} className={styles.topbar}>
                    {isMobile && (
                        <div className={styles.mobileBrand}>
                            <Button variant="ghost" iconOnly aria-label="Abrir menu" aria-haspopup="dialog"
                                aria-controls="mobile-navigation" aria-expanded={isOpen}
                                onClick={() => {
                                    if (drawer && !drawer.open) {
                                        drawer.showModal();
                                        setOpenDrawer(drawer);
                                    }
                                }}>
                                <Menu size={20} aria-hidden="true" />
                            </Button>
                            <img src="/favicon.png" alt="" width={24} height={24} />
                            <span>RapidWiki</span>
                        </div>
                    )}
                    <Breadcrumbs />
                    <div className={styles.toolbar}>
                        <NotificationBell container={header} />
                        <AccountMenu container={header} compact={isMobile} />
                    </div>
                    <div role="status" className={styles.navigationStatus}>
                        {navigation.state === "loading" && <><span className={styles.srOnly}>Carregando página…</span><span className={styles.progress} aria-hidden="true" /></>}
                    </div>
                </header>
                <main id="conteudo-principal" className={styles.content} tabIndex={-1} ref={main}>
                    <Outlet />
                </main>
            </div>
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
