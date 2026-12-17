import { createContext, useContext } from "react";

export const notificationPermissions = {
    view: "comunicacao.consultar-notificacoes",
    mark: "comunicacao.marcar-notificacoes-lidas",
    receive: "comunicacao.receber-notificacoes",
};

export const NotificationsContext = createContext<{ revision: number; refresh: () => void }>({
    revision: 0,
    refresh: () => {},
});

export function useNotifications() {
    return useContext(NotificationsContext);
}
