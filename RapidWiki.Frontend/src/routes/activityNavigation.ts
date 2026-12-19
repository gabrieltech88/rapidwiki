import type { Location } from "react-router";

export function isActivityTabChange(current: Location, next: Location) {
    if (current.pathname !== next.pathname || current.hash !== next.hash) return false;

    const from = new URLSearchParams(current.search);
    const to = new URLSearchParams(next.search);
    const tabChanged = (from.get("aba") === "atividades") !== (to.get("aba") === "atividades");
    from.delete("aba");
    to.delete("aba");
    return tabChanged && from.toString() === to.toString();
}
