import { useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import { AuthContext } from "@/contexts/AuthContext";
import { getCurrentUser, signIn, signOut } from "@/services/authService";
import { readSession, type SessionVerification } from "./sessionVerification";

type Session = SessionVerification | { status: "loading" };

export function AuthProvider({ children }: { children: ReactNode }) {
    const [session, setSession] = useState<Session>({ status: "loading" });
    const request = useRef<AbortController | null>(null);
    const user = session.status === "authenticated" ? session.user : null;

    const verifySession = useCallback(() => {
        request.current?.abort();
        const controller = new AbortController();
        request.current = controller;
        return readSession(() => getCurrentUser(controller.signal)).then(result => {
            if (!controller.signal.aborted) setSession(result);
            return result.status;
        });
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
        return await refreshUser();
    }

    async function logout() {
        request.current?.abort();
        try {
            await signOut();
        } finally {
            setSession({ status: "not-established" });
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
