import type { MouseEvent } from "react";
import { useLocation, useNavigate, type Location } from "react-router";

export function gmudListOrigin({ search, hash }: Pick<Location, "search" | "hash">) {
    return { gmudList: "/gmuds" + search + hash };
}

export function gmudListBack(state: unknown) {
    if (typeof state !== "object" || state === null || !("gmudList" in state)) return "/gmuds";
    const path = state.gmudList;
    return typeof path === "string" && !/[\t\r\n]/.test(path) && /^\/gmuds(?:[?#].*)?$/.test(path) ? path : "/gmuds";
}

export function useGmudSectionNavigation() {
    const navigate = useNavigate();
    const { pathname, search, hash, state } = useLocation();

    return (event: MouseEvent<HTMLAnchorElement>) => {
        if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
        const anchor = event.currentTarget.hash;
        const destino = document.getElementById(anchor.slice(1));
        if (!destino) return;

        event.preventDefault();
        if (hash !== anchor) {
            void navigate({ pathname, search, hash: anchor }, { replace: true, state, preventScrollReset: true });
        }
        destino.focus({ preventScroll: true });
        destino.scrollIntoView({ block: "start" });
    };
}
