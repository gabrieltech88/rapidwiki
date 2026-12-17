import { DateTimePicker } from "@/components/DateTimePicker/DateTimePicker";
import { AlertCircle, CalendarClock, ClipboardList, Plus, Search, UserRound, Users, X } from "lucide-react";
import { useEffect, useState, useRef } from "react";
import { Link, useSearchParams } from "react-router";

import { useAuth } from "@/hooks/useAuth";
import { diaParaIso, formatarDataHora, opcoes, STATUS_GMUD, TIPO_GMUD } from "@/lib/gmud";
import { getAmbientesGmud, getGmuds } from "@/services/gmudService";
import type { GmudPagina, StatusGmud, TipoGmud } from "@/types/Gmud";

import styles from "./Gmud.module.css";
import { Carregando, GmudBadges } from "./GmudParts";

const FILTROS = ["search", "status", "tipo", "ambiente", "de", "ate"] as const;

type Estado =
    | { tipo: "carregando" }
    | { tipo: "erro"; mensagem: string }
    | { tipo: "pronto"; pagina: GmudPagina };

export function GmudList() {
    const { can, hasRole } = useAuth();
    const canWrite = can("gmuds.criar") && (hasRole("Admin") || hasRole("Editor"));
    const campoBusca = useRef<HTMLInputElement>(null);
    const [params, setParams] = useSearchParams();
    const [busca, setBusca] = useState(params.get("search") ?? "");
    const [ambientes, setAmbientes] = useState<string[]>([]);
    const [resultado, setResultado] = useState<{ chave: string; estado: Estado }>();
    const [recarregar, setRecarregar] = useState(0);

    const page = Math.max(1, Number(params.get("page")) || 1);
    const search = params.get("search") ?? "";
    const status = (params.get("status") ?? "") as StatusGmud | "";
    const tipo = (params.get("tipo") ?? "") as TipoGmud | "";
    const ambiente = params.get("ambiente") ?? "";
    const de = params.get("de") ?? "";
    const ate = params.get("ate") ?? "";
    const temFiltro = FILTROS.some((chave) => params.get(chave));
    const chave = JSON.stringify([page, search, status, tipo, ambiente, de, ate, recarregar]);
    const estado: Estado = resultado?.chave === chave ? resultado.estado : { tipo: "carregando" };

    function alterar(valores: Partial<Record<(typeof FILTROS)[number] | "page", string>>) {
        setParams((atual) => {
            const proximo = new URLSearchParams(atual);

            for (const [chave, valor] of Object.entries(valores)) {
                if (valor) {
                    proximo.set(chave, valor);
                } else {
                    proximo.delete(chave);
                }
            }

            if (!("page" in valores)) {
                proximo.delete("page");
            }

            return proximo;
        }, { replace: true });
    }

    function limparFiltros() {
        setBusca("");
        setParams(new URLSearchParams(), { replace: true });
    }

    // A busca é aplicada depois de uma pausa na digitação.
    useEffect(() => {
        if (busca.trim() === search) {
            return;
        }

        const timer = window.setTimeout(() => {
            setParams((atual) => {
                const proximo = new URLSearchParams(atual);
                const termo = busca.trim();

                if (termo) {
                    proximo.set("search", termo);
                } else {
                    proximo.delete("search");
                }

                proximo.delete("page");
                return proximo;
            }, { replace: true });
        }, 350);

        return () => window.clearTimeout(timer);
    }, [busca, search, setParams]);

    useEffect(() => {
        const controller = new AbortController();

        getAmbientesGmud(controller.signal, true)
            .then(setAmbientes)
            .catch(() => {
                if (!controller.signal.aborted) {
                    setAmbientes([]);
                }
            });

        return () => controller.abort();
    }, []);

    useEffect(() => {
        const controller = new AbortController();

        getGmuds({
            page,
            search,
            status: status || undefined,
            tipo: tipo || undefined,
            ambiente: ambiente || undefined,
            de: diaParaIso(de, false),
            ate: diaParaIso(ate, true),
        }, controller.signal)
            .then((pagina) => setResultado({ chave, estado: { tipo: "pronto", pagina } }))
            .catch((error: Error) => {
                if (!controller.signal.aborted) {
                    setResultado({ chave, estado: { tipo: "erro", mensagem: error.message } });
                }
            });

        return () => controller.abort();
    }, [chave, page, search, status, tipo, ambiente, de, ate]);

    return (
        <div className={styles.page}>
            <header className={styles.header}>
                <div>
                    <div className={styles.title}>
                        <ClipboardList size={22} aria-hidden="true" />
                        <h1>GMUDs</h1>
                    </div>
                    <p className={styles.subtitle}>
                        Mudanças planejadas e executadas, com ambientes afetados, validação e resultado.
                    </p>
                </div>

                {canWrite && (
                    <Link to="/gmuds/nova" className={styles.primaryButton}>
                        <Plus size={15} aria-hidden="true" /> Nova GMUD
                    </Link>
                )}
            </header>

            <div className={styles.filters} role="search">
                <div className={styles.searchBox}>
                    <Search className={styles.searchIcon} size={15} aria-hidden="true" />
                    <input
                        ref={campoBusca}
                        type="search"
                        value={busca}
                        onChange={(event) => setBusca(event.target.value)}
                        placeholder="Buscar por código ou título"
                        aria-label="Buscar por código ou título"
                    />
                    {busca && (
                        <button type="button" className={styles.clearSearch} aria-label="Limpar busca"
                            onClick={() => { setBusca(""); alterar({ search: "" }); campoBusca.current?.focus(); }}>
                            <X size={15} aria-hidden="true" />
                        </button>
                    )}
                </div>

                <select value={status} onChange={(event) => alterar({ status: event.target.value })} aria-label="Status">
                    <option value="">Todos os status</option>
                    {opcoes(STATUS_GMUD).map((opcao) => (
                        <option key={opcao.value} value={opcao.value}>{opcao.label}</option>
                    ))}
                </select>

                <select value={tipo} onChange={(event) => alterar({ tipo: event.target.value })} aria-label="Tipo">
                    <option value="">Todos os tipos</option>
                    {opcoes(TIPO_GMUD).map((opcao) => (
                        <option key={opcao.value} value={opcao.value}>{opcao.label}</option>
                    ))}
                </select>

                <select value={ambiente} onChange={(event) => alterar({ ambiente: event.target.value })} aria-label="Ambiente afetado">
                    <option value="">Todos os ambientes</option>
                    {ambientes.map((item) => (
                        <option key={item} value={item}>{item}</option>
                    ))}
                </select>
            </div>

            <div className={styles.periodFilters}>
                <span>Janela entre</span>
                <DateTimePicker id="janela-de" label="Data inicial da janela" dateOnly value={de} max={ate}
                    onChange={(value) => alterar({ de: value })} />
                <span>e</span>
                <DateTimePicker id="janela-ate" label="Data final da janela" dateOnly value={ate} min={de}
                    onChange={(value) => alterar({ ate: value })} />
                {temFiltro && (
                    <button type="button" className={styles.linkButton} onClick={limparFiltros}>
                        Limpar filtros
                    </button>
                )}
            </div>

            {estado.tipo === "carregando" && <Carregando />}

            {estado.tipo === "erro" && (
                <div className={styles.empty}>
                    <AlertCircle size={22} aria-hidden="true" />
                    <p>{estado.mensagem}</p>
                    <button type="button" className={styles.button} onClick={() => setRecarregar((valor) => valor + 1)}>
                        Tentar novamente
                    </button>
                </div>
            )}

            {estado.tipo === "pronto" && (
                <>
                    <div className={styles.listInfo}>
                        <span>
                            {estado.pagina.totalItems} GMUD{estado.pagina.totalItems !== 1 ? "s" : ""}
                        </span>
                    </div>

                    {estado.pagina.items.length === 0 ? (
                        <div className={styles.empty}>
                            <ClipboardList size={24} aria-hidden="true" />
                            <p>{temFiltro ? "Nenhuma GMUD com esses filtros." : "Nenhuma GMUD registrada ainda."}</p>
                        </div>
                    ) : (
                        <div className={styles.list}>
                            {estado.pagina.items.map((gmud) => (
                                <Link key={gmud.id} to={`/gmuds/${gmud.id}`} className={styles.card}>
                                    <div className={styles.cardTop}>
                                        <span className={styles.code}>{gmud.codigo ?? "Sem código"}</span>
                                        <h2>{gmud.titulo || "Sem título"}</h2>
                                    </div>

                                    <div className={styles.metadata}>
                                        <GmudBadges
                                            status={gmud.status}
                                            tipo={gmud.tipo}
                                            risco={gmud.risco}
                                            prioridade={gmud.prioridade}
                                            aprovacaoPendente={gmud.aprovacaoPendente}
                                        />
                                        {gmud.impactaClientes && (
                                            <span>
                                                <Users size={13} aria-hidden="true" />
                                                {gmud.quantidadeClientes ?? "?"} clientes
                                            </span>
                                        )}
                                        {gmud.quantidadeOcorrencias > 0 && (
                                            <span>
                                                <AlertCircle size={13} aria-hidden="true" />
                                                {gmud.quantidadeOcorrencias} ocorrência{gmud.quantidadeOcorrencias !== 1 ? "s" : ""}
                                            </span>
                                        )}
                                    </div>

                                    <div className={styles.metadata}>
                                        <span>
                                            <CalendarClock size={13} aria-hidden="true" />
                                            {gmud.inicioPrevisto ? formatarDataHora(gmud.inicioPrevisto) : "Janela não definida"}
                                        </span>
                                        <span>
                                            <UserRound size={13} aria-hidden="true" />
                                            {gmud.solicitante.nome}
                                            {gmud.responsavelTecnico && ` · técnico: ${gmud.responsavelTecnico.nome}`}
                                        </span>
                                        {gmud.ambientesAfetados.length > 0 && (
                                            <span>Ambientes: {gmud.ambientesAfetados.join(", ")}</span>
                                        )}
                                    </div>
                                </Link>
                            ))}
                        </div>
                    )}

                    {estado.pagina.totalPages > 1 && (
                        <div className={styles.pagination}>
                            <button
                                type="button"
                                className={styles.button}
                                disabled={page <= 1}
                                onClick={() => alterar({ page: String(page - 1) })}
                            >
                                Anterior
                            </button>
                            <span>Página {page} de {estado.pagina.totalPages}</span>
                            <button
                                type="button"
                                className={styles.button}
                                disabled={page >= estado.pagina.totalPages}
                                onClick={() => alterar({ page: String(page + 1) })}
                            >
                                Próxima
                            </button>
                        </div>
                    )}
                </>
            )}
        </div>
    );
}
