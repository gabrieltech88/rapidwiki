import { api } from "@/api/api";

export interface AccessRole {
    id: string;
    nome: string;
    nivel: string;
    permissoes: string[];
}

export async function listRoles(signal?: AbortSignal) {
    const { data } = await api.get<{ roles: AccessRole[]; catalogo: string[] }>("/auth/roles", { signal });
    return data;
}

export async function createRole(roleName: string, nivel: string) {
    await api.post("/auth/create_role", { roleName, nivel });
}

export async function updateRole(id: string, permissions: string[]) {
    await api.put(`/auth/roles/${id}/permissions`, permissions);
}
