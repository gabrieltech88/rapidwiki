import { useEffect, useState } from "react";
import { useLocation, useNavigate, useParams, useSearchParams } from "react-router";
import { erroAviso, listarVersoesAviso, obterHistoricoCiencia, obterIndicadoresAviso } from "@/services/avisoService";
import type { HistoricoCiencia, IndicadoresAviso, VersaoAvisoResumo } from "@/types/Aviso";
import { ArrowLeft } from "lucide-react";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink, Field } from "@/design-system/Controls";
import { Select } from "@/design-system/Selectors";
import { DataTable, Pagination } from "@/design-system/DataTable";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import { paginaAvisos } from "./avisoNavigation";
import styles from "./Avisos.module.css";

const formatador = new Intl.DateTimeFormat("pt-BR", { dateStyle: "short", timeStyle: "short" });
const percentual = new Intl.NumberFormat("pt-BR", { style: "percent", maximumFractionDigits: 2 });
type Consulta<T> = { dados: T; erro?: never } | { dados?: never; erro: string };

function estadoErro(error: unknown): { erro: string } | undefined {
    const erro = erroAviso(error, "Não foi possível carregar os indicadores.");
    return erro ? { erro } : undefined;
}

export function AvisoIndicadores() {
    const { id = "" } = useParams();
    return <Indicadores key={id} id={id} />;
}

function Indicadores({ id }: { id: string }) {
    const { theme } = useTheme();
    const { state } = useLocation();
    const [retry, setRetry] = useState(0);
    const [versoes, setVersoes] = useState<Consulta<VersaoAvisoResumo[]>>();
    useEffect(() => {
        const request = new AbortController();
        void listarVersoesAviso(id, request.signal)
            .then(dados => { if (!request.signal.aborted) setVersoes({ dados }); })
            .catch(error => { if (!request.signal.aborted) setVersoes(estadoErro(error)); });
        return () => request.abort();
    }, [id, retry]);

    return <section className={styles.page} data-rw-theme={theme}>
        <ButtonLink variant="ghost" to={`/avisos/${id}`} state={state}><ArrowLeft size={16} aria-hidden="true" /> Voltar ao aviso</ButtonLink>
        <header className={styles.header}><h1>Versões e indicadores</h1></header>
        {!versoes && <p role="status">Carregando versões…</p>}
        {versoes?.erro && <Callout tone="danger" role="alert" title={versoes.erro}><Button onClick={() => setRetry(value => value + 1)}>Tentar novamente</Button></Callout>}
        {versoes?.dados && <SelecaoVersao id={id} versoes={versoes.dados} />}
    </section>;
}

function SelecaoVersao({ id, versoes }: { id: string; versoes: VersaoAvisoResumo[] }) {
    const [params] = useSearchParams();
    const navigate = useNavigate();
    const { state, hash } = useLocation();
    const setParams = (next: URLSearchParams) => {
        void navigate({ search: next.toString(), hash }, { state });
    };
    const numero = versoes.find(item => String(item.numero) === params.get("versao"))?.numero ?? versoes[0]?.numero;
    const pagina = paginaAvisos(params);
    if (!numero) return <EmptyState title="Nenhuma versão publicada" description="Os indicadores ficam disponíveis após a publicação." />;
    return <>
        <Field label="Versão publicada">
            {props => <Select {...props} value={numero} onValueChange={choice => {
                const next = new URLSearchParams(params);
                next.set("versao", choice);
                next.delete("pagina");
                setParams(next);
            }}
                options={[
                    ...versoes.map(item => ({ value: item.numero, label: `Versão ${item.numero} · ${formatador.format(new Date(item.criadaEm))}` })),
                ]} />}
        </Field>
        <Relatorio key={numero} id={id} versao={numero} pagina={pagina} setPagina={value => {
            const next = new URLSearchParams(params);
            if (value === 1) next.delete("pagina");
            else next.set("pagina", String(value));
            setParams(next);
        }} />
    </>;
}

function Relatorio({ id, versao, pagina, setPagina }: { id: string; versao: number; pagina: number; setPagina: (value: number) => void }) {
    const [retry, setRetry] = useState(0);
    const [historico, setHistorico] = useState<string>();
    const [resultado, setResultado] = useState<{ pagina: number; estado: Consulta<IndicadoresAviso> }>();
    const estado = resultado?.pagina === pagina ? resultado.estado : undefined;

    useEffect(() => {
        const request = new AbortController();
        void obterIndicadoresAviso(id, versao, pagina, request.signal)
            .then(dados => { if (!request.signal.aborted) setResultado({ pagina, estado: { dados } }); })
            .catch(error => {
                const falha = estadoErro(error);
                if (!request.signal.aborted && falha) setResultado({ pagina, estado: falha });
            });
        return () => request.abort();
    }, [id, versao, pagina, retry]);

    const dados = estado?.dados;
    return <>
        {!estado && <p role="status">Carregando indicadores…</p>}
        {estado?.erro && <Callout tone="danger" role="alert" title={estado.erro}><Button onClick={() => setRetry(value => value + 1)}>Tentar novamente</Button></Callout>}
        {dados && <>
            <article className={styles.panel}>
                <h2>{dados.versao.titulo}</h2>
                <Badge>Prioridade {dados.versao.prioridade}</Badge>
                <p className={styles.content}>{dados.conteudo}</p>
                <dl className={styles.metrics}>
                    <div><dt>Destinatários</dt><dd>{dados.destinatarios}</dd></div>
                    <div><dt>Visualizações</dt><dd>{dados.visualizacoes} · {percentual.format(dados.percentualVisualizado / 100)}</dd></div>
                    {dados.requerCiencia && dados.percentualConfirmado !== null && <>
                        <div><dt>Confirmações</dt><dd>{dados.confirmacoes} · {percentual.format(dados.percentualConfirmado / 100)}</dd></div>
                        <div><dt>Pendentes</dt><dd>{dados.pendentes}</dd></div>
                    </>}
                </dl>
                {!dados.requerCiencia && <p>Esta versão não solicita ciência.</p>}
            </article>
            {dados.pessoas.length === 0 ? <EmptyState title="Nenhum destinatário nesta página"
                description="As visualizações e confirmações individuais aparecem aqui." /> :
            <DataTable caption="Destinatários da publicação">
                    <thead><tr><th scope="col">Pessoa</th><th scope="col">Visualização</th>
                        <th scope="col">Ciência</th><th scope="col">Ações</th></tr></thead>
                    <tbody>
                        {dados.pessoas.map(pessoa => (
                            <tr key={pessoa.usuarioId}>
                                <th scope="row">{pessoa.nome}</th>
                                <td>{pessoa.visualizadaEm ? formatador.format(new Date(pessoa.visualizadaEm)) : "Sem visualização"}</td>
                                <td><Badge tone={pessoa.confirmadaEm ? "success" : dados.requerCiencia ? "warning" : "neutral"}>
                                    {cienciaTexto(pessoa.confirmadaEm, dados.requerCiencia)}
                                </Badge></td>
                                <td><Button aria-expanded={historico === pessoa.usuarioId}
                                    aria-label={`Histórico de ${pessoa.nome}`}
                                    onClick={() => setHistorico(atual => atual === pessoa.usuarioId ? undefined : pessoa.usuarioId)}>Histórico</Button></td>
                            </tr>
                        ))}
                    </tbody>
            </DataTable>}
            {historico && <HistoricoPessoa key={historico} id={id} usuarioId={historico} />}
        </>}
        {(pagina > 1 || dados?.temProxima) && <Pagination page={pagina} hasNext={dados?.temProxima}
            label="Páginas de destinatários" onChange={value => { setPagina(value); setHistorico(undefined); }} />}
    </>;
}

function cienciaTexto(data: string | null, solicitada = true) {
    return data ? formatador.format(new Date(data)) : solicitada ? "Pendente" : "Não solicitada";
}

function HistoricoPessoa({ id, usuarioId }: { id: string; usuarioId: string }) {
    const [estado, setEstado] = useState<Consulta<HistoricoCiencia>>();
    const [retry, setRetry] = useState(0);
    useEffect(() => {
        const request = new AbortController();
        void obterHistoricoCiencia(id, usuarioId, request.signal)
            .then(dados => { if (!request.signal.aborted) setEstado({ dados }); })
            .catch(error => { if (!request.signal.aborted) setEstado(estadoErro(error)); });
        return () => request.abort();
    }, [id, usuarioId, retry]);

    if (!estado) return <p role="status">Carregando histórico…</p>;
    if (estado.erro !== undefined) return <Callout tone="danger" role="alert" title={estado.erro}><Button onClick={() => setRetry(value => value + 1)}>Tentar novamente</Button></Callout>;
    return <DataTable caption={`Histórico de ${estado.dados.nome}`}>
            <thead><tr><th scope="col">Versão</th><th scope="col">Visualização</th><th scope="col">Ciência</th></tr></thead>
            <tbody>
                {estado.dados.versoes.map(item => <tr key={item.versao}>
                    <th scope="row">{item.versao}</th>
                    <td>{item.visualizadaEm ? formatador.format(new Date(item.visualizadaEm)) : "Sem visualização"}</td>
                    <td>{item.confirmadaEm ? formatador.format(new Date(item.confirmadaEm)) : "Sem confirmação"}</td>
                </tr>)}
            </tbody>
    </DataTable>;
}
