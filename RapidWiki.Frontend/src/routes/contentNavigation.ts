import type { Location } from "react-router";

export function procedureListOrigin({ pathname, search, hash }: Location) {
    return { procedureList: pathname + search + hash };
}

export function procedureListBack(state: unknown): string | undefined {
    if (typeof state !== "object" || state === null || !("procedureList" in state)) return;
    const path = state.procedureList;
    if (typeof path !== "string" || !/^(?:\/|\/(?:procedures\/)?drafts|\/departments\/[\w-]+(?:\/procedures)?)(?:[?#].*)?$/.test(path)) return;
    return path;
}

export function listPage(params: URLSearchParams) {
    return Math.max(1, Math.min(268435455, Math.trunc(Number(params.get("page"))) || 1));
}

export function withListPage(params: URLSearchParams, page: number) {
    const next = new URLSearchParams(params);
    if (page === 1) next.delete("page");
    else next.set("page", String(page));
    return next;
}
