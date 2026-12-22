import { createContext } from "react";

import type { User } from "@/types/User";
import type { SessionVerification } from "./sessionVerification";


export interface AuthContextType {
    user: User | null;

    isAuthenticated: boolean;

    isLoading: boolean;
    sessionUnavailable: boolean;

    login: (
        email: string,
        password: string
    ) => Promise<SessionVerification["status"]>;

    refreshUser: () => Promise<void>;
    logout: () => Promise<void>;

    can: (permission: string) => boolean;

    hasRole: (
        role: string
    ) => boolean;
}


export const AuthContext =
    createContext<AuthContextType | undefined>(
        undefined
    );