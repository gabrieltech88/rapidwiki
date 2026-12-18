import { isAxiosError } from "axios";
import { useState, type FormEvent } from "react";
import { Link, Navigate, useLocation } from "react-router";
import { AuthScreen, PasswordInput, SessionUnavailable } from "@/components/AuthScreen/AuthScreen";
import styles from "@/components/AuthScreen/AuthScreen.module.css";
import { LoadingScreen } from "@/components/LoadingScreen/LoadingScreen";
import { Button, Field, Input } from "@/design-system/Controls";
import { Callout } from "@/design-system/Feedback";
import { useAuth } from "@/hooks/useAuth";
import { getLoginDestination } from "@/routes/loginDestination";

export function Login() {
    const { state } = useLocation();
    const destination = getLoginDestination(state);
    const { login, user, isLoading, sessionUnavailable } = useAuth();
    const [pending, setPending] = useState(false);
    const [error, setError] = useState("");

    if (isLoading && !pending) return <LoadingScreen />;
    if (sessionUnavailable) return <SessionUnavailable />;
    if (user?.mustChangePassword) return <Navigate to="/change-password" replace state={{ destination }} />;
    if (user) return <Navigate to={destination} replace />;

    async function submit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (pending || isLoading) return;
        const data = new FormData(event.currentTarget);
        setPending(true);
        setError("");
        try {
            const outcome = await login(String(data.get("email")).trim(), String(data.get("password")));
            if (outcome === "not-established") {
                setError("A sessão não foi estabelecida. Entre novamente.");
            }
        } catch (problem) {
            const status = isAxiosError(problem) ? problem.response?.status : undefined;
            setError(status === 403 || status === 401 || status === 400
                ? "E-mail ou senha inválidos."
                : "Não foi possível entrar agora. Tente novamente.");
        } finally {
            setPending(false);
        }
    }

    return (
        <AuthScreen title="Acesse sua conta" description="Entre para acessar a base de conhecimento da RapidWiki.">
            <form className={styles.form} onSubmit={submit} aria-busy={pending}>
                <Field id="email" label="E-mail" required>
                    {props => <Input {...props} name="email" type="email" autoComplete="username" disabled={pending} />}
                </Field>
                <Field id="password" label="Senha" required>
                    {props => <PasswordInput {...props} name="password" label="senha" autoComplete="current-password" disabled={pending} />}
                </Field>
                <Link className={styles.link} to="/forgot-password" state={{ destination }}>Esqueci minha senha</Link>
                <div aria-live="polite">{error && <Callout tone="danger" title={error} />}</div>
                <Button type="submit" variant="primary" loading={pending} disabled={isLoading}>{pending ? "Entrando…" : "Entrar"}</Button>
            </form>
        </AuthScreen>
    );
}
