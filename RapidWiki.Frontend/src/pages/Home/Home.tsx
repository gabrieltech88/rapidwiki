import {
    useEffect,
    useRef,
    useState,
} from "react";

import {
    ChevronLeft,
    ChevronRight,
    Search,
} from "lucide-react";

import { ProcedureItem } from "@/components/ProcedureItem/ProcedureItem";

import {
    getHomeProcedures,
} from "@/services/procedureService";

import type { Procedure } from "@/types/Procedure";

import styles from "./Home.module.css";


export function Home() {
    const listStart = useRef<HTMLDivElement>(null);
    const returnToList = useRef(false);
    const [search, setSearch] =
        useState("");

    const [page, setPage] =
        useState(1);

    const [procedures, setProcedures] =
        useState<Procedure[]>([]);

    const [totalItems, setTotalItems] =
        useState(0);

    const [totalPages, setTotalPages] =
        useState(0);

    const [loading, setLoading] =
        useState(true);

    const [error, setError] =
        useState("");


    useEffect(() => {
        const request = new AbortController();
        const timeout =
            window.setTimeout(
                async () => {
                    setLoading(true);
                    setError("");

                    try {
                        const result =
                            await getHomeProcedures(
                                page,
                                search,
                                request.signal
                            );

                        if (request.signal.aborted) return;
                        setProcedures(
                            result.items
                        );

                        setTotalItems(
                            result.totalItems
                        );

                        setTotalPages(
                            result.totalPages
                        );
                    } catch (error) {
                        if (request.signal.aborted) return;
                        console.error(
                            "Erro ao carregar procedimentos:",
                            error
                        );

                        setProcedures([]);
                        setTotalItems(0);
                        setTotalPages(0);

                        setError(
                            "Não foi possível carregar os procedimentos."
                        );
                    } finally {
                        if (!request.signal.aborted) setLoading(false);
                    }
                },
                300
            );

        return () => {
            request.abort();
            window.clearTimeout(
                timeout
            );
        };
    }, [
        page,
        search,
    ]);

    useEffect(() => {
        if (loading || !returnToList.current) return;

        returnToList.current = false;
        listStart.current?.focus({ preventScroll: true });
        listStart.current?.scrollIntoView({ block: "start", behavior: "instant" });
    }, [loading]);

    function handleSearchChange(
        value: string
    ) {
        returnToList.current = false;
        setLoading(true);
        setSearch(value);
        setPage(1);
    }


    function goToPage(nextPage: number) {
        if (loading || nextPage < 1 || nextPage > totalPages) return;

        returnToList.current = true;
        setLoading(true);
        setPage(nextPage);
    }

    return (
        <div className={styles.home}>
            <header className={styles.header}>
                <h1>
                    Base de conhecimento
                </h1>

                <p>
                    Encontre procedimentos e documentação interna.
                </p>

                <div className={styles.search}>
                    <Search size={17} />

                    <input
                        type="text"
                        aria-label="Buscar procedimentos"
                        placeholder="Buscar procedimentos..."
                        value={search}
                        onChange={(event) =>
                            handleSearchChange(
                                event.target.value
                            )
                        }
                    />
                </div>

            </header>

            <section className={styles.recent}>
                <div className={styles.sectionHeader} ref={listStart} tabIndex={-1}>
                    <h2>
                        {search
                            ? "Resultados"
                            : "Procedimentos recentes"}
                    </h2>

                    {!loading &&
                        !error && (
                            <span>
                                {totalItems}{" "}
                                resultado
                                {totalItems !== 1 &&
                                    "s"}
                            </span>
                        )}
                </div>

                {loading ? (
                    <div
                        className={
                            styles.empty
                        }
                    >
                        <p>
                            Carregando...
                        </p>
                    </div>
                ) : error ? (
                    <div
                        className={
                            styles.empty
                        }
                    >
                        <p>
                            {error}
                        </p>
                    </div>
                ) : procedures.length >
                  0 ? (
                    <div
                        className={
                            styles.procedureList
                        }
                    >
                        {procedures.map(
                            procedure => (
                                <ProcedureItem
                                    key={
                                        procedure.id
                                    }
                                    procedure={
                                        procedure
                                    }
                                />
                            )
                        )}
                    </div>
                ) : (
                    <div
                        className={
                            styles.empty
                        }
                    >
                        <p>
                            Nenhum procedimento encontrado.
                        </p>

                        {search && (
                            <span>
                                Tente buscar por outro termo.
                            </span>
                        )}
                    </div>
                )}

                {!loading && !error && totalPages > 1 && (
                    <nav className={styles.pagination} aria-label="Paginação dos procedimentos">
                        <button type="button" className={styles.paginationButton}
                            onClick={() => goToPage(page - 1)} disabled={page === 1}
                            aria-label="Página anterior">
                            <ChevronLeft size={18} aria-hidden="true" />
                        </button>
                        <span className={styles.paginationInfo} aria-current="page">
                            Página <strong>{page}</strong> de {totalPages}
                        </span>
                        <button type="button" className={styles.paginationButton}
                            onClick={() => goToPage(page + 1)} disabled={page >= totalPages}
                            aria-label="Próxima página">
                            <ChevronRight size={18} aria-hidden="true" />
                        </button>
                    </nav>
                )}
            </section>
        </div>
    );
}
