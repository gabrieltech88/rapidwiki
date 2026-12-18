export function mindMapCatalog(departmentId: string) {
    return `/departments/${encodeURIComponent(departmentId)}/mind-maps`;
}

export function mindMapOrigin(departmentId?: string | null, drafts = false, filters?: URLSearchParams) {
    const search = new URLSearchParams();
    if (departmentId) search.set("department", departmentId);
    if (drafts) search.set("from", "drafts");
    for (const key of ["search", "page"]) {
        const value = filters?.get(key);
        if (value) search.set(key, value);
    }
    return search.size ? `?${search}` : "";
}

export function mindMapBack(search: URLSearchParams, departmentId?: string) {
    const origin = search.get("department") ?? departmentId;
    const drafts = search.get("from") === "drafts";
    const path = origin ? mindMapCatalog(origin) : drafts ? "/drafts/mind-maps" : "/departments";
    const filters = new URLSearchParams();
    if (origin && drafts) filters.set("status", "rascunhos");
    for (const key of ["search", "page"]) {
        const value = search.get(key);
        if (value) filters.set(key, value);
    }
    return filters.size && (origin || drafts) ? `${path}?${filters}` : path;
}
