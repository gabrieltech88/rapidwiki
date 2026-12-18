import { useEffect, useRef, useState } from "react";
import { Link, useLocation, useNavigate, useParams, useSearchParams } from "react-router";
import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";
import { confirmarCiencia, registrarVisualizacao, erroAviso, excluirAviso, fixarAviso, listarAvisos, obterAviso, publicarAviso } from "@/services/avisoService";
import { permissoesAviso, prioridadesAviso, type AbaAvisos, type AvisoDetalhe, type AvisoResumo, type PaginaAvisos } from "@/types/Aviso";
import { ArrowLeft, ArrowRight, Plus } from "lucide-react";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink, Field, Input, Select } from "@/design-system/Controls";
import { Pagination } from "@/design-system/DataTable";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import { ConfirmDialog } from "@/design-system/Overlays";
import { avisoOrigem, paginaAvisos } from "./avisoNavigation";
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
    return <>
        <div className={styles.badges}>
            <Badge tone={aviso.publicadoEm ? "success" : aviso.agendadoPara ? "info" : "neutral"}>
                {aviso.publicadoEm ? "Publicado" : aviso.agendadoPara ? "Agendado" : "Rascunho"}
            </Badge>
            <Badge>{aviso.categoria}</Badge>
            <Badge tone={aviso.prioridade === "Urgente" ? "danger" : aviso.prioridade === "Importante" ? "warning" : "neutral"}>
                {aviso.prioridade}
            </Badge>
            <Badge>{aviso.geral ? "Público geral" : "Público selecionado"}</Badge>
            {aviso.fixado && <Badge tone="info">Fixado</Badge>}
            {aviso.cienciaPendente && <Badge tone="warning">Ciência pendente</Badge>}
        </div>
        <p className={styles.subtitle}>{aviso.autor} · {aviso.agendadoPara && !aviso.publicadoEm ? "Publicação prevista em " : ""}
            {dataLocal(aviso.publicadoEm ?? aviso.agendadoPara ?? aviso.criadoEm)}
        </p>
        {aviso.falhaAgendamento && <Callout tone="warning" title="Agendamento devolvido a rascunho">
            {aviso.falhaAgendamento}
        </Callout>}
    </>;
}

export function Avisos() {
    const { theme } = useTheme();
    const location = useLocation();
    const origem = { avisoOrigem: "/avisos" + location.search + location.hash };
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
    const pagina = paginaAvisos(params);
    const busca = params.get("busca") ?? "";
    const [rascunhoBusca, setRascunhoBusca] = useState({ busca, texto: busca });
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
        <section className={styles.page} data-rw-theme={theme} aria-labelledby="titulo-mural">
            <header className={styles.header}>
                <h1 id="titulo-mural">Mural de avisos</h1>
                {podeCriar && <ButtonLink variant="primary" to="/avisos/novo" state={origem}><Plus size={17} aria-hidden="true" /> Novo aviso</ButtonLink>}
            </header>
            <nav className={styles.tabs} aria-label="Seções do mural">
                {abas.filter(item => podeGerenciar || item.id !== "Gerenciar").map(item => {
                    const destino = new URLSearchParams(params);
                    if (aba !== item.id) destino.delete("pagina");
                    destino.set("aba", item.id);
                    return <ButtonLink key={item.id} aria-current={aba === item.id ? "page" : undefined}
                        variant={aba === item.id ? "secondary" : "ghost"} to={`/avisos?${destino}`}>{item.texto}</ButtonLink>;
                })}
            </nav>
            <form className={styles.filters} role="search" aria-label="Avisos" onSubmit={event => {
                event.preventDefault();
                const valor = String(new FormData(event.currentTarget).get("busca") ?? "").trim();
                setRascunhoBusca({ busca: valor, texto: valor });
                filtro("busca", valor);
            }}>
                <Field label="Buscar avisos">
                    {props => <Input {...props} name="busca" type="search" maxLength={200}
                        value={rascunhoBusca.busca === busca ? rascunhoBusca.texto : busca}
                        onChange={event => setRascunhoBusca({ busca, texto: event.target.value })} />}
                </Field>
                <Field label="Categoria">
                    {props => <Select {...props} value={categoria} onChange={event => filtro("categoriaId", event.target.value)}>
                        <option value="">Todas</option>
                        {resultado?.dados?.categorias.map(item => <option key={item.id} value={item.id}>{item.nome}</option>)}
                    </Select>}
                </Field>
                <Field label="Prioridade">
                    {props => <Select {...props} value={prioridade} onChange={event => filtro("prioridade", event.target.value)}>
                        <option value="">Todas</option>
                        {prioridadesAviso.map(item => <option key={item}>{item}</option>)}
                    </Select>}
                </Field>
                <Button type="submit">Buscar</Button>
                {(busca || categoria || prioridade) && <Button variant="ghost" onClick={() => {
                    setRascunhoBusca({ busca: "", texto: "" });
                    setParams(new URLSearchParams({ aba }));
                }}>Limpar filtros</Button>}
            </form>
            {!estado && <p role="status">Carregando avisos…</p>}
            {estado?.erro && <Callout tone="danger" title={estado.erro} role="alert">
                <Button onClick={() => setTentativa(atual => atual + 1)}>Tentar novamente</Button>
            </Callout>}
            {estado?.dados?.itens.length === 0 && <EmptyState title="Nenhum aviso encontrado"
                description={aba === "Pendentes" ? "As versões que aguardam sua ciência aparecem aqui." : "Ajuste os filtros ou consulte outra seção do mural."} />}
            <div className={styles.list}>
                {estado?.dados?.itens.map(item => (
                    <article key={item.id} className={styles.section}>
                        <h2><Link to={`/avisos/${item.id}`} state={origem}>{item.titulo} <ArrowRight size={16} aria-hidden="true" /></Link></h2>
                        <Metadados aviso={item} />
                    </article>
                ))}
            </div>
            {(pagina > 1 || estado?.dados?.temProxima) && <Pagination page={pagina} hasNext={estado?.dados?.temProxima}
                label="Páginas do mural" onChange={valor => filtro("pagina", valor === 1 ? "" : String(valor))} />}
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
    const { theme } = useTheme();
    const { state } = useLocation();
    const origem = avisoOrigem(state);
    const [container, setContainer] = useState<HTMLElement | null>(null);
    const executando = useRef(false);
    const foco = useRef<HTMLHeadingElement>(null);
    const [resultado, setResultado] = useState<{ dados?: AvisoDetalhe; erro?: string; tentativa: number }>();
    const [tentativa, setTentativa] = useState(0);
    const [ocupado, setOcupado] = useState(false);
    const { can } = useAuth();
    const notify = useToast();
    const navigate = useNavigate();
    const estado = resultado;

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
        if (executando.current) return;
        executando.current = true;
        setOcupado(true);
        try {
            await operacao();
            notify({ type: "success", message: mensagem });
            if (removido) void navigate(avisoOrigem(state, "/avisos?aba=Gerenciar"), { replace: true });
            else {
                setTentativa(atual => atual + 1);
                foco.current?.focus({ preventScroll: true });
            }
        } catch (error) {
            const message = erroAviso(error, "Não foi possível concluir a ação.");
            if (message) notify({ type: "error", message });
        } finally {
            executando.current = false;
            setOcupado(false);
        }
    }

    const dados = estado?.dados;
    const atualizando = estado && estado.tentativa !== tentativa;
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
        <section className={styles.page} data-rw-theme={theme} ref={setContainer}>
            <ButtonLink variant="ghost" to={origem}><ArrowLeft size={16} aria-hidden="true" />
                {origem.startsWith("/notifications") ? "Voltar às notificações" : "Voltar ao mural"}
            </ButtonLink>
            {!estado && <p role="status">Carregando aviso…</p>}
            {estado?.erro && <Callout tone="danger" title={estado.erro} role="alert">
                <Button onClick={() => setTentativa(atual => atual + 1)}>Tentar novamente</Button>
            </Callout>}
            {dados && resumo && <>
                <header><h1 ref={foco} tabIndex={-1}>{resumo.titulo}</h1></header>
                <Metadados aviso={resumo} />
                {resumo.publicadoEm && <p className={styles.subtitle}>Versão {resumo.versao}</p>}
                <article className={styles.panel}><p className={styles.content}>{dados.conteudo}</p></article>
                {dados.destinatario && resumo.requerCiencia && !resumo.cienciaPendente &&
                    <Callout tone="success" role="status" title="Ciência confirmada para esta versão." />}
                {dados.recursoPath && <p><Link to={dados.recursoPath}>Abrir recurso relacionado</Link></p>}
                {(ocupado || atualizando) && <p role="status">Atualizando aviso…</p>}
                <div className={styles.actions}>
                    {resumo.cienciaPendente && can(permissoesAviso.confirmar) && (
                        <Button variant="primary" disabled={ocupado || !!atualizando}
                            onClick={() => void executar(() => confirmarCiencia(id, resumo.versao), "Ciência confirmada.")}>
                            Confirmar ciência
                        </Button>
                    )}
                    {dados.podeConsultarIndicadores &&
                        <ButtonLink to={`/avisos/${id}/indicadores`} state={state}>Versões e indicadores</ButtonLink>}
                    {resumo.podeGerenciar && <>
                        {!ocupado && !atualizando && can(permissoesAviso.atualizar) && (
                            <ButtonLink to={`/avisos/${id}/editar`} state={state}>
                                Editar
                            </ButtonLink>
                        )}
                        {!resumo.publicadoEm && can(permissoesAviso.publicar) && <ConfirmDialog container={container}
                            trigger={<Button variant="primary" disabled={ocupado || !!atualizando}>Publicar agora</Button>}
                            title="Publicar aviso agora?" description={resumo.geral ? "O comunicado ficará disponível para todas as contas ativas." : "O comunicado ficará disponível para os destinatários selecionados."}
                            confirmLabel="Publicar aviso" onConfirm={() => void executar(() => publicarAviso(id), "Aviso publicado.")} />}
                        {!resumo.publicadoEm && can(permissoesAviso.atualizar) && <ConfirmDialog container={container} variant="danger"
                            trigger={<Button variant="ghost" disabled={ocupado || !!atualizando}>Excluir</Button>}
                            title="Excluir aviso?" description="O aviso ainda não publicado será excluído definitivamente."
                            confirmLabel="Excluir aviso" onConfirm={() => void executar(() => excluirAviso(id), "Aviso excluído.", true)} />}
                    </>}
                    {resumo.podeFixar && can(permissoesAviso.fixar) && <Button disabled={ocupado || !!atualizando}
                        onClick={() => void executar(() => fixarAviso(id, !resumo.fixado), resumo.fixado ? "Aviso desafixado." : "Aviso fixado.")}>
                        {resumo.fixado ? "Desafixar aviso" : "Fixar aviso"}
                    </Button>}
                </div>
            </>}
        </section>
    );
}
