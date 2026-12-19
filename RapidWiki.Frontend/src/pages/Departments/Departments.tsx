import { Building2, ChevronRight, Files, FileText, LoaderCircle, Network, Search, Star } from "lucide-react";
import { useEffect, useRef, useState, type MouseEvent } from "react";
import { Link } from "react-router";

import { useTheme } from "@/contexts/ThemeContext";
import { useToast } from "@/contexts/ToastContext";
import { useDepartmentFavorites } from "@/hooks/useDepartmentFavorites";
import { getDepartments } from "@/services/departmentService";

import type { Department } from "@/types/Department";

import styles from "./Departments.module.css";

type DepartmentsLoad =
    | { status: "loading" | "error" }
    | { status: "ready"; departments: Department[] };

function normalizeSearch(value: string) {
    return value.normalize("NFD").replace(/\p{Diacritic}/gu, "").toLocaleLowerCase("pt-BR");
}

export function Departments() {
    const { theme } = useTheme();
    const [query, setQuery] = useState("");
    const [favoritesOnly, setFavoritesOnly] = useState(false);
    const [load, setLoad] = useState<DepartmentsLoad>({ status: "loading" });
    const [loadAttempt, setLoadAttempt] = useState(0);
    const favoritesFilter = useRef<HTMLButtonElement>(null);
    const { favorites, pendingIds, reloadFavorites, toggleFavorite } = useDepartmentFavorites();
    const notify = useToast();

    useEffect(() => {
        const controller = new AbortController();

        getDepartments(controller.signal).then(
            (departments) => {
                if (!controller.signal.aborted) {
                    setLoad({ status: "ready", departments });
                }
            },
            () => {
                if (!controller.signal.aborted) {
                    setLoad({ status: "error" });
                }
            },
        );

        return () => controller.abort();
    }, [loadAttempt]);

    const favoriteIds = new Set(
        favorites.status === "ready" ? favorites.departments.map(({ id }) => id) : [],
    );
    const departments = load.status === "ready" ? load.departments : [];
    const filtered = favoritesOnly ? departments.filter(({ id }) => favoriteIds.has(id)) : departments;
    const search = normalizeSearch(query.trim());
    const visible = filtered.filter(({ name }) => normalizeSearch(name).includes(search));

    const isLoading = load.status === "loading" || (favoritesOnly && favorites.status === "loading");
    const canShowResults = load.status === "ready" && (!favoritesOnly || favorites.status === "ready");

    async function handleFavorite(event: MouseEvent<HTMLButtonElement>, department: Department) {
        const button = event.currentTarget;
        if (button.getAttribute("aria-disabled") === "true") {
            return;
        }

        try {
            const result = await toggleFavorite(department);

            if (!result) {
                return;
            }

            if (result === "removed" && favoritesOnly && document.activeElement === button) {
                favoritesFilter.current?.focus();
            }

            notify({
                type: "success",
                message: result === "added"
                    ? `Departamento “${department.name}” adicionado aos favoritos.`
                    : `Departamento “${department.name}” removido dos favoritos.`,
            });
        } catch {
            notify({
                type: "error",
                message: `Não foi possível atualizar os favoritos para ${department.name}. Tente novamente.`,
            });
        }
    }

    function retryDepartments() {
        setLoad({ status: "loading" });
        setLoadAttempt((attempt) => attempt + 1);
    }

    let emptyMessage = "Nenhum departamento corresponde à pesquisa.";
    if (departments.length === 0) {
        emptyMessage = "Você ainda não tem acesso a nenhum departamento.";
    } else if (favoritesOnly && filtered.length === 0) {
        emptyMessage = "Nenhum departamento favorito. Use a estrela em um card da lista Todos para adicionar.";
    }

    return (
        <section className={styles.page} data-rw-theme={theme} aria-labelledby="departments-title">
            <header className={styles.header}>
                <h1 id="departments-title">Departamentos</h1>
                <p>Encontre os procedimentos e arquivos dos departamentos aos quais você tem acesso.</p>
            </header>

            <div className={styles.controls}>
                <label className={styles.search}>
                    <Search size={17} aria-hidden="true" />
                    <input
                        type="search"
                        aria-label="Pesquisar por nome do departamento"
                        placeholder="Pesquisar departamento"
                        value={query}
                        onChange={(event) => setQuery(event.target.value)}
                    />
                </label>

                <div className={styles.filters} role="group" aria-label="Filtrar departamentos">
                    <button type="button" aria-pressed={!favoritesOnly} onClick={() => setFavoritesOnly(false)}>
                        Todos
                    </button>
                    <button
                        type="button"
                        ref={favoritesFilter}
                        aria-pressed={favoritesOnly}
                        onClick={() => setFavoritesOnly(true)}
                    >
                        <Star size={15} aria-hidden="true" /> Favoritos
                    </button>
                </div>
            </div>

            <div className={styles.metadata}>
                <span role="status">
                    {canShowResults && (visible.length === 1 ? "1 departamento" : `${visible.length} departamentos`)}
                </span>
            </div>

            {load.status === "error" && (
                <div className={styles.notice}>
                    <p role="alert">Não foi possível carregar os departamentos.</p>
                    <button className={styles.retry} type="button" onClick={retryDepartments}>Tentar novamente</button>
                </div>
            )}

            {favorites.status === "error" && (
                <div className={styles.notice}>
                    <p role="alert">Não foi possível carregar os favoritos.</p>
                    <button className={styles.retry} type="button" onClick={reloadFavorites}>Recarregar favoritos</button>
                </div>
            )}

            {isLoading && (
                <p className={styles.notice} role="status">
                    <LoaderCircle className={styles.spinner} size={17} aria-hidden="true" />
                    {load.status === "loading" ? "Carregando departamentos…" : "Carregando favoritos…"}
                </p>
            )}

            {canShowResults && (
                visible.length > 0 ? (
                    <ul className={styles.grid} role="list">
                        {visible.map((department) => {
                            const isFavorite = favoriteIds.has(department.id);
                            const isPending = pendingIds.has(department.id);
                            const favoriteLabel = isFavorite ? "Remover dos favoritos" : "Adicionar aos favoritos";
                            const path = `/departments/${department.id}`;

                            return (
                                <li key={department.id} className={styles.card}>
                                    <div className={styles.cardHeader}>
                                        <span className={styles.departmentIcon}><Building2 size={18} aria-hidden="true" /></span>
                                        <h2>{department.name}</h2>
                                        <button
                                            className={styles.favoriteButton}
                                            type="button"
                                            aria-label={`Favorito: ${department.name}`}
                                            title={favoriteLabel}
                                            aria-pressed={isFavorite}
                                            aria-busy={isPending}
                                            aria-disabled={isPending || favorites.status !== "ready"}
                                            onClick={(event) => void handleFavorite(event, department)}
                                        >
                                            {isPending
                                                ? <LoaderCircle className={styles.spinner} size={18} aria-hidden="true" />
                                                : <Star size={18} aria-hidden="true" />}
                                        </button>
                                    </div>
                                    <div className={styles.cardActions}>
                                        {([["procedures", "Procedimentos", FileText], ["mind-maps", "Mapas mentais", Network],
                                            ["arquivos", "Arquivos", Files]] as const).map(([route, label, Icon]) =>
                                            <Link key={route} to={`${path}/${route}`} aria-label={`${label} de ${department.name}`}>
                                                <Icon size={16} aria-hidden="true" />
                                                <span>{label}</span>
                                                <ChevronRight size={14} aria-hidden="true" />
                                            </Link>
                                        )}
                                    </div>
                                </li>
                            );
                        })}
                    </ul>
                ) : (
                    <p className={styles.notice}>{emptyMessage}</p>
                )
            )}
        </section>
    );
}
