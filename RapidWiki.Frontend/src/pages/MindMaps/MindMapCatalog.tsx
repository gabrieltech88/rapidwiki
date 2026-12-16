import { ChevronLeft, ChevronRight, Network, Plus, Search } from "lucide-react";
import { useCallback, type FormEvent } from "react";
import { Link, Navigate, useParams, useSearchParams } from "react-router";

import { DepartmentSections, DraftSections } from "@/components/DepartmentSections/DepartmentSections";
import { useAuth } from "@/hooks/useAuth";
import { useMindMapQuery } from "@/hooks/useMindMapQuery";
import { getDepartmentById } from "@/services/departmentService";
import { listMindMaps } from "@/services/mindMapService";

import { mindMapOrigin } from "./mindMapNavigation";
import styles from "./MindMaps.module.css";

const dateFormat = new Intl.DateTimeFormat("pt-BR", { dateStyle: "medium", timeZone: "America/Sao_Paulo" });

export function MindMapCatalog({ draftsOnly = false }: { draftsOnly?: boolean }) {
    const { departmentId } = useParams();
    const [params, setParams] = useSearchParams();
    const { can, hasRole } = useAuth();
    const canEdit = can("mapas-mentais.consultar-edicao") && (hasRole("Admin") || hasRole("Editor"));
    const drafts = draftsOnly || (canEdit && params.get("status") === "rascunhos");
    const search = params.get("search") ?? "";
    const page = Math.max(1, Math.min(268435455, Math.trunc(Number(params.get("page"))) || 1));
    const loadDepartment = useCallback(() => departmentId ? getDepartmentById(departmentId) : Promise.resolve(null), [departmentId]);
    const department = useMindMapQuery(loadDepartment, "Não foi possível carregar o departamento.");

    const load = useCallback((signal: AbortSignal) =>
        listMindMaps({ page, search: search || undefined, departamentoId: departmentId, rascunhos: drafts }, signal),
    [page, search, departmentId, drafts]);
    const catalog = useMindMapQuery(load, "Não foi possível carregar os mapas mentais.");

    if (draftsOnly && !canEdit) return <Navigate to="/departments" replace />;

    const pages = Math.max(1, Math.ceil((catalog.data?.totalItems ?? 0) / (catalog.data?.pageSize ?? 8)));

    function changePage(next: number) {
        setParams(previous => {
            const updated = new URLSearchParams(previous);
            if (next === 1) updated.delete("page");
            else updated.set("page", String(next));
            return updated;
        });
    }

    function changeSearch(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const value = String(new FormData(event.currentTarget).get("search") ?? "").trim();
        setParams(previous => {
            const next = new URLSearchParams(previous);
            next.delete("page");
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

    if (departmentId && department.loading) return <p role="status" className={styles.state}>Carregando departamento…</p>;
    if (departmentId && !department.data) {
        return (
            <div className={styles.state} role="alert">
                <p>{department.error ?? "Departamento não encontrado."}</p>
                {department.error && <button className={styles.button} onClick={department.retry}>Tentar novamente</button>}
            </div>
        );
    }

    return (
        <div className={styles.page}>
            <header className={styles.header}>
                <div>
                    {department.data && <p className={styles.department}>{department.data.name}</p>}
                    <h1>{draftsOnly ? "Rascunhos de mapas mentais" : "Mapas mentais"}</h1>
                    <p>{draftsOnly
                        ? "Mapas em preparação e revisões aguardando publicação."
                        : "Explore processos e conhecimentos em mapas visuais deste departamento."}</p>
                </div>
                {canEdit && (
                    <Link to={`/mind-maps/new${mindMapOrigin(departmentId, drafts)}`} className={styles.primary}>
                        <Plus size={17} /> Novo mapa mental
                    </Link>
                )}
            </header>
            {departmentId && <DepartmentSections departmentId={departmentId} active="mind-maps" />}
            {draftsOnly && <DraftSections active="mind-maps" />}

            <div className={styles.toolbar}>
                <form className={styles.search} onSubmit={changeSearch}>
                    <Search size={16} aria-hidden="true" />
                    <input key={search} name="search" type="search" aria-label="Pesquisar mapas mentais"
                        placeholder="Pesquisar mapas mentais…" defaultValue={search} maxLength={200} />
                    <button type="submit" className={styles.button}>Buscar</button>
                </form>
                {canEdit && !draftsOnly && (
                    <div className={styles.segment} role="group" aria-label="Status do mapa">
                        <button type="button" aria-pressed={!drafts} onClick={() => changeStatus(false)}>Publicados</button>
                        <button type="button" aria-pressed={drafts} onClick={() => changeStatus(true)}>Rascunhos</button>
                    </div>
                )}
            </div>

            {catalog.loading ? (
                <p role="status" className={styles.state}>Carregando mapas mentais…</p>
            ) : catalog.error ? (
                <div role="alert" className={styles.state}>
                    <p>{catalog.error}</p>
                    <button className={styles.button} onClick={catalog.retry}>Tentar novamente</button>
                </div>
            ) : catalog.data?.items.length ? (
                <ul className={styles.catalog}>
                    {catalog.data.items.map(item => (
                        <li key={item.id}>
                            <Link className={styles.card}
                                to={`/mind-maps/${item.id}${drafts ? "/edit" : ""}${mindMapOrigin(departmentId, drafts)}`}>
                                <span className={styles.cardIcon}><Network size={20} aria-hidden="true" /></span>
                                <div className={styles.cardBody}>
                                    <span className={styles.badge}>
                                        {drafts ? (item.versaoPublicada ? "Em revisão" : "Rascunho") : "Publicado"}
                                    </span>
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
                <div className={styles.state}>
                    <Network size={28} aria-hidden="true" />
                    <p>{search ? "Nenhum mapa mental corresponde à pesquisa." : drafts ? "Nenhum rascunho disponível." : "Nenhum mapa mental publicado."}</p>
                    {page > pages && <button className={styles.button} onClick={() => changePage(pages)}>Voltar à última página</button>}
                </div>
            )}

            {catalog.data && pages > 1 && page <= pages && (
                <nav className={styles.pagination} aria-label="Paginação dos mapas mentais">
                    <button className={styles.button} aria-label="Página anterior" disabled={page <= 1} onClick={() => changePage(page - 1)}>
                        <ChevronLeft size={18} />
                    </button>
                    <span>Página {page} de {pages}</span>
                    <button className={styles.button} aria-label="Próxima página" disabled={page >= pages} onClick={() => changePage(page + 1)}>
                        <ChevronRight size={18} />
                    </button>
                </nav>
            )}
        </div>
    );
}
