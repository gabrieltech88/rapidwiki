import type { Department } from "@/types/Department";

export type UserRole =
    | "Admin"
    | "Editor"
    | "User";

export interface AdminUser {
    id: string;
    name: string;
    email: string;
    /** Contato opcional, usado para preencher a comunicação da GMUD. */
    phone: string;
    role: UserRole;
    active: boolean;
    /** Gerente da empresa: aprova GMUD emergencial. */
    manager: boolean;
    departments: Department[];
}

export interface PaginatedUsers {
    items: AdminUser[];
    page: number;
    pageSize: number;
    totalItems: number;
    totalPages: number;
}