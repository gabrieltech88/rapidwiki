import { useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import { erroAviso, listarVersoesAviso, obterHistoricoCiencia, obterIndicadoresAviso } from "@/services/avisoService";
import type { HistoricoCiencia, IndicadoresAviso, VersaoAvisoResumo } from "@/types/Aviso";
import shared from "@/pages/Gmud/Gmud.module.css";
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
    const [versoes, setVersoes] = useState<Consulta<VersaoAvisoResumo[]>>();
    useEffect(() => {
        const request = new AbortController();
        void listarVersoesAviso(id, request.signal)
            .then(dados => { if (!request.signal.aborted) setVersoes({ dados }); })
            .catch(error => { if (!request.signal.aborted) setVersoes(estadoErro(error)); });
        return () => request.abort();
    }, [id]);

    return <section className={shared.page}>
        <Link to={`/avisos/${id}`} className={shared.back}>Voltar ao aviso</Link>
        <header className={shared.header}><div className={shared.title}><h1>Versões e indicadores</h1></div></header>
        {!versoes && <p role="status">Carregando versões…</p>}
        {versoes?.erro && <p role="alert" className={shared.alert}>{versoes.erro}</p>}
        {versoes?.dados && <SelecaoVersao id={id} versoes={versoes.dados} />}
    </section>;
}

function SelecaoVersao({ id, versoes }: { id: string; versoes: VersaoAvisoResumo[] }) {
    const [numero, setNumero] = useState(versoes[0]?.numero);
    if (!numero) return <p>Nenhuma versão publicada.</p>;
    return <>
        <div className={shared.field}>
            <label htmlFor="versao-indicadores">Versão publicada</label>
            <select id="versao-indicadores" value={numero} onChange={event => setNumero(Number(event.target.value))}>
                {versoes.map(item => <option value={item.numero} key={item.numero}>
                    Versão {item.numero} · {formatador.format(new Date(item.criadaEm))}
                </option>)}
            </select>
        </div>
        <Relatorio key={numero} id={id} versao={numero} />
    </>;
}

function Relatorio({ id, versao }: { id: string; versao: number }) {
    const [pagina, setPagina] = useState(1);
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
    }, [id, versao, pagina]);

    const dados = estado?.dados;
    return <>
        {!estado && <p role="status">Carregando indicadores…</p>}
        {estado?.erro && <p role="alert" className={shared.alert}>{estado.erro}</p>}
        {dados && <>
            <article className={shared.section}>
                <h2>{dados.versao.titulo}</h2>
                <p>Prioridade {dados.versao.prioridade}</p>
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
            <div className={styles.tableWrap}>
                <table className={styles.table}>
                    <caption>Destinatários da publicação</caption>
                    <thead><tr><th scope="col">Pessoa</th><th scope="col">Visualização</th>
                        <th scope="col">Ciência</th><th scope="col">Ações</th></tr></thead>
                    <tbody>
                        {dados.pessoas.map(pessoa => (
                            <tr key={pessoa.usuarioId}>
                                <th scope="row">{pessoa.nome}</th>
                                <td>{pessoa.visualizadaEm ? formatador.format(new Date(pessoa.visualizadaEm)) : "Sem visualização"}</td>
                                <td>{cienciaTexto(pessoa.confirmadaEm, dados.requerCiencia)}</td>
                                <td><button type="button" className={shared.button} aria-expanded={historico === pessoa.usuarioId}
                                    aria-label={`Histórico de ${pessoa.nome}`}
                                    onClick={() => setHistorico(atual => atual === pessoa.usuarioId ? undefined : pessoa.usuarioId)}>Histórico</button></td>
                            </tr>
                        ))}
                    </tbody>
                </table>
            </div>
            {historico && <HistoricoPessoa key={historico} id={id} usuarioId={historico} />}
        </>}
        {(pagina > 1 || dados?.temProxima) && <nav className={shared.actions} aria-label="Páginas de destinatários">
            <button type="button" className={shared.button} disabled={pagina === 1}
                onClick={() => { setPagina(pagina - 1); setHistorico(undefined); }}>Anterior</button>
            <span>Página {pagina}</span>
            <button type="button" className={shared.button} disabled={!dados?.temProxima}
                onClick={() => { setPagina(pagina + 1); setHistorico(undefined); }}>Próxima</button>
        </nav>}
    </>;
}

function cienciaTexto(data: string | null, solicitada = true) {
    return data ? formatador.format(new Date(data)) : solicitada ? "Pendente" : "Não solicitada";
}

function HistoricoPessoa({ id, usuarioId }: { id: string; usuarioId: string }) {
    const [estado, setEstado] = useState<Consulta<HistoricoCiencia>>();
    useEffect(() => {
        const request = new AbortController();
        void obterHistoricoCiencia(id, usuarioId, request.signal)
            .then(dados => { if (!request.signal.aborted) setEstado({ dados }); })
            .catch(error => { if (!request.signal.aborted) setEstado(estadoErro(error)); });
        return () => request.abort();
    }, [id, usuarioId]);

    if (!estado) return <p role="status">Carregando histórico…</p>;
    if (estado.erro !== undefined) return <p role="alert" className={shared.alert}>{estado.erro}</p>;
    return <div className={styles.tableWrap}>
        <table className={styles.table}>
            <caption>Histórico de {estado.dados.nome}</caption>
            <thead><tr><th scope="col">Versão</th><th scope="col">Visualização</th><th scope="col">Ciência</th></tr></thead>
            <tbody>
                {estado.dados.versoes.map(item => <tr key={item.versao}>
                    <th scope="row">{item.versao}</th>
                    <td>{item.visualizadaEm ? formatador.format(new Date(item.visualizadaEm)) : "Sem visualização"}</td>
                    <td>{item.confirmadaEm ? formatador.format(new Date(item.confirmadaEm)) : "Sem confirmação"}</td>
                </tr>)}
            </tbody>
        </table>
    </div>;
}
