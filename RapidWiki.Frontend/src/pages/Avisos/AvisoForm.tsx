import { useEffect, useRef, useState, type FormEvent } from "react";
import { useLocation, useBeforeUnload, useBlocker, useNavigate, useParams } from "react-router";
import { useAuth } from "@/hooks/useAuth";
import { useToast } from "@/contexts/ToastContext";
import { erroAviso, obterAviso, obterOpcoesAviso, salvarAviso } from "@/services/avisoService";
import { permissoesAviso, prioridadesAviso, type AvisoDetalhe, type AvisoInput, type OpcoesAviso } from "@/types/Aviso";
import { PublicoAvisoFields } from "./PublicoAvisoFields";
import { ArrowLeft } from "lucide-react";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink, Checkbox, Input, Textarea } from "@/design-system/Controls";
import { Select } from "@/design-system/Selectors";
import { Callout } from "@/design-system/Feedback";
import { avisoOrigem } from "./avisoNavigation";
import { RecursoAvisoFields } from "./RecursoAvisoFields";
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
    const { state } = useLocation();
    const { theme } = useTheme();
    const { can, hasRole } = useAuth();
    const podeCompor = (hasRole("Admin") || hasRole("Editor")) && can(permissoesAviso.consultar) &&
        can(id ? permissoesAviso.atualizar : permissoesAviso.criar);
    return (
        <section className={styles.page} data-rw-theme={theme}>
            <ButtonLink variant="ghost" to={id ? `/avisos/${id}` : avisoOrigem(state)} state={state}>
                <ArrowLeft size={16} aria-hidden="true" /> {id ? "Voltar ao aviso" : "Voltar à lista"}
            </ButtonLink>
            <header className={styles.header}><h1>{id ? "Editar aviso" : "Novo aviso"}</h1></header>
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
    if (estado.erro) return <Callout tone="danger" role="alert" title={estado.erro}>
        <Button onClick={() => setTentativa(atual => atual + 1)}>Tentar novamente</Button>
    </Callout>;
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
    const { state } = useLocation();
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
            event.currentTarget.querySelector<HTMLInputElement>("#aviso-agenda")?.focus();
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
            void navigate(`/avisos/${salvo}`, { replace: true, state });
        } catch (error) {
            setErro(erroAviso(error, "Não foi possível salvar o aviso.") ?? undefined);
        } finally {
            setSalvando(false);
        }
    }

    return (
        <form className={styles.form} onSubmit={event => void enviar(event)}>
            <fieldset className={styles.section} disabled={salvando}>
                <legend>{publicado ? `Comunicado · Versão ${inicial.versao}` : "Comunicado"}</legend>
                {publicado && <p className={styles.hint}>
                    Alterar título, conteúdo ou prioridade publica outra versão e preserva o público.
                </p>}
                <div className={styles.field}>
                    <label htmlFor="aviso-titulo">Título</label>
                    <Input id="aviso-titulo" value={input.titulo} maxLength={200} required
                        onChange={event => atualizar("titulo", event.target.value)} />
                </div>
                <div className={styles.columns}>
                    <div className={styles.field}>
                        <label htmlFor="aviso-categoria">Categoria</label>
                        <Select id="aviso-categoria" value={input.categoriaId} disabled={publicado} required
                            onValueChange={choice => atualizar("categoriaId", choice)}
                            options={[
                                { value: "", label: "Selecione" },
                                ...(detalhe && !opcoes.categorias.some(item => item.id === detalhe.resumo.categoriaId) ? [{ value: detalhe.resumo.categoriaId, label: `${detalhe.resumo.categoria} (inativa)` }] : []),
                                ...opcoes.categorias.map(item => ({ value: item.id, label: item.nome })),
                            ]} />
                    </div>
                    <div className={styles.field}>
                        <label htmlFor="aviso-prioridade">Prioridade</label>
                        <Select id="aviso-prioridade" value={input.prioridade}
                            onValueChange={choice => {
                                const valor = prioridadesAviso.find(item => item === choice);
                                if (valor) atualizar("prioridade", valor);
                            }}
                            options={[
                                ...prioridadesAviso.map(item => ({ value: item, label: item })),
                            ]} />
                    </div>
                </div>
                <div className={styles.field}>
                    <label htmlFor="aviso-conteudo">Conteúdo</label>
                    <Textarea id="aviso-conteudo" rows={8} maxLength={20000} required value={input.conteudo}
                        onChange={event => atualizar("conteudo", event.target.value)} />
                </div>
            </fieldset>
            <fieldset className={styles.section} disabled={salvando}>
                <legend>Recurso relacionado</legend>
                <div className={styles.field}>
                    <label htmlFor="aviso-recurso">Tipo de recurso relacionado</label>
                    <Select id="aviso-recurso" value={input.recursoTipo ?? ""} onValueChange={choice => {
                        const valor = choice;
                        setInput(atual => ({ ...atual, recursoTipo: valor === "Procedimento" || valor === "Gmud" ? valor : null, recursoId: null }));
                    }}
                        options={[
                            { value: "", label: "Nenhum" },
                            { value: "Procedimento", label: "Procedimento publicado" },
                            { value: "Gmud", label: "GMUD" },
                        ]} />
                </div>
                {input.recursoTipo && <RecursoAvisoFields key={input.recursoTipo} tipo={input.recursoTipo}
                    idInicial={id && inicial.recursoTipo === input.recursoTipo ? inicial.recursoId ?? undefined : undefined}
                    value={input.recursoId ?? ""} onChange={value => atualizar("recursoId", value)} />}
            </fieldset>
            {!publicado && <>
                <fieldset className={styles.publico} disabled={salvando}>
                    <PublicoAvisoFields publico={input.publico} opcoes={opcoes} admin={admin}
                        onChange={valor => atualizar("publico", valor)} />
                </fieldset>
                <fieldset className={styles.section} disabled={salvando}>
                    <legend>Publicação e ciência</legend>
                    <Checkbox checked={input.requerCiencia} onChange={event => atualizar("requerCiencia", event.target.checked)}>
                        Solicitar confirmação de ciência
                    </Checkbox>
                    {(podeAgendar || agendar) && <Checkbox checked={agendar} onChange={event => setAgendar(event.target.checked)}>
                        Agendar publicação
                    </Checkbox>}
                    {agendar ? <div className={styles.field}>
                        <label htmlFor="aviso-agenda">Data e hora locais</label>
                        <Input id="aviso-agenda" type="datetime-local" required disabled={!podeAgendar} value={agenda}
                            onChange={event => setAgenda(event.target.value)} />
                    </div> : <p className={styles.hint}>O rascunho pode ser publicado pela tela de detalhe.</p>}
                </fieldset>
            </>}
            {erro && <Callout tone="danger" role="alert" title={erro} />}
            <div className={styles.actions}>
                <ButtonLink to={id ? `/avisos/${id}` : avisoOrigem(state)} state={state} inert={salvando}>Cancelar</ButtonLink>
                <Button variant="primary" type="submit" loading={salvando} disabled={agendar && !podeAgendar}>
                    {salvando ? "Salvando…" : revisao ? "Publicar nova versão" : agendar ? "Salvar agendamento" :
                        publicado ? "Salvar alterações" : "Salvar rascunho"}
                </Button>
            </div>
        </form>
    );
}
