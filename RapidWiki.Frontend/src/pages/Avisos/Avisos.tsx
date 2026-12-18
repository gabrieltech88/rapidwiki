import { useEffect, useState } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";
import { confirmarCiencia, registrarVisualizacao, erroAviso, excluirAviso, fixarAviso, listarAvisos, obterAviso, publicarAviso } from "@/services/avisoService";
import { permissoesAviso, prioridadesAviso, type AbaAvisos, type AvisoDetalhe, type AvisoResumo, type PaginaAvisos } from "@/types/Aviso";
import shared from "@/pages/Gmud/Gmud.module.css";
import styles from "./Avisos.module.css";

const abas: { id: AbaAvisos; texto: string }[] = [
    { id: "Recentes", texto: "Recentes" },
    { id: "Historico", texto: "Histórico" },
    { id: "Pendentes", texto: "Ciência pendente" },
    { id: "Gerenciar", texto: "Gerenciar avisos" },
];

function dataLocal(iso: string) {
    return new Date(iso).toLocaleString("pt-BR", { dateStyle: "short", timeStyle: "short" });
}

function Metadados({ aviso }: { aviso: AvisoResumo }) {
    const status = aviso.publicadoEm ? dataLocal(aviso.publicadoEm)
        : aviso.agendadoPara ? `Agendado para ${dataLocal(aviso.agendadoPara)}`
            : `Rascunho de ${dataLocal(aviso.criadoEm)}`;
    return <>
        <div className={shared.badges}>
            <span className={shared.badge}>{aviso.categoria}</span>
            <span className={shared.badge}>{aviso.prioridade}</span>
            {aviso.geral && <span className={shared.badge}>Geral</span>}
            {aviso.fixado && <span className={shared.badge}>Fixado</span>}
            {aviso.cienciaPendente && <span className={shared.badge}>Ciência pendente</span>}
        </div>
        <p className={shared.subtitle}>{aviso.autor} · {status}</p>
        {aviso.falhaAgendamento && <p role="alert" className={shared.alert}>
            Agendamento devolvido a rascunho. {aviso.falhaAgendamento}
        </p>}
    </>;
}

export function Avisos() {
    const { can, hasRole } = useAuth();
    const editor = hasRole("Admin") || hasRole("Editor");
    const podeCriar = editor && can(permissoesAviso.criar);
    const podeGerenciar = editor && (podeCriar || can(permissoesAviso.atualizar) || can(permissoesAviso.publicar));
    const podeConsultar = can(permissoesAviso.consultar);
    const [params, setParams] = useSearchParams();
    const [tentativa, setTentativa] = useState(0);
    const [resultado, setResultado] = useState<{ chave: string; dados?: PaginaAvisos; erro?: string }>();
    const abaSolicitada = params.get("aba");
    const aba = abas.find(item => item.id === abaSolicitada && (podeGerenciar || item.id !== "Gerenciar"))?.id ?? "Recentes";
    const paginaSolicitada = Number(params.get("pagina"));
    const pagina = Number.isInteger(paginaSolicitada) && paginaSolicitada >= 1 && paginaSolicitada <= 100000 ? paginaSolicitada : 1;
    const busca = params.get("busca") ?? "";
    const categoria = params.get("categoriaId") ?? "";
    const prioridade = params.get("prioridade") ?? "";
    const chave = JSON.stringify([aba, pagina, busca, categoria, prioridade, tentativa]);
    const estado = resultado?.chave === chave ? resultado : undefined;

    useEffect(() => {
        if (!podeConsultar) return;
        const controller = new AbortController();
        const consulta = new URLSearchParams({ aba, pagina: String(pagina) });
        if (busca) consulta.set("busca", busca);
        if (categoria) consulta.set("categoriaId", categoria);
        if (prioridade) consulta.set("prioridade", prioridade);
        void listarAvisos(consulta, controller.signal).then(dados => {
            if (!controller.signal.aborted) setResultado({ chave, dados });
        }).catch(error => {
            const erro = erroAviso(error, "Não foi possível carregar o mural.");
            if (erro && !controller.signal.aborted) setResultado({ chave, erro });
        });
        return () => controller.abort();
    }, [aba, pagina, busca, categoria, prioridade, chave, podeConsultar]);

    function filtro(nome: string, valor: string) {
        const novo = new URLSearchParams(params);
        novo.delete("pagina");
        if (valor) novo.set(nome, valor);
        else novo.delete(nome);
        setParams(novo);
    }

    if (!podeConsultar) return <p role="alert">Você não tem acesso ao mural de avisos.</p>;

    return (
        <section className={shared.page} aria-labelledby="titulo-mural">
            <header className={shared.header}>
                <div className={shared.title}><h1 id="titulo-mural">Mural de avisos</h1></div>
                {podeCriar && <Link className={shared.primaryButton} to="/avisos/novo">Novo aviso</Link>}
            </header>
            <nav className={shared.actions} aria-label="Seções do mural">
                {abas.filter(item => podeGerenciar || item.id !== "Gerenciar").map(item => (
                    <Link key={item.id} aria-current={aba === item.id ? "page" : undefined}
                        className={aba === item.id ? shared.primaryButton : shared.button}
                        to={`/avisos?aba=${item.id}`}>{item.texto}</Link>
                ))}
            </nav>
            <form className={styles.columns} key={busca} onSubmit={event => {
                event.preventDefault();
                filtro("busca", String(new FormData(event.currentTarget).get("busca") ?? "").trim());
            }}>
                <div className={shared.field}>
                    <label htmlFor="busca-aviso">Buscar avisos</label>
                    <div className={shared.actions}>
                        <input id="busca-aviso" name="busca" type="search" maxLength={200} defaultValue={busca} />
                        <button className={shared.button} type="submit">Buscar</button>
                    </div>
                </div>
                <div className={shared.field}>
                    <label htmlFor="categoria-mural">Categoria</label>
                    <select id="categoria-mural" value={categoria} onChange={event => filtro("categoriaId", event.target.value)}>
                        <option value="">Todas</option>
                        {resultado?.dados?.categorias.map(item => <option key={item.id} value={item.id}>{item.nome}</option>)}
                    </select>
                </div>
                <div className={shared.field}>
                    <label htmlFor="prioridade-mural">Prioridade</label>
                    <select id="prioridade-mural" value={prioridade} onChange={event => filtro("prioridade", event.target.value)}>
                        <option value="">Todas</option>
                        {prioridadesAviso.map(item => <option key={item}>{item}</option>)}
                    </select>
                </div>
            </form>
            {!estado && <p role="status">Carregando avisos…</p>}
            {estado?.erro && <div className={shared.alert} role="alert">
                <p>{estado.erro}</p>
                <button className={shared.button} type="button" onClick={() => setTentativa(atual => atual + 1)}>Tentar novamente</button>
            </div>}
            {estado?.dados?.itens.length === 0 && <p className={shared.empty}>Nenhum aviso encontrado.</p>}
            <div className={shared.list}>
                {estado?.dados?.itens.map(item => (
                    <article key={item.id} className={shared.section}>
                        <h2><Link to={`/avisos/${item.id}`}>{item.titulo}</Link></h2>
                        <Metadados aviso={item} />
                    </article>
                ))}
            </div>
            {(pagina > 1 || estado?.dados?.temProxima) && <nav className={`${shared.actions} ${shared.listSpaced}`} aria-label="Páginas do mural">
                <button className={shared.button} type="button" disabled={pagina <= 1}
                    onClick={() => filtro("pagina", String(pagina - 1))}>Anterior</button>
                <span>Página {pagina}</span>
                <button className={shared.button} type="button" disabled={!estado?.dados?.temProxima}
                    onClick={() => filtro("pagina", String(pagina + 1))}>Próxima</button>
            </nav>}
        </section>
    );
}

export function Aviso() {
    const { id = "" } = useParams();
    const { can } = useAuth();
    if (!can(permissoesAviso.consultar)) return <p role="alert">Você não tem acesso ao mural de avisos.</p>;
    return <AvisoLeitura key={id} id={id} />;
}

function AvisoLeitura({ id }: { id: string }) {
    const [resultado, setResultado] = useState<{ dados?: AvisoDetalhe; erro?: string; tentativa: number }>();
    const [tentativa, setTentativa] = useState(0);
    const [ocupado, setOcupado] = useState(false);
    const { can } = useAuth();
    const notify = useToast();
    const navigate = useNavigate();
    const estado = resultado?.tentativa === tentativa ? resultado : undefined;

    useEffect(() => {
        const controller = new AbortController();
        void obterAviso(id, controller.signal).then(dados => {
            if (!controller.signal.aborted) setResultado({ dados, tentativa });
        }).catch(error => {
            const erro = erroAviso(error, "Não foi possível carregar o aviso.");
            if (erro && !controller.signal.aborted) setResultado({ erro, tentativa });
        });
        return () => controller.abort();
    }, [id, tentativa]);

    async function executar(operacao: () => Promise<void>, mensagem: string, removido = false) {
        setOcupado(true);
        try {
            await operacao();
            notify({ type: "success", message: mensagem });
            if (removido) void navigate("/avisos?aba=Gerenciar");
            else setTentativa(atual => atual + 1);
        } catch (error) {
            const message = erroAviso(error, "Não foi possível concluir a ação.");
            if (message) notify({ type: "error", message });
        } finally {
            setOcupado(false);
        }
    }

    const dados = estado?.dados;
    const resumo = dados?.resumo;
    const versaoVisualizada = dados?.destinatario ? resumo?.versao : undefined;
    useEffect(() => {
        if (!versaoVisualizada) return;
        const controller = new AbortController();
        void registrarVisualizacao(id, versaoVisualizada, controller.signal).catch(error => {
            const message = erroAviso(error, "Não foi possível registrar a visualização do aviso.");
            if (message && !controller.signal.aborted) notify({ type: "error", message });
        });
        return () => controller.abort();
    }, [id, versaoVisualizada, notify]);

    return (
        <section className={shared.page}>
            <Link className={shared.back} to="/avisos">Voltar ao mural</Link>
            {!estado && <p role="status">Carregando aviso…</p>}
            {estado?.erro && <div className={shared.alert} role="alert">
                <p>{estado.erro}</p>
                <button className={shared.button} type="button" onClick={() => setTentativa(atual => atual + 1)}>Tentar novamente</button>
            </div>}
            {dados && resumo && <>
                <header className={shared.header}><div className={shared.title}><h1>{resumo.titulo}</h1></div></header>
                <Metadados aviso={resumo} />
                {resumo.publicadoEm && <p className={shared.subtitle}>Versão {resumo.versao}</p>}
                <p className={styles.content}>{dados.conteudo}</p>
                {dados.destinatario && resumo.requerCiencia && !resumo.cienciaPendente &&
                    <p role="status">Ciência confirmada para esta versão.</p>}
                {dados.recursoPath && <p><Link to={dados.recursoPath}>Abrir recurso relacionado</Link></p>}
                <div className={shared.actions}>
                    {resumo.cienciaPendente && can(permissoesAviso.confirmar) && (
                        <button className={shared.primaryButton} type="button" disabled={ocupado}
                            onClick={() => void executar(() => confirmarCiencia(id, resumo.versao), "Ciência confirmada.")}>
                            Confirmar ciência
                        </button>
                    )}
                    {dados.podeConsultarIndicadores &&
                        <Link className={shared.button} to={`/avisos/${id}/indicadores`}>Versões e indicadores</Link>}
                    {resumo.podeGerenciar && <>
                        {!ocupado && can(permissoesAviso.atualizar) && (
                            <Link className={shared.button} to={`/avisos/${id}/editar`}>
                                Editar
                            </Link>
                        )}
                        {!resumo.publicadoEm && can(permissoesAviso.publicar) && <button className={shared.primaryButton} type="button" disabled={ocupado}
                            onClick={() => {
                                if (window.confirm("Publicar agora para os destinatários definidos?")) {
                                    void executar(() => publicarAviso(id), "Aviso publicado.");
                                }
                            }}>Publicar agora</button>}
                        {!resumo.publicadoEm && can(permissoesAviso.atualizar) && <button className={shared.dangerButton} type="button" disabled={ocupado}
                            onClick={() => {
                                if (window.confirm("Excluir definitivamente este aviso ainda não publicado?")) void executar(() => excluirAviso(id), "Aviso excluído.", true);
                            }}>Excluir</button>}
                    </>}
                    {resumo.podeFixar && can(permissoesAviso.fixar) && <button className={shared.button} type="button" disabled={ocupado}
                        onClick={() => void executar(() => fixarAviso(id, !resumo.fixado), resumo.fixado ? "Aviso desafixado." : "Aviso fixado.")}>
                        {resumo.fixado ? "Desafixar aviso" : "Fixar aviso"}
                    </button>}
                </div>
            </>}
        </section>
    );
}
