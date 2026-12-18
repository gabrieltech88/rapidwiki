import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { ThemeProvider } from "@/contexts/ThemeProvider";
import "@/design-system/theme.css";
import { DesignSystemDemo } from "./DesignSystemDemo";
import "./entry.css";

if (import.meta.env.DEV) {
    createRoot(document.getElementById("root")!).render(
        <StrictMode>
            <ThemeProvider>
                <DesignSystemDemo />
            </ThemeProvider>
        </StrictMode>
    );
}
