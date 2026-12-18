import { isAxiosError } from "axios";
import { useEffect, useState, type FormEvent } from "react";
import { Link, useLocation, useNavigate } from "react-router";
import { getOperationError } from "@/api/operationError";
import { AuthScreen, PasswordInput } from "@/components/AuthScreen/AuthScreen";
import styles from "@/components/AuthScreen/AuthScreen.module.css";
import { useToast } from "@/contexts/ToastContext";
import { Button, Field, Input } from "@/design-system/Controls";
import { Callout } from "@/design-system/Feedback";
import { useAuth } from "@/hooks/useAuth";
import { getLoginDestination } from "@/routes/loginDestination";
import { requestPasswordReset, resetPassword } from "@/services/authService";

const requirements = "Use pelo menos 6 caracteres, com uma letra maiúscula, uma minúscula, um número e um símbolo.";
const invalidLink = "O link de redefinição é inválido ou expirou.";

export function ForgotPassword() {
    const { state } = useLocation();
    const destination = getLoginDestination(state);
    const [working, setWorking] = useState(false);
    const [error, setError] = useState("");
    const [message, setMessage] = useState("");

    async function submit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (working || message) return;
        const email = String(new FormData(event.currentTarget).get("email")).trim();
        setWorking(true);
        setError("");
        try {
            setMessage(await requestPasswordReset(email));
        } catch (problem) {
            setError(getOperationError(problem, "Não foi possível enviar a solicitação.", "Informe um e-mail válido.") ?? "");
        } finally {
            setWorking(false);
        }
    }

    return (
        <AuthScreen title="Recupere sua senha" description="Informe o e-mail cadastrado para solicitar um link de redefinição.">
            <div aria-live="polite">{message && <Callout tone="success" title={message} />}</div>
            {!message && <form className={styles.form} onSubmit={submit} aria-busy={working}>
                <Field id="recovery-email" label="E-mail" required>
                    {props => <Input {...props} name="email" type="email" autoComplete="email" maxLength={254} disabled={working} />}
                </Field>
                <div aria-live="polite">{error && <Callout tone="danger" title={error} />}</div>
                <Button type="submit" variant="primary" loading={working}>{working ? "Enviando…" : "Enviar link"}</Button>
            </form>}
            <Link className={styles.link} to="/login" state={{ destination }}>Voltar ao login</Link>
        </AuthScreen>
    );
}

export function ResetPassword() {
    const location = useLocation();
    const navigate = useNavigate();
    const { refreshUser } = useAuth();
    const notify = useToast();
    const [link, setLink] = useState(() => {
        const params = new URLSearchParams(location.hash.slice(1));
        const email = params.get("email") ?? "";
        const token = params.get("token") ?? "";
        return email.length > 0 && email.length <= 254 && /^[A-Za-z0-9_-]{1,2048}$/.test(token) ? { email, token } : null;
    });
    const [working, setWorking] = useState(false);
    const [error, setError] = useState("");

    useEffect(() => {
        if (window.location.hash)
            window.history.replaceState(window.history.state, "", window.location.pathname + window.location.search);
    }, []);

    async function submit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (!link || working) return;
        const data = new FormData(event.currentTarget);
        const password = String(data.get("password"));
        setError("");
        if (password !== data.get("confirmation")) {
            setError("As senhas não coincidem.");
            return;
        }
        if (password.length < 6 || !/[A-Z]/.test(password) || !/[a-z]/.test(password) ||
            !/[0-9]/.test(password) || !/[^a-zA-Z0-9]/.test(password)) {
            setError(requirements);
            return;
        }

        setWorking(true);
        try {
            await resetPassword(link.email, link.token, password);
            await refreshUser();
            notify({ type: "success", message: "Senha redefinida. Entre com a nova senha." });
            navigate("/login", { replace: true });
        } catch (problem) {
            const code = isAxiosError<{ code?: string }>(problem) ? problem.response?.data?.code : undefined;
            if (code === "invalid_reset_link") setLink(null);
            else setError(getOperationError(problem, "Não foi possível redefinir a senha.",
                code === "password_policy" ? requirements : invalidLink) ?? "");
        } finally {
            setWorking(false);
        }
    }

    return (
        <AuthScreen title="Redefina sua senha" description="Escolha uma nova senha para acessar a RapidWiki.">
            <meta name="referrer" content="no-referrer" />
            {link ? <form className={styles.form} onSubmit={submit} aria-busy={working}>
                <Field id="reset-password" label="Nova senha" hint={requirements} required>
                    {props => <PasswordInput {...props} name="password" label="nova senha" autoComplete="new-password" maxLength={256} disabled={working} />}
                </Field>
                <Field id="reset-confirm" label="Confirme a nova senha" required>
                    {props => <PasswordInput {...props} name="confirmation" label="confirmação" autoComplete="new-password" maxLength={256} disabled={working} />}
                </Field>
                <div aria-live="polite">{error && <Callout tone="danger" title={error} />}</div>
                <Button type="submit" variant="primary" loading={working}>{working ? "Redefinindo…" : "Redefinir senha"}</Button>
            </form> : <Callout tone="warning" title={invalidLink} role="status" />}
            <Link className={styles.link} to="/forgot-password">Solicitar um novo link</Link>
            <Link className={styles.link} to="/login">Voltar ao login</Link>
        </AuthScreen>
    );
}
