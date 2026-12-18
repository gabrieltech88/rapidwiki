export function avisoOrigem(state: unknown, fallback = "/avisos") {
    if (typeof state !== "object" || state === null || !("avisoOrigem" in state)) return fallback;
    const path = state.avisoOrigem;
    return typeof path === "string" && !/[\t\r\n]/.test(path) &&
        /^\/(?:avisos|notifications)(?:[?#].*)?$/.test(path) ? path : fallback;
}

export function paginaAvisos(params: URLSearchParams) {
    const value = params.get("pagina");
    const page = Number(value);
    return value && /^\d+$/.test(value) && page >= 1 && page <= 100000 ? page : 1;
}
