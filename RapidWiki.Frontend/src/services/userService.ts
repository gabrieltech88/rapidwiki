import { api } from "@/api/api";
import { isAxiosError } from "axios";

import type {
    AdminUser,
    PaginatedUsers,
    UserRole,
} from "@/types/AdminUser";

interface ApiDepartment {
    id: string;
    nome: string;
}

interface ApiUser {
    id: string;
    nome: string;
    email: string;
    telefone: string | null;
    role: UserRole;
    ativo: boolean;
    gerente: boolean;
    departamentos: ApiDepartment[];
}

interface GetUsersResponse {
    items: ApiUser[];
    page: number;
    pageSize: number;
    totalItems: number;
}

export const PHONE_MAX_LENGTH = 30;

export interface CreateUserInput {
    name: string;
    email: string;
    phone: string;
    password: string;
    role: UserRole;
    manager: boolean;
    departmentIds: string[];
}

export interface PasswordPolicy {
    requiredLength: number;
    requiredUniqueChars: number;
    requireNonAlphanumeric: boolean;
    requireLowercase: boolean;
    requireUppercase: boolean;
    requireDigit: boolean;
}

const createUserFields = [
    ["name", "nome", "Informe o nome do usuário."],
    ["email", "email", "Informe um e-mail válido."],
    ["phone", "telefone", "Revise o telefone."],
    ["password", "password", "Revise a senha inicial."],
    ["role", "role", "Selecione uma permissão válida."],
    ["departmentIds", "departamentoIds", "Revise os departamentos selecionados."],
] as const;

export type CreateUserFieldErrors = Partial<Record<(typeof createUserFields)[number][0], string>>;

export function getCreateUserFieldErrors(error: unknown): CreateUserFieldErrors {
    if (!isAxiosError<{ type?: string; errors?: Record<string, unknown> }>(error)) return {};
    const { status, data } = error.response ?? {};
    if ((status !== 400 && status !== 409) || !data?.errors) return {};

    const localized = data.type === "urn:rapidwiki:create-user-validation";
    const fields: CreateUserFieldErrors = {};
    for (const [field, apiField, fallback] of createUserFields) {
        const key = Object.keys(data.errors).find(key => {
            const path = key.toLowerCase().replace(/^\$\./, "");
            return path === apiField.toLowerCase() || path.startsWith(`${apiField.toLowerCase()}[`);
        });
        if (key === undefined) continue;

        const messages = data.errors[key];
        fields[field] = localized && Array.isArray(messages) && messages.every(message => typeof message === "string")
            ? messages.join(" ") || fallback
            : fallback;
    }
    return fields;
}

export async function getPasswordPolicy(signal: AbortSignal): Promise<PasswordPolicy> {
    const { data } = await api.get<PasswordPolicy>("/auth/password_policy", { signal });
    if (!data || !Number.isInteger(data.requiredLength) || !Number.isInteger(data.requiredUniqueChars) ||
        typeof data.requireUppercase !== "boolean" || typeof data.requireLowercase !== "boolean" ||
        typeof data.requireDigit !== "boolean" || typeof data.requireNonAlphanumeric !== "boolean") {
        throw new Error("Política de senha inválida.");
    }
    return data;
}

export interface UpdateUserInput {
    id: string;
    name: string;
    email: string;
    phone: string;
    role: UserRole;
    manager: boolean;
    departmentIds: string[];
}

function mapUser(user: ApiUser): AdminUser {
    return {
        id: user.id,
        name: user.nome,
        email: user.email,
        phone: user.telefone ?? "",
        role: user.role,
        active: user.ativo,
        manager: user.gerente,
        departments: user.departamentos.map((department) => ({
            id: department.id,
            name: department.nome,
        })),
    };
}

export async function getUsers(page = 1, search?: string): Promise<PaginatedUsers> {
    const response = await api.get<GetUsersResponse>(
        "/auth/get_users",
        {
            params: {
                page,
                search: search?.trim() || undefined,
            },
        }
    );

    return {
        items: response.data.items.map(mapUser),
        page: response.data.page,
        pageSize: response.data.pageSize,
        totalItems: response.data.totalItems,
        totalPages: Math.ceil(
            response.data.totalItems /
                response.data.pageSize
        ),
    };
}

export async function createUser(input: CreateUserInput): Promise<void> {
    await api.post(
        "/auth/create_user",
        {
            nome: input.name,
            password: input.password,
            email: input.email,
            telefone: input.phone || null,
            departamentoIds: input.departmentIds,
            role: input.role,
            gerente: input.manager,
        }
    );
}

export async function updateUser(input: UpdateUserInput): Promise<void> {
    await api.put(
        "/auth/update_user",
        {
            id: input.id,
            nome: input.name,
            email: input.email,
            telefone: input.phone || null,
            role: input.role,
            departamentosIds: input.departmentIds,
            gerente: input.manager,
        }
    );
}

export async function updateUserStatus(id: string, active: boolean): Promise<void> {
    await api.put(
        "/auth/update_user_status",
        {
            id,
            ativo: active,
        }
    );
}
