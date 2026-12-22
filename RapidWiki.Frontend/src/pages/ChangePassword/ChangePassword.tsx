import { useState, type FormEvent } from "react";
import { Navigate, useLocation } from "react-router";
import { getOperationError } from "@/api/operationError";
import { AuthScreen, PasswordInput, SessionUnavailable } from "@/components/AuthScreen/AuthScreen";
import styles from "@/components/AuthScreen/AuthScreen.module.css";
import { LoadingScreen } from "@/components/LoadingScreen/LoadingScreen";
import { useToast } from "@/contexts/ToastContext";
import { Button, Field } from "@/design-system/Controls";
import { Callout } from "@/design-system/Feedback";
import { useAuth } from "@/hooks/useAuth";
import { getLoginDestination } from "@/routes/loginDestination";
import { changePassword } from "@/services/authService";

export function ChangePassword() {
    const { state } = useLocation();
    const destination = getLoginDestination(state);
    const { user, isLoading, sessionUnavailable, refreshUser } = useAuth();
    const notify = useToast();
    const [saving, setSaving] = useState(false);
    const [error, setError] = useState("");

    if (isLoading) return <LoadingScreen />;
    if (sessionUnavailable) return <SessionUnavailable />;
    if (!user) return <Navigate to="/login" replace state={{ destination }} />;
    if (!user.mustChangePassword) return <Navigate to={destination} replace />;

    async function submit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (saving) return;
        const data = new FormData(event.currentTarget);
        const currentPassword = String(data.get("current"));
        const newPassword = String(data.get("next"));
        if (newPassword !== data.get("confirmation")) {
            setError("As novas senhas não coincidem.");
            return;
        }
        if (newPassword === currentPassword) {
            setError("A nova senha deve ser diferente da senha atual.");
            return;
        }
        setSaving(true);
        setError("");
        try {
            await changePassword({ currentPassword, newPassword });
            notify({ type: "success", message: "Senha alterada com sucesso." });
            await refreshUser();
        } catch (problem) {
            setError(getOperationError(problem, "Não foi possível alterar a senha.",
                "Verifique a senha atual e os requisitos da nova senha.") ?? "");
        } finally {
            setSaving(false);
        }
    }

    return (
        <AuthScreen title="Altere sua senha" description="Crie uma nova senha para continuar na RapidWiki.">
            <form className={styles.form} onSubmit={submit} aria-busy={saving}>
                <Field id="current" label="Senha atual" required>
                    {props => <PasswordInput {...props} name="current" label="senha atual" autoComplete="current-password" disabled={saving} />}
                </Field>
                <Field id="next" label="Nova senha" required>
                    {props => <PasswordInput {...props} name="next" label="nova senha" autoComplete="new-password" disabled={saving} />}
                </Field>
                <Field id="confirmation" label="Confirme a nova senha" required>
                    {props => <PasswordInput {...props} name="confirmation" label="confirmação" autoComplete="new-password" disabled={saving} />}
                </Field>
                <div aria-live="polite">{error && <Callout tone="danger" title={error} />}</div>
                <Button variant="primary" type="submit" loading={saving}>{saving ? "Alterando…" : "Alterar senha"}</Button>
            </form>
        </AuthScreen>
    );
}
