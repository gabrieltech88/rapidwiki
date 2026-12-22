export interface User {
    id: string;
    name: string;
    role: string;
    nivel: string;
    permissoes: string[];
    mustChangePassword: boolean;
}