const base = "https://rapidwiki.invalid";
const authPaths = /^\/(?:login|change-password|forgot-password|reset-password)(?:\/|$)/i;

export function internalDestination(value: unknown): string | undefined {
    if (typeof value !== "string" || !value.startsWith("/")) return;
    if (Array.from(value).some(character => {
        const code = character.charCodeAt(0);
        return code < 32 || code === 127;
    })) return;
    const rawPath = value.split(/[?#]/, 1)[0];
    if (rawPath.startsWith("//") || /\\|%(?:2f|5c|00|0a|0d|25)/i.test(rawPath)) return;
    try {
        const url = new URL(value, base);
        const path = decodeURIComponent(url.pathname);
        if (url.origin !== base || authPaths.test(path) || path.startsWith("//")) return;
        return url.pathname + url.search + url.hash;
    } catch {
        return undefined;
    }
}

export function getLoginDestination(state: unknown) {
    if (typeof state === "object" && state !== null) {
        if ("destination" in state) return internalDestination(state.destination) ?? "/";
        if ("gmudDestination" in state) return internalDestination(state.gmudDestination) ?? "/";
    }
    return "/";
}
