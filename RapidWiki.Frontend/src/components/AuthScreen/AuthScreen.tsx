import { Eye, EyeOff } from "lucide-react";
import { useState, type ComponentPropsWithRef, type ReactNode } from "react";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, Input } from "@/design-system/Controls";
import { useAuth } from "@/hooks/useAuth";
import styles from "./AuthScreen.module.css";

export function AuthScreen({ title, description, children }: { title: string; description: string; children: ReactNode }) {
    const { theme } = useTheme();
    return (
        <main data-rw-theme={theme} className={styles.page} aria-labelledby="auth-title">
            <div className={styles.card}>
                <div className={styles.brand}><img src="/favicon.png" alt="" width={26} height={26} /> RapidWiki</div>
                <header className={styles.heading}>
                    <h1 id="auth-title">{title}</h1>
                    <p>{description}</p>
                </header>
                {children}
            </div>
        </main>
    );
}

export function PasswordInput(props: Omit<ComponentPropsWithRef<"input">, "type"> & { id: string; label: string }) {
    const [visible, setVisible] = useState(false);
    const { label, ...input } = props;
    const Icon = visible ? EyeOff : Eye;
    return (
        <div className={styles.password}>
            <Input {...input} type={visible ? "text" : "password"} />
            <Button variant="ghost" iconOnly aria-label={(visible ? "Ocultar " : "Mostrar ") + label}
                aria-controls={props.id} disabled={props.disabled} onClick={() => setVisible(value => !value)}>
                <Icon size={17} aria-hidden="true" />
            </Button>
        </div>
    );
}

export function SessionUnavailable() {
    const { refreshUser } = useAuth();
    return <AuthScreen title="Não foi possível verificar a sessão"
        description="A RapidWiki não conseguiu consultar sua sessão agora. Tente novamente para continuar.">
        <Button variant="primary" onClick={() => void refreshUser()}>Tentar novamente</Button>
    </AuthScreen>;
}
