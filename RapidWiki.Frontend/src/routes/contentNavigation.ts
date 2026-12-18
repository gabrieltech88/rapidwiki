import type { Location } from "react-router";

export function procedureListOrigin({ pathname, search, hash }: Location) {
    return { procedureList: pathname + search + hash };
}

export function procedureListBack(state: unknown): string | undefined {
    if (typeof state !== "object" || state === null || !("procedureList" in state)) return;
    const path = state.procedureList;
    if (typeof path !== "string" || /[\t\r\n]/.test(path)) return;
    const pathname = path.split(/[?#]/, 1)[0];
    if (!/^(?:\/|\/(?:procedures\/)?drafts\/?|\/departments\/[\w-]+(?:\/procedures)?\/?)$/.test(pathname)) return;
    return path;
}

// Shared upper bound for the paginated content endpoints.
const maxListPage = 268435455;

function normalizeListPage(page: number) {
    return Number.isSafeInteger(page) && page >= 1 && page <= maxListPage ? page : 1;
}

export function listPage(params: URLSearchParams) {
    const value = params.get("page");
    return value && /^[0-9]+$/.test(value) ? normalizeListPage(Number(value)) : 1;
}

export function withListPage(params: URLSearchParams, page: number) {
    const next = new URLSearchParams(params);
    const normalized = normalizeListPage(page);
    if (normalized === 1) next.delete("page");
    else next.set("page", String(normalized));
    return next;
}
