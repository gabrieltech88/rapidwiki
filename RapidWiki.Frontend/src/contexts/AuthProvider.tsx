import {
    useEffect,
    useState,
    type ReactNode,
} from "react";

import { AuthContext } from "@/contexts/AuthContext";

import {
    getCurrentUser,
    signIn,
    signOut,
} from "@/services/authService";

import type { User } from "@/types/User";


interface AuthProviderProps {
    children: ReactNode;
}


export function AuthProvider({
    children,
}: AuthProviderProps) {
    const [user, setUser] =
        useState<User | null>(null);

    const [isLoading, setIsLoading] =
        useState(true);


    useEffect(() => {
        void getCurrentUser()
            .catch(() => null)
            .then(setUser)
            .finally(() => setIsLoading(false));
    }, []);

    async function refreshUser() {
        setUser(await getCurrentUser().catch(() => null));
    }


    async function login(
        email: string,
        password: string
    ) {
        const authenticatedUser =
            await signIn(
                email,
                password
            );

        setUser(
            authenticatedUser
        );
    }


    async function logout() {
        try {
            await signOut();
        } finally {
            setUser(null);
        }
    }


    function hasRole(
        role: string
    ) {
        return user?.role === role ||
            (role === "Editor" && (user?.nivel === "editor" || user?.nivel === "gestor"));
    }


    return (
        <AuthContext.Provider
            value={{
                user,
                isAuthenticated:
                    Boolean(user),
                isLoading,
                login,
                refreshUser,
                logout,
                hasRole,
                can: permission => user?.permissoes.includes(permission) ?? false,
            }}
        >
            {children}
        </AuthContext.Provider>
    );
}