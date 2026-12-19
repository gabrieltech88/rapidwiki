export function adminBack(state: unknown) {
    if (typeof state !== "object" || state === null || !("adminOrigin" in state)) return "/admin";
    const path = state.adminOrigin;
    return typeof path === "string" && !/[\t\r\n]/.test(path) &&
        /^\/admin(?:[?#].*)?$/.test(path) ? path : "/admin";
}
