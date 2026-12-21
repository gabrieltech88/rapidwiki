import { DateTimePicker } from "@/components/DateTimePicker/DateTimePicker";
import { AlertCircle, CalendarClock, ClipboardList, Plus, Search, UserRound, Users, X } from "lucide-react";
import { useEffect, useState, useRef } from "react";
import { Link, useLocation, useSearchParams } from "react-router";

import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink, Input } from "@/design-system/Controls";
import { Select } from "@/design-system/Selectors";
import { Pagination } from "@/design-system/DataTable";
import { Callout, EmptyState } from "@/design-system/Feedback";
import { listPage, withListPage } from "@/routes/contentNavigation";
import { gmudListOrigin } from "./gmudNavigation";
import { useAuth } from "@/hooks/useAuth";
import { diaParaIso, formatarDataHora, opcoes, STATUS_GMUD, TIPO_GMUD } from "@/lib/gmud";
import { getGmudCatalog } from "@/services/gmudCatalogService";
import type { GmudCatalog } from "@/types/GmudCatalog";
import { getAmbientesGmud, getGmuds } from "@/services/gmudService";
import type { GmudPagina, StatusGmud, TipoGmud } from "@/types/Gmud";

import styles from "./Gmud.module.css";
import { Carregando, GmudBadges } from "./GmudParts";

const FILTROS = ["search", "status", "tipo", "ambiente", "departamentoImpactadoId", "de", "ate"] as const;

type Estado =
    | { tipo: "carregando" }
    | { tipo: "erro"; mensagem: string }
    | { tipo: "pronto"; pagina: GmudPagina };

export function GmudList() {
    const { theme } = useTheme();
    const location = useLocation();
    const { can, hasRole } = useAuth();
    const canWrite = can("gmuds.criar") && (hasRole("Admin") || hasRole("Editor"));
    const campoBusca = useRef<HTMLInputElement>(null);
    const [params, setParams] = useSearchParams();
    const busca = params.get("search") ?? "";
    const buscaAnterior = useRef(busca.trim());
    const [catalogo, setCatalogo] = useState<GmudCatalog>();
    const [erroCatalogo, setErroCatalogo] = useState(false);
    const [recarregarCatalogo, setRecarregarCatalogo] = useState(0);
    const [ambientes, setAmbientes] = useState<string[]>([]);
    const [resultado, setResultado] = useState<{ chave: string; estado: Estado }>();
    const [recarregar, setRecarregar] = useState(0);

    const page = listPage(params);
    const search = busca.trim();
    const status = (params.get("status") ?? "") as StatusGmud | "";
    const tipo = (params.get("tipo") ?? "") as TipoGmud | "";
    const ambiente = params.get("ambiente") ?? "";
    const departamentoImpactadoId = params.get("departamentoImpactadoId") ?? "";
    const de = params.get("de") ?? "";
    const ate = params.get("ate") ?? "";
    const temFiltro = FILTROS.some((chave) => params.get(chave));
    const chave = JSON.stringify([page, search, status, tipo, ambiente, departamentoImpactadoId, de, ate, recarregar]);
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
        setParams(new URLSearchParams(), { replace: true });
    }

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

        void getGmudCatalog(controller.signal).then(data => {
            if (!controller.signal.aborted) setCatalogo(data);
        }).catch(() => {
            if (!controller.signal.aborted) setErroCatalogo(true);
        });

        return () => controller.abort();
    }, [recarregarCatalogo]);

    useEffect(() => {
        const controller = new AbortController();

        const atraso = buscaAnterior.current === search ? 0 : 350;
        buscaAnterior.current = search;
        const timer = window.setTimeout(() => {
            getGmuds({
                page,
                search,
                status: status || undefined,
                tipo: tipo || undefined,
                ambiente: ambiente || undefined,
                departamentoImpactadoId: departamentoImpactadoId || undefined,
                de: diaParaIso(de, false),
                ate: diaParaIso(ate, true),
            }, controller.signal)
                .then((pagina) => {
                    if (!controller.signal.aborted) setResultado({ chave, estado: { tipo: "pronto", pagina } });
                })
                .catch((error: Error) => {
                    if (!controller.signal.aborted) {
                        setResultado({ chave, estado: { tipo: "erro", mensagem: error.message } });
                    }
                });
        }, atraso);
        return () => {
            window.clearTimeout(timer);
            controller.abort();
        };
    }, [chave, page, search, status, tipo, ambiente, departamentoImpactadoId, de, ate]);

    return (
        <div className={styles.page} data-rw-theme={theme}>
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
                    <ButtonLink variant="primary" to="/gmuds/nova" state={gmudListOrigin(location)}>
                        <Plus size={15} aria-hidden="true" /> Nova GMUD
                    </ButtonLink>
                )}
            </header>

            <div className={styles.filters} role="search">
                <div className={styles.searchBox}>
                    <Search className={styles.searchIcon} size={15} aria-hidden="true" />
                    <Input
                        ref={campoBusca}
                        type="search"
                        value={busca}
                        onChange={(event) => alterar({ search: event.target.value })}
                        placeholder="Buscar por código ou título"
                        aria-label="Buscar por código ou título"
                    />
                    {busca && (
                        <Button variant="ghost" iconOnly aria-label="Limpar busca"
                            onClick={() => { alterar({ search: "" }); campoBusca.current?.focus(); }}>
                            <X size={15} aria-hidden="true" />
                        </Button>
                    )}
                </div>

                <Select value={status} onValueChange={(value) => alterar({ status: value })} aria-label="Status"
                    options={[
                        { value: "", label: "Todos os status" },
                        ...opcoes(STATUS_GMUD),
                    ]} />

                <Select value={tipo} onValueChange={(value) => alterar({ tipo: value })} aria-label="Tipo"
                    options={[
                        { value: "", label: "Todos os tipos" },
                        ...(catalogo?.tipos.map(item => ({ value: item.id, label: item.nome })) ?? opcoes(TIPO_GMUD)),
                    ]} />

                <Select value={ambiente} onValueChange={(value) => alterar({ ambiente: value })} aria-label="Ambiente afetado"
                    options={[
                        { value: "", label: "Todos os ambientes" },
                        ...ambientes.map((item) => ({ value: item, label: item })),
                    ]} />
                <Select value={departamentoImpactadoId} aria-label="Departamento impactado"
                    onValueChange={(value) => alterar({ departamentoImpactadoId: value })}
                    options={[
                        { value: "", label: "Todos os departamentos" },
                        ...(catalogo?.departamentos.map(item => ({ value: item.id, label: item.nome })) ?? []),
                    ]} />
            </div>
            {erroCatalogo && <Callout tone="danger" title="Falha ao carregar os tipos e departamentos." role="alert">
                <Button onClick={() => {
                    setErroCatalogo(false);
                    setRecarregarCatalogo(value => value + 1);
                }}>Tentar novamente</Button>
            </Callout>}

            <div className={styles.periodFilters}>
                <span>Janela entre</span>
                <DateTimePicker id="janela-de" label="Data inicial da janela" dateOnly value={de} max={ate}
                    onChange={(value) => alterar({ de: value })} />
                <span>e</span>
                <DateTimePicker id="janela-ate" label="Data final da janela" dateOnly value={ate} min={de}
                    onChange={(value) => alterar({ ate: value })} />
                {temFiltro && (
                    <Button variant="ghost" onClick={limparFiltros}>
                        Limpar filtros
                    </Button>
                )}
            </div>

            {estado.tipo === "carregando" && <Carregando />}

            {estado.tipo === "erro" && (
                <Callout tone="danger" title={estado.mensagem} role="alert">
                    <Button onClick={() => setRecarregar((valor) => valor + 1)}>Tentar novamente</Button>
                </Callout>
            )}

            {estado.tipo === "pronto" && (
                <>
                    <div className={styles.listInfo} role="status">
                        <span>
                            {estado.pagina.totalItems} GMUD{estado.pagina.totalItems !== 1 ? "s" : ""}
                        </span>
                    </div>

                    {estado.pagina.items.length === 0 ? (
                        <EmptyState title="Nenhuma GMUD encontrada"
                            description={temFiltro ? "Revise os filtros para ampliar os resultados." : "As mudanças registradas aparecem aqui."}
                            action={page > 1 ? <Button onClick={() => setParams(withListPage(params, 1))}>Voltar à primeira página</Button>
                                : temFiltro ? <Button onClick={limparFiltros}>Limpar filtros</Button> : undefined} />
                    ) : (
                        <div className={styles.list}>
                            {estado.pagina.items.map((gmud) => (
                                <Link key={gmud.id} to={`/gmuds/${gmud.id}`} state={gmudListOrigin(location)} className={styles.card}>
                                    <div className={styles.cardTop}>
                                        <span className={styles.code}>{gmud.codigo ?? "Sem código"}</span>
                                        <h2>{gmud.titulo || "Sem título"}</h2>
                                    </div>

                                    <div className={styles.metadata}>
                                        <GmudBadges
                                            status={gmud.status}
                                            tipo={gmud.tipo}
                                            tipoNome={gmud.tipoNome}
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

                    {estado.pagina.totalPages > 1 && page <= estado.pagina.totalPages &&
                        <Pagination page={page} totalPages={estado.pagina.totalPages}
                            onChange={(value) => setParams(withListPage(params, value))} label="Páginas de GMUDs" />}
                </>
            )}
        </div>
    );
}
