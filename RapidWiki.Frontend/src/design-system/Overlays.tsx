import { AlertDialog } from "@base-ui/react/alert-dialog";
import * as DropdownMenu from "@radix-ui/react-dropdown-menu";
import { ChevronDown } from "lucide-react";
import { useRef, type ReactElement, type ReactNode } from "react";
import { Button, type ButtonVariant } from "./Controls";
import styles from "./Overlays.module.scss";

interface ConfirmDialogProps {
    container?: HTMLElement | null;
    trigger: ReactElement;
    title: string;
    description: string;
    confirmLabel: string;
    confirmDisabled?: boolean;
    variant?: "primary" | "danger";
    onConfirm: () => void;
}

export function ConfirmDialog({
    container, trigger, title, description, confirmLabel, confirmDisabled, variant = "primary", onConfirm,
}: ConfirmDialogProps) {
    const cancel = useRef<HTMLButtonElement>(null);
    return (
        <AlertDialog.Root>
            <AlertDialog.Trigger render={trigger} />
            <AlertDialog.Portal container={container}>
                <AlertDialog.Backdrop className={styles.backdrop} />
                <AlertDialog.Popup className={styles.dialog} initialFocus={cancel}>
                    <AlertDialog.Title className={styles.title}>{title}</AlertDialog.Title>
                    <AlertDialog.Description className={styles.description}>{description}</AlertDialog.Description>
                    <div className={styles.actions}>
                        <AlertDialog.Close render={<Button ref={cancel}>Cancelar</Button>} />
                        <AlertDialog.Close disabled={confirmDisabled}
                            render={<Button variant={variant} onClick={onConfirm}>{confirmLabel}</Button>} />
                    </div>
                </AlertDialog.Popup>
            </AlertDialog.Portal>
        </AlertDialog.Root>
    );
}

interface ActionMenuItem {
    label: string;
    icon?: ReactNode;
    disabled?: boolean;
    onSelect?: () => HTMLElement | null | void;
}

export function ActionMenu({ label, items, container, variant = "secondary" }: {
    label: string;
    items: ActionMenuItem[];
    container?: HTMLElement | null;
    variant?: ButtonVariant;
}) {
    const focusAfterClose = useRef<HTMLElement | null>(null);
    return (
        <DropdownMenu.Root>
            <DropdownMenu.Trigger asChild>
                <Button variant={variant}>{label}<ChevronDown size={15} aria-hidden="true" /></Button>
            </DropdownMenu.Trigger>
            <DropdownMenu.Portal container={container ?? undefined}>
                <DropdownMenu.Content className={styles.menu} align="start" sideOffset={6} collisionPadding={12}
                    onCloseAutoFocus={event => {
                        const target = focusAfterClose.current;
                        focusAfterClose.current = null;
                        if (target?.isConnected) {
                            event.preventDefault();
                            target.focus();
                        }
                    }}>
                    {items.map(({ label, icon, disabled, onSelect }) => (
                        <DropdownMenu.Item key={label} className={styles.menuItem} disabled={disabled}
                            onSelect={() => { focusAfterClose.current = onSelect?.() ?? null; }}>
                            {icon}{label}
                        </DropdownMenu.Item>
                    ))}
                </DropdownMenu.Content>
            </DropdownMenu.Portal>
        </DropdownMenu.Root>
    );
}
