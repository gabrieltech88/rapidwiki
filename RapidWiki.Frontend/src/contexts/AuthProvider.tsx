import { isAxiosError } from "axios";
import { useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import { AuthContext } from "@/contexts/AuthContext";
import { getCurrentUser, signIn, signOut } from "@/services/authService";
import type { User } from "@/types/User";

type Session =
    | { status: "loading" | "anonymous" | "unavailable" }
    | { status: "authenticated"; user: User };

export function AuthProvider({ children }: { children: ReactNode }) {
    const [session, setSession] = useState<Session>({ status: "loading" });
    const request = useRef<AbortController | null>(null);
    const user = session.status === "authenticated" ? session.user : null;

    const verifySession = useCallback(() => {
        request.current?.abort();
        const controller = new AbortController();
        request.current = controller;
        return getCurrentUser(controller.signal).then(
            current => {
                if (!controller.signal.aborted) setSession({ status: "authenticated", user: current });
            },
            error => {
                if (controller.signal.aborted) return;
                const status = isAxiosError(error) && error.response?.status === 401 ? "anonymous" : "unavailable";
                setSession({ status });
                return status;
            },
        );
    }, []);

    useEffect(() => {
        void verifySession();
        return () => request.current?.abort();
    }, [verifySession]);

    const refreshUser = useCallback(async () => {
        setSession({ status: "loading" });
        return await verifySession();
    }, [verifySession]);

    async function login(email: string, password: string) {
        await signIn(email, password);
        if (await refreshUser() === "anonymous") throw new Error("Sessão não estabelecida.");
    }

    async function logout() {
        request.current?.abort();
        try {
            await signOut();
        } finally {
            setSession({ status: "anonymous" });
        }
    }

    return (
        <AuthContext.Provider value={{
            user,
            isAuthenticated: Boolean(user),
            isLoading: session.status === "loading",
            sessionUnavailable: session.status === "unavailable",
            login,
            refreshUser: async () => { await refreshUser(); },
            logout,
            hasRole: role => user?.role === role ||
                (role === "Editor" && (user?.nivel === "editor" || user?.nivel === "gestor")),
            can: permission => user?.permissoes.includes(permission) ?? false,
        }}>
            {children}
        </AuthContext.Provider>
    );
}
