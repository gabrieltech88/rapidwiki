import { api } from "@/api/api";

import type { User } from "@/types/User";

interface SignInResponse {
    id: string;
    role: string;
}

export interface ChangePasswordInput {
    currentPassword: string;
    newPassword: string;
}

export async function signIn(
    email: string,
    password: string
): Promise<User> {
    await api.post<SignInResponse>(
        "/auth/sign_in",
        {
            email,
            password,
        }
    );

    return await getCurrentUser();
}

export async function getCurrentUser(): Promise<User> {
    const { data } = await api.get<unknown>("/auth/me");

    if (
        typeof data !== "object" ||
        data === null ||
        !("id" in data) || typeof data.id !== "string" ||
        !("nome" in data) || typeof data.nome !== "string" ||
        !("role" in data) || typeof data.role !== "string" ||
        !("deveAlterarSenha" in data) || typeof data.deveAlterarSenha !== "boolean"
    ) {
        throw new Error("Resposta inválida de GET /auth/me.");
    }

    return {
        id: data.id,
        name: data.nome,
        role: data.role,
        nivel: "nivel" in data && typeof data.nivel === "string" ? data.nivel : "",
        permissoes: "permissoes" in data && Array.isArray(data.permissoes)
            ? data.permissoes.filter((value): value is string => typeof value === "string")
            : [],
        mustChangePassword: data.deveAlterarSenha,
    };
}

export async function changePassword(
    input: ChangePasswordInput
): Promise<void> {
    await api.put(
        "/auth/change_password",
        {
            senhaAtual: input.currentPassword,
            novaSenha: input.newPassword,
        }
    );
}

export async function signOut(): Promise<void> {
    await api.post(
        "/auth/sign_out"
    );
}

export async function requestPasswordReset(email: string): Promise<string> {
    const { data } = await api.post<{ message: string }>("/auth/forgot-password", { email });
    return data.message;
}

export async function resetPassword(email: string, token: string, password: string): Promise<void> {
    await api.post("/auth/reset-password", { email, token, password });
}
