import * as DropdownMenu from "@radix-ui/react-dropdown-menu";
import { ChevronDown, LogOut, Moon, Sun, UserRound } from "lucide-react";

import { getOperationError } from "@/api/operationError";
import { useTheme } from "@/contexts/ThemeContext";
import { useToast } from "@/contexts/ToastContext";
import { Button } from "@/design-system/Controls";
import { useAuth } from "@/hooks/useAuth";
import styles from "./AppLayout.module.css";

const levelLabels: Record<string, string> = {
    leitor: "Leitor", editor: "Editor", gestor: "Gestor",
};

export function AccountMenu({ compact, container }: { compact: boolean; container: HTMLElement | null }) {
    const { user, logout } = useAuth();
    const notify = useToast();
    const { theme, toggleTheme } = useTheme();
    if (!user) return null;

    const name = user.name.trim() || "Minha conta";
    const initials = user.name.trim().split(/\s+/).slice(0, 2).map(word => word[0]).join("").toLocaleUpperCase("pt-BR");
    const role = user.role === "Admin" ? "Administrador" : levelLabels[user.nivel] ?? user.role;
    const ThemeIcon = theme === "dark" ? Sun : Moon;

    async function signOut() {
        try {
            await logout();
        } catch (error) {
            const message = getOperationError(error, "Não foi possível encerrar a sessão no servidor.");
            if (message) notify({ type: "error", message });
        }
    }

    return (
        <DropdownMenu.Root>
            <DropdownMenu.Trigger asChild>
                <Button variant="ghost" iconOnly={compact} aria-label={compact ? "Menu da conta de " + name : undefined} className={styles.accountButton}>
                    <span className={styles.avatar} aria-hidden="true">{initials || <UserRound size={16} />}</span>
                    {!compact && <><span className={styles.accountName}>{name}</span><ChevronDown size={14} aria-hidden="true" /></>}
                </Button>
            </DropdownMenu.Trigger>
            <DropdownMenu.Portal container={container ?? undefined}>
                <DropdownMenu.Content className={styles.accountMenu} align="end" sideOffset={8} collisionPadding={12}>
                    <DropdownMenu.Label className={styles.accountIdentity}>
                        <strong>{name}</strong>
                        <span>{role}</span>
                    </DropdownMenu.Label>
                    <DropdownMenu.Separator className={styles.menuSeparator} />
                    <DropdownMenu.Item className={styles.menuItem} onSelect={toggleTheme}>
                        <ThemeIcon size={17} aria-hidden="true" />
                        {theme === "dark" ? "Usar tema claro" : "Usar tema escuro"}
                    </DropdownMenu.Item>
                    <DropdownMenu.Item className={styles.menuItem} onSelect={() => void signOut()}>
                        <LogOut size={17} aria-hidden="true" /> Sair
                    </DropdownMenu.Item>
                </DropdownMenu.Content>
            </DropdownMenu.Portal>
        </DropdownMenu.Root>
    );
}
