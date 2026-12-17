import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr";
import { useCallback, useEffect, useState, type ReactNode } from "react";

import { api } from "@/api/api";
import { notificationPermissions, NotificationsContext } from "@/contexts/NotificationsContext";
import { useAuth } from "@/hooks/useAuth";

const refreshInterval = 30_000;

export function NotificationsProvider({ children }: { children: ReactNode }) {
    const { can } = useAuth();
    const canReceive = can(notificationPermissions.view) && can(notificationPermissions.receive);
    const [revision, setRevision] = useState(0);
    const refresh = useCallback(() => setRevision((value) => value + 1), []);

    useEffect(() => {
        function refreshIfVisible() {
            if (document.visibilityState === "visible") refresh();
        }

        window.addEventListener("focus", refreshIfVisible);
        window.addEventListener("online", refreshIfVisible);
        document.addEventListener("visibilitychange", refreshIfVisible);
        const timer = window.setInterval(refreshIfVisible, refreshInterval);
        return () => {
            window.removeEventListener("focus", refreshIfVisible);
            window.removeEventListener("online", refreshIfVisible);
            document.removeEventListener("visibilitychange", refreshIfVisible);
            window.clearInterval(timer);
        };
    }, [refresh]);

    useEffect(() => {
        if (!canReceive) return;
        const base = (api.defaults.baseURL || "/app/v1").replace(/\/$/, "");
        const connection = new HubConnectionBuilder()
            .withUrl(`${base}/hubs/notifications`, { withCredentials: true })
            .withAutomaticReconnect()
            .configureLogging(LogLevel.None)
            .build();

        let stopped = false;
        let retry: number | undefined;
        async function start() {
            if (stopped || connection.state !== HubConnectionState.Disconnected) return;
            try {
                await connection.start();
                if (!stopped) refresh();
            } catch {
                if (!stopped) retry = window.setTimeout(() => void start(), refreshInterval);
            }
        }

        connection.on("NotificationsChanged", refresh);
        connection.onreconnected(refresh);
        connection.onclose(() => {
            if (!stopped) retry = window.setTimeout(() => void start(), refreshInterval);
        });
        void start();

        return () => {
            stopped = true;
            window.clearTimeout(retry);
            void connection.stop();
        };
    }, [canReceive, refresh]);

    return (
        <NotificationsContext.Provider value={{ revision, refresh }}>
            {children}
        </NotificationsContext.Provider>
    );
}
