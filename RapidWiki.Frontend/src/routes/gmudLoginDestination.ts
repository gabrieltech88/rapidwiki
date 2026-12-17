export function gmudLoginDestination(path: unknown): string | undefined {
    if (
        typeof path === "string" &&
        /^\/gmuds\/[\da-f]{8}(?:-[\da-f]{4}){3}-[\da-f]{12}$/i.test(path) &&
        path.length === "/gmuds/".length + 36
    ) {
        return path;
    }
}
