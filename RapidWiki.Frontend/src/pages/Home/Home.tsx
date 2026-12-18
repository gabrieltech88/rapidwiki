import { ArrowUpRight, Building2, ClipboardList, FileText, Megaphone, Search } from "lucide-react";
import { useEffect, useRef, useState, type ReactNode } from "react";
import { Link, useSearchParams } from "react-router";
import { ProcedureItem } from "@/components/ProcedureItem/ProcedureItem";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, Field, Input } from "@/design-system/Controls";
import { Pagination } from "@/design-system/DataTable";
import { Callout, EmptyState } from "@/design-system/Feedback";
import { useAuth } from "@/hooks/useAuth";
import { getHomeProcedures } from "@/services/procedureService";
import styles from "./Home.module.css";

function ProcedureSearch({ shortcuts }: { shortcuts: ReactNode }) {
    const [params, setParams] = useSearchParams();
    const term = params.get("q") ?? "";
    const page = Math.max(1, Number.parseInt(params.get("page") ?? "1", 10) || 1);
    const [retry, setRetry] = useState(0);
    const key = JSON.stringify([term, page, retry]);
    const previousTerm = useRef(term);
    const resultsHeading = useRef<HTMLHeadingElement>(null);
    const focusResults = useRef(false);
    const [result, setResult] = useState<{ key: string; data?: Awaited<ReturnType<typeof getHomeProcedures>> }>();
    const current = result?.key === key ? result : undefined;

    useEffect(() => {
        const controller = new AbortController();
        const delay = previousTerm.current === term ? 0 : 300;
        previousTerm.current = term;
        const timer = window.setTimeout(async () => {
            try {
                const data = await getHomeProcedures(page, term, controller.signal);
                if (!controller.signal.aborted) setResult({ key, data });
            } catch {
                if (!controller.signal.aborted) setResult({ key });
            }
        }, delay);
        return () => { window.clearTimeout(timer); controller.abort(); };
    }, [key, page, term]);

    useEffect(() => {
        if (current && focusResults.current) {
            focusResults.current = false;
            resultsHeading.current?.focus();
        }
    }, [current]);

    function updateSearch(value: string) {
        focusResults.current = false;
        const next = new URLSearchParams(params);
        next.delete("page");
        if (value) next.set("q", value);
        else next.delete("q");
        setParams(next, { replace: true });
    }

    return (
        <>
            <div className={styles.search} role="search" aria-label="Procedimentos">
                <Field id="home-search" label="Buscar procedimentos">
                    {props => <div className={styles.searchControl}>
                        <Search size={19} aria-hidden="true" />
                        <Input {...props} type="search" value={term} onChange={event => updateSearch(event.target.value)}
                            placeholder="Busque pelo assunto ou título" />
                    </div>}
                </Field>
            </div>
            {shortcuts}
            <section className={styles.results} aria-labelledby="home-results">
                <div className={styles.resultHeading}>
                    <h2 id="home-results" ref={resultsHeading} tabIndex={-1}>{term.trim() ? "Resultados da busca" : "Procedimentos recentes"}</h2>
                    <span role="status">
                        {!current ? "Carregando…" : current.data ? current.data.totalItems + " resultado(s)" : ""}
                    </span>
                </div>
                {current && (current.data
                    ? current.data.items.length > 0
                        ? <div className={styles.list}>
                            {current.data.items.map(procedure => <ProcedureItem key={procedure.id} procedure={procedure} />)}
                        </div>
                        : <EmptyState title="Nenhum procedimento encontrado" description={term ? "Experimente outro termo ou limpe a busca." : "Os procedimentos publicados que você pode acessar aparecem aqui."}
                            action={term ? <Button onClick={() => { updateSearch(""); document.getElementById("home-search")?.focus(); }}>Limpar busca</Button> : page > 1 ? <Button onClick={() => updateSearch(term)}>Voltar à primeira página</Button> : undefined} />
                    : <div className={styles.error}>
                        <Callout tone="danger" title="Não foi possível carregar os procedimentos." role="alert" />
                        <Button onClick={() => setRetry(value => value + 1)}>Tentar novamente</Button>
                    </div>)}
                {current?.data && current.data.totalPages > 1 && (
                    <Pagination page={page} totalPages={current.data.totalPages} label="Páginas de procedimentos" onChange={value => {
                        focusResults.current = true;
                        const next = new URLSearchParams(params);
                        if (value === 1) next.delete("page");
                        else next.set("page", String(value));
                        setParams(next);
                    }} />
                )}
            </section>
        </>
    );
}

export function Home() {
    const { theme } = useTheme();
    const { can, hasRole } = useAuth();
    const canEdit = hasRole("Admin") || hasRole("Editor");
    const shortcuts = [
        { to: "/procedures/new", label: "Novo procedimento", icon: FileText, allowed: canEdit && can("procedimentos.criar") },
        { to: "/departments", label: "Departamentos", icon: Building2, allowed: can("departamentos.listar") },
        { to: "/avisos", label: "Mural de avisos", icon: Megaphone, allowed: can("comunicacao.consultar-avisos") },
        { to: "/gmuds", label: "GMUDs", icon: ClipboardList, allowed: can("gmuds.listar") },
        { to: "/drafts", label: "Rascunhos", icon: FileText, allowed: canEdit && can("procedimentos.listar-rascunhos") },
        { to: "/drafts/mind-maps", label: "Rascunhos de mapas", icon: FileText,
            allowed: canEdit && !can("procedimentos.listar-rascunhos") && can("mapas-mentais.consultar-edicao") },
    ].filter(item => item.allowed);

    const quickLinks = shortcuts.length > 0 && (
        <nav aria-label="Atalhos da página inicial" className={styles.shortcuts}>
            {shortcuts.map(({ to, label, icon: Icon }) => (
                <Link key={to} to={to}><Icon size={17} aria-hidden="true" /> {label}<ArrowUpRight size={14} aria-hidden="true" /></Link>
            ))}
        </nav>
    );
    return (
        <div data-rw-theme={theme} className={styles.home}>
            <header className={styles.header}>
                <h1>Base de conhecimento</h1>
                <p>Encontre procedimentos e acesse os módulos da RapidWiki.</p>
            </header>
            {can("procedimentos.listar") ? <ProcedureSearch shortcuts={quickLinks} /> : quickLinks}
        </div>
    );
}
