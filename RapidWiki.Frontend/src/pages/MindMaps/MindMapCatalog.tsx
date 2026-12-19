import { Network, Plus } from "lucide-react";
import { useCallback, useState, type FormEvent } from "react";
import { Link, Navigate, useLocation, useParams, useSearchParams } from "react-router";

import { DepartmentSections, DraftSections } from "@/components/DepartmentSections/DepartmentSections";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink, Field, Input } from "@/design-system/Controls";
import { Pagination } from "@/design-system/DataTable";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import { listPage, withListPage } from "@/routes/contentNavigation";
import { useAuth } from "@/hooks/useAuth";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { getDepartmentById } from "@/services/departmentService";
import { listMindMaps } from "@/services/mindMapService";

import { mindMapOrigin } from "./mindMapNavigation";
import styles from "./MindMaps.module.css";

const dateFormat = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeZone: "America/Sao_Paulo" });

export function MindMapCatalog({ draftsOnly = false }: { draftsOnly?: boolean }) {
    const { theme } = useTheme();
    const { hash } = useLocation();
    const { departmentId } = useParams();
    const [params, setParams] = useSearchParams();
    const { can, hasRole } = useAuth();
    const canEdit = can("mapas-mentais.consultar-edicao") && (hasRole("Admin") || hasRole("Editor"));
    const drafts = draftsOnly || (canEdit && params.get("status") === "rascunhos");
    const search = params.get("search") ?? "";
    const [input, setInput] = useState({ search, value: search });
    const searchInput = input.search === search ? input.value : search;
    const page = listPage(params);
    const loadDepartment = useCallback(() => departmentId ? getDepartmentById(departmentId) : Promise.resolve(null), [departmentId]);
    const department = useMindMapQuery(loadDepartment, "Não foi possível carregar o departamento.");

    const load = useCallback((signal: AbortSignal) =>
        listMindMaps({ page, search: search || undefined, departamentoId: departmentId, rascunhos: drafts }, signal),
    [page, search, departmentId, drafts]);
    const catalog = useMindMapQuery(load, "Não foi possível carregar os mapas mentais.");

    if (draftsOnly && !canEdit) return <Navigate to="/departments" replace />;

    const pages = Math.max(1, Math.ceil((catalog.data?.totalItems ?? 0) / (catalog.data?.pageSize ?? 8)));

    function changePage(next: number) {
        setParams(previous => withListPage(previous, next));
    }

    function changeSearch(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const value = String(new FormData(event.currentTarget).get("search") ?? "").trim();
        setInput({ search: value, value });
        setParams(previous => {
            const next = withListPage(previous, 1);
            if (value) next.set("search", value);
            else next.delete("search");
            return next;
        });
    }

    function changeStatus(rascunhos: boolean) {
        setParams(previous => {
            const next = new URLSearchParams(previous);
            next.delete("page");
            if (rascunhos) next.set("status", "rascunhos");
            else next.delete("status");
            return next;
        });
    }

    if (departmentId && department.loading) return <p role="status" className={styles.state} data-rw-theme={theme}>Carregando departamento…</p>;
    if (departmentId && !department.data) {
        return (
            <div className={styles.state} data-rw-theme={theme} role="alert">
                <p>{department.error ?? "Departamento não encontrado."}</p>
                {department.error && <Button onClick={department.retry}>Tentar novamente</Button>}
            </div>
        );
    }

    return (
        <div className={styles.page} data-rw-theme={theme}>
            <header className={styles.header}>
                <div>
                    {department.data && <p className={styles.department}>{department.data.name}</p>}
                    <h1>{draftsOnly ? "Rascunhos de mapas mentais" : "Mapas mentais"}</h1>
                    <p>{draftsOnly
                        ? "Mapas em preparação e revisões aguardando publicação."
                        : "Explore processos e conhecimentos em mapas visuais deste departamento."}</p>
                </div>
                {canEdit && (
                    <ButtonLink variant="primary" to={`/mind-maps/new${mindMapOrigin(departmentId, drafts, params, hash)}`}>
                        <Plus size={17} aria-hidden="true" /> Novo mapa mental
                    </ButtonLink>
                )}
            </header>
            {departmentId && <DepartmentSections departmentId={departmentId} active="mind-maps" />}
            {draftsOnly && <DraftSections active="mind-maps" />}

            <div className={styles.toolbar}>
                <form className={styles.search} onSubmit={changeSearch} role="search" aria-label="Mapas mentais">
                    <Field label="Buscar mapas mentais">
                        {props => <Input {...props} name="search" type="search" value={searchInput}
                            onChange={event => setInput({ search, value: event.target.value })} maxLength={200} />}
                    </Field>
                    <Button type="submit">Buscar</Button>
                    {search && <Button variant="ghost" onClick={() => {
                        const next = withListPage(params, 1);
                        next.delete("search");
                        setInput({ search: "", value: "" });
                        setParams(next);
                    }}>Limpar busca</Button>}
                </form>
                {canEdit && !draftsOnly && (
                    <div className={styles.segment} role="group" aria-label="Status do mapa">
                        <Button variant="ghost" aria-pressed={!drafts} onClick={() => changeStatus(false)}>Publicados</Button>
                        <Button variant="ghost" aria-pressed={drafts} onClick={() => changeStatus(true)}>Rascunhos</Button>
                    </div>
                )}
            </div>

            {catalog.loading ? (
                <p role="status" className={styles.state}>Carregando mapas mentais…</p>
            ) : catalog.error ? (
                <Callout tone="danger" role="alert" title={catalog.error}>
                    <Button onClick={catalog.retry}>Tentar novamente</Button>
                </Callout>
            ) : catalog.data?.items.length ? (
                <ul className={styles.catalog}>
                    {catalog.data.items.map(item => (
                        <li key={item.id}>
                            <Link className={styles.card}
                                to={`/mind-maps/${item.id}${drafts ? "/edit" : ""}${mindMapOrigin(departmentId, drafts, params, hash)}`}>
                                <span className={styles.cardIcon}><Network size={20} aria-hidden="true" /></span>
                                <div className={styles.cardBody}>
                                    <Badge tone={drafts ? "neutral" : "success"}>
                                        {drafts ? (item.versaoPublicada ? "Em revisão" : "Rascunho") : "Publicado"}
                                    </Badge>
                                    <h2>{item.titulo}</h2>
                                    {item.descricao && <p>{item.descricao}</p>}
                                    <small>{item.autor.nome} <span aria-hidden="true">·</span>{" "}
                                        <time dateTime={item.atualizadoEm}>{dateFormat.format(new Date(item.atualizadoEm))}</time>
                                    </small>
                                </div>
                            </Link>
                        </li>
                    ))}
                </ul>
            ) : (
                <EmptyState title="Nenhum mapa mental encontrado"
                    description={search ? "Experimente outro termo ou limpe a busca." : drafts ? "Os rascunhos disponíveis aparecem aqui." : "Os mapas publicados aparecem aqui."}
                    action={page > pages ? <Button onClick={() => changePage(pages)}>Voltar à última página</Button> : undefined} />
            )}

            {catalog.data && pages > 1 && page <= pages &&
                <Pagination page={page} totalPages={pages} onChange={changePage} label="Páginas de mapas mentais" />}
        </div>
    );
}

export function DraftMindMapCatalog() {
    return <MindMapCatalog draftsOnly />;
}
