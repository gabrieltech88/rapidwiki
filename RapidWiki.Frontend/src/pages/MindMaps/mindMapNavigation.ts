import { listPage, withListPage } from "../../routes/contentNavigation.ts";

function validDepartment(id?: string | null): id is string {
    return typeof id === "string" && /^[\w-]+$/.test(id) && !/[\r\n]/.test(id);
}

function validHash(hash?: string | null): hash is string {
    return Boolean(hash?.startsWith("#") && !/[\t\r\n]/.test(hash));
}

function catalogFilters(params: URLSearchParams) {
    const filters = new URLSearchParams();
    const term = params.get("search");
    if (term) filters.set("search", term);
    return withListPage(filters, listPage(params));
}

export function mindMapCatalog(departmentId: string) {
    return `/departments/${encodeURIComponent(departmentId)}/mind-maps`;
}

export function mindMapOrigin(departmentId?: string | null, drafts = false, filters?: URLSearchParams, hash?: string) {
    const search = new URLSearchParams();
    if (validDepartment(departmentId)) search.set("department", departmentId);
    if (drafts) search.set("from", "drafts");
    if (filters) catalogFilters(filters).forEach((value, key) => search.set(key, value));
    if (validHash(hash)) search.set("anchor", hash);
    return search.size ? `?${search}` : "";
}

export function mindMapBack(search: URLSearchParams, departmentId?: string) {
    const requested = search.get("department");
    const origin = validDepartment(requested) ? requested : validDepartment(departmentId) ? departmentId : undefined;
    const drafts = search.get("from") === "drafts";
    if (!origin && !drafts) return "/departments";

    const path = origin ? mindMapCatalog(origin) : "/drafts/mind-maps";
    const filters = new URLSearchParams();
    if (origin && drafts) filters.set("status", "rascunhos");
    catalogFilters(search).forEach((value, key) => filters.set(key, value));
    const hash = search.get("anchor");
    return path + (filters.size ? `?${filters}` : "") + (validHash(hash) ? hash : "");
}
