import type { MouseEvent } from "react";
import type { Location } from "react-router";

export function gmudListOrigin({ search, hash }: Pick<Location, "search" | "hash">) {
    return { gmudList: "/gmuds" + search + hash };
}

export function gmudListBack(state: unknown) {
    if (typeof state !== "object" || state === null || !("gmudList" in state)) return "/gmuds";
    const path = state.gmudList;
    return typeof path === "string" && !/[\t\r\n]/.test(path) && /^\/gmuds(?:[?#].*)?$/.test(path) ? path : "/gmuds";
}

// Move focus within the page without creating a router entry or losing its state.
export function irParaSecao(event: MouseEvent<HTMLAnchorElement>) {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    const destino = document.getElementById(event.currentTarget.hash.slice(1));
    if (!destino) return;
    event.preventDefault();
    destino.focus({ preventScroll: true });
    destino.scrollIntoView({ block: "start" });
}
