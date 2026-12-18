import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useBeforeUnload, useBlocker, useNavigate, useParams } from "react-router";
import { useAuth } from "@/hooks/useAuth";
import { useToast } from "@/contexts/ToastContext";
import { erroAviso, obterAviso, obterOpcoesAviso, salvarAviso } from "@/services/avisoService";
import { permissoesAviso, prioridadesAviso, type AvisoDetalhe, type AvisoInput, type OpcoesAviso } from "@/types/Aviso";
import { PublicoAvisoFields } from "./PublicoAvisoFields";
import shared from "@/pages/Gmud/Gmud.module.css";
import styles from "./Avisos.module.css";

const vazio: AvisoInput = {
    titulo: "", conteudo: "", categoriaId: "", prioridade: "Normal",
    publico: { geral: false, departamentos: [], cargos: [], incluidos: [], excluidos: [] },
    recursoTipo: null, recursoId: null, agendadoPara: null, requerCiencia: false, versao: null,
};

function paraDataLocal(iso: string | null) {
    if (!iso) return "";
    const data = new Date(iso);
    return new Date(data.valueOf() - data.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
}

export function AvisoForm() {
    const { id } = useParams();
    const { can, hasRole } = useAuth();
    const podeCompor = (hasRole("Admin") || hasRole("Editor")) && can(permissoesAviso.consultar) &&
        can(id ? permissoesAviso.atualizar : permissoesAviso.criar);
    return (
        <section className={shared.page}>
            <Link className={shared.back} to={id ? `/avisos/${id}` : "/avisos"}>Voltar</Link>
            <header className={shared.header}><div className={shared.title}><h1>{id ? "Editar aviso" : "Novo aviso"}</h1></div></header>
            {podeCompor
                ? <CarregarFormulario key={id ?? "novo"} id={id} admin={hasRole("Admin")} />
                : <p role="alert">Você não pode gerenciar avisos.</p>}
        </section>
    );
}

function CarregarFormulario({ id, admin }: { id?: string; admin: boolean }) {
    const [tentativa, setTentativa] = useState(0);
    const [resultado, setResultado] = useState<{ opcoes?: OpcoesAviso; detalhe?: AvisoDetalhe; erro?: string; tentativa: number }>();
    const estado = resultado?.tentativa === tentativa ? resultado : undefined;

    useEffect(() => {
        const controller = new AbortController();
        void Promise.all([obterOpcoesAviso(controller.signal), id ? obterAviso(id, controller.signal) : undefined])
            .then(([opcoes, detalhe]) => {
                if (!controller.signal.aborted) setResultado({ opcoes, detalhe, tentativa });
            }).catch(error => {
                const erro = erroAviso(error, "Não foi possível carregar o formulário.");
                if (erro && !controller.signal.aborted) setResultado({ erro, tentativa });
            });
        return () => controller.abort();
    }, [id, tentativa]);

    if (!estado) return <p role="status">Carregando formulário…</p>;
    if (estado.erro) return <div className={shared.alert} role="alert">
        <p>{estado.erro}</p>
        <button type="button" className={shared.button} onClick={() => setTentativa(atual => atual + 1)}>Tentar novamente</button>
    </div>;
    if (!estado.opcoes || (id && !estado.detalhe?.edicao)) return <p role="alert">Você não pode editar este aviso.</p>;
    return <EditorAviso id={id} detalhe={estado.detalhe} opcoes={estado.opcoes} admin={admin} />;
}

function EditorAviso({ id, detalhe, opcoes, admin }: { id?: string; detalhe?: AvisoDetalhe; opcoes: OpcoesAviso; admin: boolean }) {
    const { can } = useAuth();
    const podeAgendar = can(permissoesAviso.agendar);
    const inicial = detalhe?.edicao ?? vazio;
    const [input, setInput] = useState(inicial);
    const [agenda, setAgenda] = useState(paraDataLocal(inicial.agendadoPara));
    const [agendar, setAgendar] = useState(Boolean(inicial.agendadoPara));
    const [salvando, setSalvando] = useState(false);
    const [erro, setErro] = useState<string>();
    const salvou = useRef(false);
    const navigate = useNavigate();
    const notify = useToast();
    const publicado = Boolean(detalhe?.resumo.publicadoEm);
    const revisao = publicado && (input.titulo.trim() !== inicial.titulo || input.conteudo !== inicial.conteudo ||
        input.prioridade !== inicial.prioridade);
    const alterado = input !== inicial || agenda !== paraDataLocal(inicial.agendadoPara) || agendar !== Boolean(inicial.agendadoPara);
    const blocker = useBlocker(() => alterado && !salvou.current);

    useEffect(() => {
        if (blocker.state === "blocked") {
            if (!salvando && window.confirm("Sair sem salvar as alterações do aviso?")) blocker.proceed();
            else blocker.reset();
        }
    }, [blocker, salvando]);

    useBeforeUnload(event => {
        if (alterado && !salvou.current) {
            event.preventDefault();
            event.returnValue = "";
        }
    });

    function atualizar<K extends keyof AvisoInput>(campo: K, valor: AvisoInput[K]) {
        setInput(atual => ({ ...atual, [campo]: valor }));
    }

    async function enviar(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (salvando) return;
        const data = agendar ? new Date(agenda) : null;
        if (data && (!Number.isFinite(data.valueOf()) || data.valueOf() <= Date.now())) {
            setErro("Informe uma data futura para o agendamento.");
            return;
        }

        if (revisao && input.requerCiencia &&
            !window.confirm("Publicar a nova versão e solicitar nova ciência aos destinatários?")) return;

        setErro(undefined);
        setSalvando(true);
        try {
            const salvo = await salvarAviso({ ...input, agendadoPara: data?.toISOString() ?? null }, id);
            salvou.current = true;
            const message = revisao ? "Nova versão publicada." : agendar ? "Aviso agendado." :
                publicado ? "Aviso atualizado." : "Rascunho salvo.";
            notify({ type: "success", message });
            void navigate(`/avisos/${salvo}`, { replace: true });
        } catch (error) {
            setErro(erroAviso(error, "Não foi possível salvar o aviso.") ?? undefined);
        } finally {
            setSalvando(false);
        }
    }

    return (
        <form className={shared.form} onSubmit={event => void enviar(event)}>
            <fieldset className={shared.section} disabled={salvando}>
                <legend>{publicado ? `Comunicado · Versão ${inicial.versao}` : "Comunicado"}</legend>
                {publicado && <p className={shared.sectionHint}>
                    Alterar título, conteúdo ou prioridade publica outra versão e preserva o público.
                </p>}
                <div className={shared.field}>
                    <label htmlFor="aviso-titulo">Título</label>
                    <input id="aviso-titulo" value={input.titulo} maxLength={200} required
                        onChange={event => atualizar("titulo", event.target.value)} />
                </div>
                <div className={styles.columns}>
                    <div className={shared.field}>
                        <label htmlFor="aviso-categoria">Categoria</label>
                        <select id="aviso-categoria" value={input.categoriaId} disabled={publicado} required
                            onChange={event => atualizar("categoriaId", event.target.value)}>
                            <option value="">Selecione</option>
                            {detalhe && !opcoes.categorias.some(item => item.id === detalhe.resumo.categoriaId) &&
                                <option value={detalhe.resumo.categoriaId}>{detalhe.resumo.categoria} (inativa)</option>}
                            {opcoes.categorias.map(item => <option value={item.id} key={item.id}>{item.nome}</option>)}
                        </select>
                    </div>
                    <div className={shared.field}>
                        <label htmlFor="aviso-prioridade">Prioridade</label>
                        <select id="aviso-prioridade" value={input.prioridade}
                            onChange={event => {
                                const valor = prioridadesAviso.find(item => item === event.target.value);
                                if (valor) atualizar("prioridade", valor);
                            }}>
                            {prioridadesAviso.map(item => <option key={item}>{item}</option>)}
                        </select>
                    </div>
                </div>
                <div className={shared.field}>
                    <label htmlFor="aviso-conteudo">Conteúdo</label>
                    <textarea id="aviso-conteudo" rows={8} maxLength={20000} required value={input.conteudo}
                        onChange={event => atualizar("conteudo", event.target.value)} />
                </div>
                <div className={styles.columns}>
                    <div className={shared.field}>
                        <label htmlFor="aviso-recurso">Tipo de recurso relacionado</label>
                        <select id="aviso-recurso" value={input.recursoTipo ?? ""} onChange={event => {
                            const valor = event.target.value;
                            setInput(atual => ({ ...atual, recursoTipo: valor === "Procedimento" || valor === "Gmud" ? valor : null, recursoId: null }));
                        }}>
                            <option value="">Nenhum</option>
                            <option value="Procedimento">Procedimento publicado</option>
                            <option value="Gmud">GMUD</option>
                        </select>
                    </div>
                    {input.recursoTipo && <div className={shared.field}>
                        <label htmlFor="aviso-recurso-id">ID do recurso</label>
                        <input id="aviso-recurso-id" required value={input.recursoId ?? ""}
                            pattern="[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}"
                            aria-describedby="aviso-recurso-dica" onChange={event => atualizar("recursoId", event.target.value.trim())} />
                        <span id="aviso-recurso-dica" className={shared.sectionHint}>Copie o identificador do endereço da página do recurso.</span>
                    </div>}
                </div>
            </fieldset>
            {!publicado && <fieldset disabled={salvando} className={styles.publico}>
                <PublicoAvisoFields publico={input.publico} opcoes={opcoes} admin={admin}
                    onChange={valor => atualizar("publico", valor)} />
                <label className={styles.check}>
                    <input type="checkbox" checked={input.requerCiencia}
                        onChange={event => atualizar("requerCiencia", event.target.checked)} />
                    Solicitar confirmação de ciência
                </label>
                {(podeAgendar || agendar) && <label className={styles.check}>
                    <input type="checkbox" checked={agendar} onChange={event => setAgendar(event.target.checked)} />
                    Agendar publicação
                </label>}
                {agendar && <div className={shared.field}>
                    <label htmlFor="aviso-agenda">Data e hora locais</label>
                    <input id="aviso-agenda" type="datetime-local" required disabled={!podeAgendar} value={agenda}
                        onChange={event => setAgenda(event.target.value)} />
                </div>}
            </fieldset>}
            {erro && <p className={shared.alert} role="alert">{erro}</p>}
            <div className={shared.actions}>
                <button className={shared.primaryButton} type="submit" disabled={salvando || (agendar && !podeAgendar)}>
                    {salvando ? "Salvando…" : revisao ? "Publicar nova versão" : agendar ? "Salvar agendamento" :
                        publicado ? "Salvar alterações" : "Salvar rascunho"}
                </button>
            </div>
        </form>
    );
}
