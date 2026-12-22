import { getGmudCatalog } from "@/services/gmudCatalogService";
import type { GmudCatalog } from "@/types/GmudCatalog";
import { DateTimePicker } from "@/components/DateTimePicker/DateTimePicker";
import { Dialog } from "@base-ui/react/dialog";
import { ArrowDown, ArrowLeft, ArrowUp, Plus, Trash2, X } from "lucide-react";
import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Link, Navigate, useBlocker, useLocation, useNavigate, useParams, useSearchParams } from "react-router";

import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink, Input, Textarea } from "@/design-system/Controls";
import { Combobox, Select } from "@/design-system/Selectors";
import { Callout } from "@/design-system/Feedback";
import { gmudListBack, useGmudSectionNavigation } from "./gmudNavigation";
import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";
import { CANAL, deInputLocal, formatarDuracao, MOMENTO, opcoes, paraInputLocal, PRIORIDADE, RISCO } from "@/lib/gmud";
import { createGmud, getGmud, getUsuariosGmud, GmudApiError, updateGmud } from "@/services/gmudService";
import type {
    CanalComunicacao,
    GmudDetalhe,
    GmudFormulario,
    GmudReferencia,
    GmudRegra,
    MomentoComunicacao,
    NivelRisco,
    PrioridadeGmud,
    TipoGmud,
    UsuarioGmud,
} from "@/types/Gmud";

import styles from "./Gmud.module.css";
import { Carregando, RegrasLista } from "./GmudParts";

const TITULO_MAXIMO = 120;
const PROTOCOLO_MAXIMO = 50;
const DOCUMENTACAO_MAXIMO = 2048;
const RESULTADOS_BUSCA = 8;

/** Duração da indisponibilidade: blocos de 30 minutos até 24 horas. */
const DURACOES = Array.from({ length: 48 }, (_, indice) => (indice + 1) * 30);

let proximaChave = 0;
const novaChave = () => `item-${++proximaChave}`;

interface PassoForm {
    chave: string;
    descricao: string;
    responsavel: string;
    responsavelUsuarioId: string;
}

interface ComunicacaoForm {
    chave: string;
    /** Usuário da wiki avisado; vazio quando a parte é digitada (clientes, terceiros). */
    usuarioId: string;
    parte: string;
    contato: string;
    canal: CanalComunicacao | "";
    momento: MomentoComunicacao | "";
}

/** Estado editável: datas em horário local (AAAA-MM-DDTHH:mm) e números como texto. */
interface FormState {
    titulo: string;
    tipo: TipoGmud | "";
    prioridade: PrioridadeGmud;
    oQueSeraFeito: string;
    justificativa: string;
    protocolosIxc: string[];
    ambienteIds: string[];
    departamentoImpactadoIds: string[];
    impactoOpcaoId: string;
    documentacoes: string[];
    haveraIndisponibilidade: boolean;
    duracaoIndisponibilidadeMinutos: string;
    impactaClientes: boolean;
    quantidadeClientes: string;
    observacaoClientes: string;
    risco: NivelRisco;
    riscoExecucao: string;
    riscoNaoImplementacao: string;
    inicioPrevisto: string;
    fimPrevisto: string;
    deadline: string;
    dataAlternativa: string;
    precisaBackup: boolean;
    backupResponsavel: string;
    backupEm: string;
    responsavelTecnicoId: string;
    executorIds: string[];
    validadorIds: string[];
    gestorIds: string[];
    recursosNecessarios: string;
    passosExecucao: PassoForm[];
    comunicacoes: ComunicacaoForm[];
}

const VAZIO: FormState = {
    titulo: "",
    tipo: "",
    prioridade: "Media",
    oQueSeraFeito: "",
    justificativa: "",
    protocolosIxc: [],
    ambienteIds: [],
    departamentoImpactadoIds: [],
    impactoOpcaoId: "",
    documentacoes: [],
    haveraIndisponibilidade: false,
    duracaoIndisponibilidadeMinutos: "",
    impactaClientes: false,
    quantidadeClientes: "",
    observacaoClientes: "",
    risco: "Baixo",
    riscoExecucao: "",
    riscoNaoImplementacao: "",
    inicioPrevisto: "",
    fimPrevisto: "",
    deadline: "",
    dataAlternativa: "",
    precisaBackup: false,
    backupResponsavel: "",
    backupEm: "",
    responsavelTecnicoId: "",
    executorIds: [],
    validadorIds: [],
    gestorIds: [],
    recursosNecessarios: "",
    passosExecucao: [],
    comunicacoes: [],
};

const texto = (valor: number | null) => (valor === null ? "" : String(valor));

function numero(valor: string): number | null {
    if (!valor.trim()) {
        return null;
    }

    const convertido = Number(valor);
    return Number.isFinite(convertido) ? Math.trunc(convertido) : null;
}

function pessoasDe(gmud: GmudDetalhe) {
    return {
        responsavelTecnicoId: gmud.responsavelTecnico?.id ?? "",
        executorIds: gmud.executores.map((executor) => executor.id),
        validadorIds: gmud.validadores.map((validador) => validador.usuario.id),
        gestorIds: gmud.gestoresEnvolvidos.map((gestor) => gestor.id),
        recursosNecessarios: gmud.recursosNecessarios,
    };
}

function comunicacoesDe(gmud: GmudDetalhe): ComunicacaoForm[] {
    return gmud.comunicacoes.map((comunicacao) => ({
        chave: novaChave(),
        usuarioId: comunicacao.usuarioId ?? "",
        parte: comunicacao.parte,
        contato: comunicacao.contato,
        canal: comunicacao.canal ?? "",
        momento: comunicacao.momento ?? "",
    }));
}

function deDetalhe(gmud: GmudDetalhe): FormState {
    return {
        titulo: gmud.titulo,
        tipo: gmud.tipo,
        prioridade: gmud.prioridade,
        oQueSeraFeito: gmud.oQueSeraFeito,
        justificativa: gmud.justificativa,
        protocolosIxc: gmud.protocolosIxc,
        ambienteIds: gmud.ambientesSelecionados.map(item => item.id),
        departamentoImpactadoIds: gmud.departamentosImpactados.map(item => item.id),
        impactoOpcaoId: gmud.impactoOpcaoId ?? "",
        documentacoes: gmud.documentacoes,
        haveraIndisponibilidade: gmud.haveraIndisponibilidade,
        duracaoIndisponibilidadeMinutos: texto(gmud.duracaoIndisponibilidadeMinutos),
        impactaClientes: gmud.impactaClientes,
        quantidadeClientes: texto(gmud.quantidadeClientes),
        observacaoClientes: gmud.observacaoClientes,
        risco: gmud.risco,
        riscoExecucao: gmud.riscoExecucao,
        riscoNaoImplementacao: gmud.riscoNaoImplementacao,
        inicioPrevisto: paraInputLocal(gmud.inicioPrevisto),
        fimPrevisto: paraInputLocal(gmud.fimPrevisto),
        deadline: paraInputLocal(gmud.deadline),
        dataAlternativa: paraInputLocal(gmud.dataAlternativa),
        precisaBackup: gmud.precisaBackup,
        backupResponsavel: gmud.backupResponsavel,
        backupEm: paraInputLocal(gmud.backupEm),
        ...pessoasDe(gmud),
        passosExecucao: gmud.passosExecucao.map((passo) => ({
            chave: novaChave(),
            descricao: passo.descricao,
            responsavel: passo.responsavel,
            responsavelUsuarioId: passo.responsavelUsuarioId ?? "",
        })),
        comunicacoes: comunicacoesDe(gmud),
    };
}

/** Correção: parte dos ambientes, protocolos, pessoas e comunicação da GMUD original; o plano é novo. */
function deOrigem(origem: GmudDetalhe): FormState {
    return {
        ...VAZIO,
        titulo: `Correção: ${origem.titulo}`.slice(0, TITULO_MAXIMO),
        prioridade: origem.prioridade,
        protocolosIxc: origem.protocolosIxc,
        ambienteIds: origem.ambientesSelecionados.map(item => item.id),
        haveraIndisponibilidade: origem.haveraIndisponibilidade,
        duracaoIndisponibilidadeMinutos: texto(origem.duracaoIndisponibilidadeMinutos),
        impactaClientes: origem.impactaClientes,
        quantidadeClientes: texto(origem.quantidadeClientes),
        observacaoClientes: origem.observacaoClientes,
        risco: origem.risco,
        ...pessoasDe(origem),
        comunicacoes: comunicacoesDe(origem),
    };
}

function paraFormulario(form: FormState, tipo: TipoGmud): GmudFormulario {
    return {
        titulo: form.titulo.trim(),
        tipo,
        prioridade: form.prioridade,
        oQueSeraFeito: form.oQueSeraFeito,
        justificativa: form.justificativa,
        protocolosIxc: form.protocolosIxc,
        ambientesAfetados: [],
        ambienteIds: form.ambienteIds,
        departamentoImpactadoIds: form.departamentoImpactadoIds,
        impactoOpcaoId: form.impactoOpcaoId || null,
        documentacoes: form.documentacoes,
        haveraIndisponibilidade: form.haveraIndisponibilidade,
        duracaoIndisponibilidadeMinutos: form.haveraIndisponibilidade ? numero(form.duracaoIndisponibilidadeMinutos) : null,
        impactaClientes: form.impactaClientes,
        quantidadeClientes: form.impactaClientes ? numero(form.quantidadeClientes) : null,
        observacaoClientes: form.impactaClientes ? form.observacaoClientes : "",
        risco: form.risco,
        riscoExecucao: form.riscoExecucao,
        riscoNaoImplementacao: form.riscoNaoImplementacao,
        inicioPrevisto: deInputLocal(form.inicioPrevisto),
        fimPrevisto: deInputLocal(form.fimPrevisto),
        deadline: deInputLocal(form.deadline),
        dataAlternativa: deInputLocal(form.dataAlternativa),
        precisaBackup: form.precisaBackup,
        backupResponsavel: form.precisaBackup ? form.backupResponsavel : "",
        backupEm: form.precisaBackup ? deInputLocal(form.backupEm) : null,
        responsavelTecnicoId: form.responsavelTecnicoId || null,
        executorIds: form.executorIds,
        validadorIds: form.validadorIds,
        gestorIds: form.gestorIds,
        recursosNecessarios: form.recursosNecessarios,
        passosExecucao: form.passosExecucao.map(({ descricao, responsavel, responsavelUsuarioId }) => ({
            descricao,
            responsavel,
            responsavelUsuarioId: responsavelUsuarioId || null,
        })),
        comunicacoes: form.comunicacoes.map(({ usuarioId, parte, contato, canal, momento }) => ({
            parte,
            contato,
            canal: canal || null,
            momento: momento || null,
            usuarioId: usuarioId || null,
        })),
    };
}

function Secao({ id, titulo, dica, children }: { id: string; titulo: string; dica?: string; children: ReactNode }) {
    return (
        <section id={id} tabIndex={id ? -1 : undefined} className={styles.section}>
            <h2>{titulo}</h2>
            {dica && <p className={styles.sectionHint}>{dica}</p>}
            <div className={styles.sectionBody}>{children}</div>
        </section>
    );
}

/** Lista com inclusão, exclusão e reordenação de itens. */
function ListaRepetivel<T extends { chave: string }>({ itens, rotulo, vazio, onChange, criar, renderizar }: {
    itens: T[];
    rotulo: string;
    vazio: string;
    onChange: (itens: T[]) => void;
    criar: () => T;
    renderizar: (item: T, alterar: (parcial: Partial<T>) => void, indice: number) => ReactNode;
}) {
    function mover(indice: number, destino: number) {
        const copia = [...itens];
        const [item] = copia.splice(indice, 1);
        copia.splice(destino, 0, item);
        onChange(copia);
    }

    return (
        <div className={styles.repeatList}>
            {itens.length === 0 && <p className={styles.sectionHint}>{vazio}</p>}

            {itens.map((item, indice) => (
                <div key={item.chave} className={styles.repeatItem}>
                    <span className={styles.repeatIndex}>{indice + 1}</span>
                    <div className={styles.repeatFields}>
                        {renderizar(
                            item,
                            (parcial) => onChange(itens.map((atual) => (atual.chave === item.chave ? { ...atual, ...parcial } : atual))),
                            indice,
                        )}
                    </div>
                    <div className={styles.repeatControls}>
                        <Button
                            type="button"
                            iconOnly
                            disabled={indice === 0}
                            onClick={() => mover(indice, indice - 1)}
                            aria-label={`Mover ${rotulo} ${indice + 1} para cima`}
                        >
                            <ArrowUp size={14} aria-hidden="true" />
                        </Button>
                        <Button
                            type="button"
                            iconOnly
                            disabled={indice === itens.length - 1}
                            onClick={() => mover(indice, indice + 1)}
                            aria-label={`Mover ${rotulo} ${indice + 1} para baixo`}
                        >
                            <ArrowDown size={14} aria-hidden="true" />
                        </Button>
                        <Button
                            type="button"
                            iconOnly
                            onClick={() => onChange(itens.filter((atual) => atual.chave !== item.chave))}
                            aria-label={`Remover ${rotulo} ${indice + 1}`}
                        >
                            <Trash2 size={14} aria-hidden="true" />
                        </Button>
                    </div>
                </div>
            ))}

            <Button type="button" className={styles.addButton} onClick={() => onChange([...itens, criar()])}>
                <Plus size={14} aria-hidden="true" /> Adicionar {rotulo}
            </Button>
        </div>
    );
}

/** Lista de textos: digita o valor e confirma com Enter ou Adicionar. Valores repetidos são ignorados. */
function ListaTextos({ id, rotulo, placeholder, maxLength, dica, rotuloItem, validar, valores, onChange }: {
    id: string;
    rotulo: string;
    placeholder: string;
    maxLength: number;
    dica: string;
    rotuloItem: string;
    /** Devolve a mensagem de erro do valor, ou vazio quando ele é aceito. */
    validar?: (valor: string) => string;
    valores: string[];
    onChange: (valores: string[]) => void;
}) {
    const [novo, setNovo] = useState("");
    const [erro, setErro] = useState("");

    function adicionar() {
        const valor = novo.trim();
        const mensagem = valor ? validar?.(valor) ?? "" : "";

        if (mensagem) {
            setErro(mensagem);
            return;
        }

        if (valor && !valores.some((atual) => atual.toLowerCase() === valor.toLowerCase())) {
            onChange([...valores, valor]);
        }

        setNovo("");
        setErro("");
    }

    return (
        <div className={styles.field}>
            <label htmlFor={id}>{rotulo}</label>
            <div className={styles.inlineAdd}>
                <Input
                    id={id}
                    value={novo}
                    maxLength={maxLength}
                    onChange={(event) => {
                        setNovo(event.target.value);
                        setErro("");
                    }}
                    onKeyDown={(event) => {
                        if (event.key === "Enter") {
                            event.preventDefault();
                            adicionar();
                        }
                    }}
                    placeholder={placeholder}
                    aria-invalid={Boolean(erro)}
                    aria-describedby={erro ? `${id}-erro` : undefined}
                />
                <Button type="button" onClick={adicionar} disabled={!novo.trim()}>
                    <Plus size={14} aria-hidden="true" /> Adicionar
                </Button>
            </div>
            {erro && <span id={`${id}-erro`} className={styles.fieldError}>{erro}</span>}
            {valores.length > 0 ? (
                <ul className={styles.chips} aria-label={`${rotulo} incluídos`}>
                    {valores.map((valor) => (
                        <li key={valor} className={styles.chip}>
                            <span className={styles.chipText}>{valor}</span>
                            <Button
                                type="button"
                                onClick={() => onChange(valores.filter((atual) => atual !== valor))}
                                aria-label={`Remover ${rotuloItem} ${valor}`}
                            >
                                <X size={12} aria-hidden="true" />
                            </Button>
                        </li>
                    ))}
                </ul>
            ) : (
                <span className={styles.fieldHint}>{dica}</span>
            )}
        </div>
    );
}

/** Aceita só endereços http ou https, como a API. */
function validarDocumentacao(valor: string): string {
    try {
        const url = new URL(valor);
        if (url.protocol === "http:" || url.protocol === "https:") {
            return "";
        }
    } catch {
        // Cai na mensagem abaixo.
    }

    return "Informe um endereço completo, começando com http:// ou https://.";
}

/** Contato do usuário para o canal: e-mail no E-mail, telefone no Telefone e no WhatsApp. */
function contatoDoUsuario(usuario: UsuarioGmud | undefined, canal: CanalComunicacao | ""): string | undefined {
    if (!usuario) {
        return undefined;
    }

    if (canal === "Email") {
        return usuario.email;
    }

    if (canal === "Telefone" || canal === "WhatsApp") {
        return usuario.telefone ?? "";
    }

    return undefined;
}

const semAcento = (texto: string) => texto.normalize("NFD").replace(/\p{Diacritic}/gu, "").toLowerCase();

/** Busca de usuários da wiki para incluir na comunicação. */
function BuscaUsuarioAvisado({ usuarios, jaIncluidos, onEscolher }: {
    usuarios: UsuarioGmud[];
    jaIncluidos: string[];
    onEscolher: (usuario: UsuarioGmud) => void;
}) {
    const [termo, setTermo] = useState("");
    const busca = semAcento(termo.trim());
    const resultados = busca
        ? usuarios
            .filter((usuario) => !jaIncluidos.includes(usuario.id))
            .filter((usuario) => semAcento(usuario.nome).includes(busca) || usuario.email.toLowerCase().includes(busca))
            .slice(0, RESULTADOS_BUSCA)
        : [];

    function escolher(usuario: UsuarioGmud) {
        onEscolher(usuario);
        setTermo("");
    }

    return (
        <div className={styles.field}>
            <label htmlFor="buscaAvisado">Avisar usuário da wiki</label>
            <Combobox id="buscaAvisado" value="" searchValue={termo} onSearchChange={setTermo}
                placeholder="Pesquise pelo nome ou e-mail" aria-describedby="buscaAvisado-dica"
                options={resultados.map(usuario => ({
                    value: usuario.id,
                    label: usuario.nome,
                    description: [usuario.email, usuario.telefone].filter(Boolean).join(" · "),
                }))}
                onValueChange={id => {
                    const usuario = resultados.find(item => item.id === id);
                    if (usuario) escolher(usuario);
                }} />
            <span id="buscaAvisado-dica" className={styles.fieldHint}>
                O usuário entra na lista abaixo com o contato do cadastro, conforme o canal escolhido. Para clientes ou
                terceiros, use Adicionar comunicação.
            </span>
        </div>
    );
}

/** Escolha de vários usuários: seleciona na lista e o usuário vira um chip removível. */
function SeletorUsuarios({ id, rotulo, dica, usuarios, valores, onChange }: {
    id: string;
    rotulo: string;
    dica: string;
    usuarios: UsuarioGmud[];
    valores: string[];
    onChange: (valores: string[]) => void;
}) {
    const nomes = new Map(usuarios.map((usuario) => [usuario.id, usuario.nome]));
    const disponiveis = usuarios.filter((usuario) => !valores.includes(usuario.id));

    return (
        <div className={styles.field}>
            <label htmlFor={id}>{rotulo}</label>
            <Select
                id={id}
                value=""
                onValueChange={(choice) => choice && onChange([...valores, choice])}
                options={[
                    { value: "", label: disponiveis.length > 0 ? "Adicionar…" : "Ninguém disponível" },
                    ...disponiveis.map((usuario) => ({ value: usuario.id, label: usuario.nome })),
                ]} />
            {valores.length > 0 ? (
                <ul className={styles.chips} aria-label={rotulo}>
                    {valores.map((valor) => (
                        <li key={valor} className={styles.chip}>
                            {nomes.get(valor) ?? "Usuário indisponível"}
                            <Button
                                type="button"
                                onClick={() => onChange(valores.filter((atual) => atual !== valor))}
                                aria-label={`Remover ${nomes.get(valor) ?? "usuário"} de ${rotulo.toLowerCase()}`}
                            >
                                <X size={12} aria-hidden="true" />
                            </Button>
                        </li>
                    ))}
                </ul>
            ) : (
                <span className={styles.fieldHint}>{dica}</span>
            )}
        </div>
    );
}

function Passos({ itens, usuarios, onChange }: {
    itens: PassoForm[];
    usuarios: UsuarioGmud[];
    onChange: (itens: PassoForm[]) => void;
}) {
    return (
        <ListaRepetivel
            itens={itens}
            rotulo="passo"
            vazio="Nenhum passo incluído."
            onChange={onChange}
            criar={() => ({ chave: novaChave(), descricao: "", responsavel: "", responsavelUsuarioId: "" })}
            renderizar={(passo, alterar, indice) => (
                <>
                    <div className={styles.field}>
                        <label htmlFor={`${passo.chave}-descricao`}>Descrição</label>
                        <Textarea
                            id={`${passo.chave}-descricao`}
                            className={styles.stepDescription}
                            rows={3}
                            value={passo.descricao}
                            onChange={(event) => alterar({ descricao: event.target.value })}
                            placeholder={indice === 0 ? "Ex.: Salvar a configuração atual" : undefined}
                        />
                    </div>
                    <div className={`${styles.field} ${styles.narrow}`}>
                        <label htmlFor={`${passo.chave}-responsavel`}>Responsável</label>
                        <Input
                            id={`${passo.chave}-responsavel`}
                            value={passo.responsavel}
                            onChange={(event) => alterar({ responsavel: event.target.value })}
                            placeholder="Pessoa, equipe ou terceiro"
                        />
                    </div>
                    <div className={`${styles.field} ${styles.narrow}`}>
                        <label htmlFor={`${passo.chave}-responsavel-usuario`}>Conta cadastrada (opcional)</label>
                        <Select
                            id={`${passo.chave}-responsavel-usuario`}
                            value={passo.responsavelUsuarioId}
                            onValueChange={(choice) => {
                                const id = choice;
                                const usuario = usuarios.find((item) => item.id === id);
                                alterar({
                                    responsavelUsuarioId: id,
                                    responsavel: usuario?.nome ?? passo.responsavel,
                                });
                            }}
                            options={[
                                { value: "", label: "Responsável externo ou texto livre" },
                                ...(passo.responsavelUsuarioId && !usuarios.some((usuario) => usuario.id === passo.responsavelUsuarioId) ? [{ value: passo.responsavelUsuarioId, label: "Conta indisponível — selecione outra ou remova" }] : []),
                                ...usuarios.map((usuario) => ({ value: usuario.id, label: usuario.nome })),
                            ]} />
                        <span className={styles.fieldHint}>A seleção liga explicitamente o passo a uma conta ativa; não altera quem pode executar a GMUD.</span>
                    </div>
                </>
            )}
        />
    );
}

type Carga =
    | { tipo: "erro"; mensagem: string }
    | { tipo: "pronto"; form: FormState; gmud?: GmudDetalhe; origem?: GmudReferencia };

export function GmudForm() {
    const { gmudId } = useParams();
    const [searchParams] = useSearchParams();
    const origemId = gmudId ? null : searchParams.get("origem");
    const navigate = useNavigate();
    const irParaSecao = useGmudSectionNavigation();
    const { state } = useLocation();
    const lista = gmudListBack(state);
    const { theme } = useTheme();
    const [portal, setPortal] = useState<HTMLDivElement | null>(null);
    const [retry, setRetry] = useState(0);
    const tituloRef = useRef<HTMLInputElement>(null);
    const notify = useToast();
    const { can, hasRole, user } = useAuth();
    const canWrite = can(gmudId ? "gmuds.atualizar" : "gmuds.criar") &&
        (hasRole("Admin") || hasRole("Editor"));

    const chaveCarga = `${gmudId ?? "nova"}|${origemId ?? ""}|${retry}`;
    const [carga, setCarga] = useState<{ chave: string; resultado: Carga }>();
    const [usuarios, setUsuarios] = useState<UsuarioGmud[]>([]);
    const [catalogo, setCatalogo] = useState<GmudCatalog>({ ambientes: [], impactos: [], tipos: [], departamentos: [] });
    const [form, setForm] = useState<FormState>(VAZIO);
    const [salvo, setSalvo] = useState<string>("");
    const [salvando, setSalvando] = useState(false);
    const [erro, setErro] = useState("");
    const [regras, setRegras] = useState<GmudRegra[]>([]);
    const navegandoAposSalvar = useRef(false);
    const continuarRef = useRef<HTMLButtonElement>(null);

    const resultado = carga?.chave === chaveCarga ? carga.resultado : undefined;
    const gmud = resultado?.tipo === "pronto" ? resultado.gmud : undefined;
    const origem = resultado?.tipo === "pronto" ? resultado.origem : undefined;
    const alterado = resultado?.tipo === "pronto" && JSON.stringify(form) !== salvo;

    const deveBloquear = useCallback<Exclude<Parameters<typeof useBlocker>[0], boolean>>(
        ({ currentLocation, nextLocation }) => alterado && !navegandoAposSalvar.current &&
            (currentLocation.pathname !== nextLocation.pathname || currentLocation.search !== nextLocation.search),
        [alterado],
    );
    const blocker = useBlocker(deveBloquear);

    useEffect(() => {
        if (!alterado) {
            return;
        }

        function confirmarSaida(event: BeforeUnloadEvent) {
            if (!navegandoAposSalvar.current) {
                event.preventDefault();
                event.returnValue = true;
            }
        }

        window.addEventListener("beforeunload", confirmarSaida);
        return () => window.removeEventListener("beforeunload", confirmarSaida);
    }, [alterado]);

    useEffect(() => {
        if (!canWrite) {
            return;
        }

        const controller = new AbortController();

        async function carregar(): Promise<Carga> {
            const [listaUsuarios, opcoes, detalhe, detalheOrigem] = await Promise.all([
                getUsuariosGmud(controller.signal),
                getGmudCatalog(controller.signal),
                gmudId ? getGmud(gmudId, controller.signal) : Promise.resolve(undefined),
                origemId ? getGmud(origemId, controller.signal) : Promise.resolve(undefined),
            ]);

            if (!controller.signal.aborted) {
                setUsuarios(listaUsuarios);
                setCatalogo(opcoes);
            }

            // Usuário avisado que deixou de estar ativo vira parte digitada: a API só aceita usuários ativos.
            const ativos = new Set(listaUsuarios.map((usuario) => usuario.id));
            const comAvisadosAtivos = (form: FormState): FormState => ({
                ...form,
                comunicacoes: form.comunicacoes.map((comunicacao) =>
                    ativos.has(comunicacao.usuarioId) ? comunicacao : { ...comunicacao, usuarioId: "" }),
            });

            if (detalhe) {
                return { tipo: "pronto", form: comAvisadosAtivos(deDetalhe(detalhe)), gmud: detalhe };
            }

            const tipo = opcoes.tipos.find(item => item.id === "Normal" && item.ativa)?.id ?? "";

            if (detalheOrigem) {
                if (detalheOrigem.status !== "Concluida") {
                    return { tipo: "erro", mensagem: "Só uma GMUD concluída pode receber uma GMUD de correção." };
                }

                return {
                    tipo: "pronto",
                    form: comAvisadosAtivos({
                        ...deOrigem(detalheOrigem),
                        tipo,
                        ambienteIds: detalheOrigem.ambientesSelecionados
                            .map(item => item.id).filter(id => opcoes.ambientes.some(item => item.id === id)),
                    }),
                    origem: { id: detalheOrigem.id, codigo: detalheOrigem.codigo, titulo: detalheOrigem.titulo, status: detalheOrigem.status },
                };
            }

            return { tipo: "pronto", form: { ...VAZIO, tipo } };
        }

        carregar()
            .then((resultadoCarga) => {
                if (controller.signal.aborted) return;
                if (resultadoCarga.tipo === "pronto") {
                    setForm(resultadoCarga.form);
                    setSalvo(origemId ? JSON.stringify(VAZIO) : JSON.stringify(resultadoCarga.form));
                }

                setErro("");
                setRegras([]);
                setCarga({ chave: chaveCarga, resultado: resultadoCarga });
            })
            .catch((error: Error) => {
                if (!controller.signal.aborted) {
                    setCarga({ chave: chaveCarga, resultado: { tipo: "erro", mensagem: error.message } });
                }
            });

        return () => controller.abort();
    }, [canWrite, gmudId, origemId, chaveCarga]);

    function alterar<K extends keyof FormState>(campo: K, valor: FormState[K]) {
        setForm((atual) => ({ ...atual, [campo]: valor }));
    }

    async function salvar(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();

        if (salvando) {
            return;
        }

        const dataInvalida = event.currentTarget.querySelector<HTMLInputElement>("input[data-date-time]:invalid");
        if (dataInvalida) {
            dataInvalida.reportValidity();
            return;
        }

        if (!form.titulo.trim()) {
            setRegras([]);
            setErro("Informe o título da GMUD.");
            tituloRef.current?.focus();
            return;
        }

        if (!form.tipo) {
            setRegras([]);
            setErro("Selecione um tipo de GMUD ativo.");
            return;
        }

        setSalvando(true);
        setErro("");
        setRegras([]);

        try {
            const dados = paraFormulario(form, form.tipo);
            let id = gmudId;

            if (gmudId) {
                await updateGmud(gmudId, dados);
            } else {
                id = await createGmud(dados, origem?.id);
            }

            setSalvo(JSON.stringify(form));
            notify({ type: "success", message: gmudId ? "GMUD salva." : "GMUD criada como rascunho." });
            navegandoAposSalvar.current = true;

            try {
                navigate(`/gmuds/${id}`, { state });
            } finally {
                navegandoAposSalvar.current = false;
            }
        } catch (error) {
            const apiError = error instanceof GmudApiError ? error : null;
            setErro(apiError?.message ?? "Não foi possível salvar a GMUD.");
            setRegras(apiError?.regras ?? []);
        } finally {
            setSalvando(false);
        }
    }

    if (!canWrite) {
        return <Navigate to={gmudId ? `/gmuds/${gmudId}` : lista} state={state} replace />;
    }

    if (!resultado) {
        return <div data-rw-theme={theme}><Carregando /></div>;
    }

    if (resultado.tipo === "erro") {
        return (
            <div className={styles.page} data-rw-theme={theme}>
                <ButtonLink to={gmudId ? `/gmuds/${gmudId}` : lista} state={state} variant="ghost">
                    <ArrowLeft size={15} aria-hidden="true" /> Voltar
                </ButtonLink>
                <Callout tone="danger" title={resultado.mensagem} role="alert">
                    <Button onClick={() => setRetry(value => value + 1)}>Tentar novamente</Button>
                </Callout>
            </div>
        );
    }

    if (gmud && !gmud.acoes.podeEditar) {
        return <Navigate to={`/gmuds/${gmud.id}`} state={state} replace />;
    }

    const voltarPara = gmud ? `/gmuds/${gmud.id}` : origem ? `/gmuds/${origem.id}` : lista;
    const editandoAprovada = gmud?.status === "Aprovada";
    const tipos = catalogo.tipos.filter(item => item.ativa || item.id === gmud?.tipo);
    const tipoSelecionado = tipos.find(item => item.id === form.tipo);
    const usuariosPorId = new Map(usuarios.map((usuario) => [usuario.id, usuario]));
    const opcoesUsuarios = usuarios.map((usuario) => (
        { value: usuario.id, label: usuario.nome }
    ));
    // Quem abre ou executa a GMUD não a valida (regra E02); a lista de validadores já os deixa de fora.
    const solicitanteId = gmud?.solicitante.id ?? user?.id;
    const executam = new Set([form.responsavelTecnicoId, ...form.executorIds]);
    const candidatosValidadores = usuarios.filter(
        (usuario) => usuario.gestor && usuario.id !== solicitanteId && !executam.has(usuario.id),
    );
    const duracoes = DURACOES.includes(Number(form.duracaoIndisponibilidadeMinutos)) || !form.duracaoIndisponibilidadeMinutos
        ? DURACOES
        : [Number(form.duracaoIndisponibilidadeMinutos), ...DURACOES];

    return (
        <div className={styles.page} data-rw-theme={theme} ref={setPortal}>
            <Dialog.Root
                open={blocker.state === "blocked"}
                onOpenChange={(aberto) => {
                    if (!aberto && blocker.state === "blocked") blocker.reset();
                }}
            >
                <Dialog.Portal container={portal}>
                    <Dialog.Backdrop className={styles.backdrop} />
                    <Dialog.Popup className={styles.dialog} initialFocus={continuarRef}>
                        <Dialog.Title>Descartar alterações?</Dialog.Title>
                        <Dialog.Description className={styles.dialogDescription}>
                            As alterações feitas nesta GMUD desde o último salvamento serão perdidas.
                        </Dialog.Description>
                        <div className={styles.dialogActions}>
                            <Dialog.Close render={<Button ref={continuarRef} />}>Continuar editando</Dialog.Close>
                            <Button type="button" variant="danger" onClick={() => blocker.proceed?.()}>
                                Descartar alterações
                            </Button>
                        </div>
                    </Dialog.Popup>
                </Dialog.Portal>
            </Dialog.Root>

            <ButtonLink to={voltarPara} state={state} variant="ghost">
                <ArrowLeft size={15} aria-hidden="true" /> {gmud || origem ? "Voltar à GMUD" : "Voltar às GMUDs"}
            </ButtonLink>

            <header className={styles.header}>
                <div>
                    <div className={styles.title}>
                        <h1>{gmud ? "Editar GMUD" : origem ? "GMUD de correção" : "Nova GMUD"}</h1>
                    </div>
                    <p className={styles.subtitle}>
                        {gmud?.codigo && <span className={styles.code}>{gmud.codigo} · </span>}
                        {editandoAprovada
                            ? "Revise os dados e o plano antes de reenviar para validação."
                            : "Salve o rascunho. Na página da GMUD, confira as pendências da próxima etapa."}
                    </p>
                </div>
            </header>

            {origem && (
                <div className={`${styles.alert} ${styles.alertInfo} ${styles.alertSpaced}`}>
                    <p>
                        Corrige a <Link to={`/gmuds/${origem.id}`} state={state}><strong>{origem.codigo ?? "GMUD"}</strong></Link> — {origem.titulo}.
                        Ambientes, protocolos, equipe responsável e comunicação foram copiados da original; revise e descreva o novo plano.
                    </p>
                </div>
            )}

            {editandoAprovada && (
                <div className={`${styles.alert} ${styles.alertInfo} ${styles.alertSpaced}`}>
                    <p>
                        Esta GMUD já está aprovada. Ao salvar, ela volta para validação e todos os validadores precisam dar o De acordo de novo.
                    </p>
                </div>
            )}

            <nav className={styles.sectionNav} aria-label="Seções do formulário">
                <a onClick={irParaSecao} href="#identificacao">Identificação</a>
                <a onClick={irParaSecao} href="#descricao">Descrição</a>
                <a onClick={irParaSecao} href="#impacto">Impacto</a>
                <a onClick={irParaSecao} href="#equipe">Equipe</a>
                <a onClick={irParaSecao} href="#risco">Risco</a>
                <a onClick={irParaSecao} href="#janela">Janela</a>
                <a onClick={irParaSecao} href="#execucao">Execução</a>
                <a onClick={irParaSecao} href="#comunicacao">Comunicação</a>
            </nav>
            {salvando && <p role="status">Salvando GMUD…</p>}
            <form className={styles.form} onSubmit={salvar} inert={salvando} noValidate>
                <Secao id="identificacao" titulo="Identificação">
                    <div className={styles.field}>
                        <label htmlFor="titulo">Título</label>
                        <Input
                            id="titulo"
                            ref={tituloRef}
                            value={form.titulo}
                            maxLength={TITULO_MAXIMO}
                            onChange={(event) => alterar("titulo", event.target.value)}
                            placeholder="Ex.: Troca do roteador de borda do POP Centro"
                            required
                        />
                        <span className={styles.fieldHint}>{form.titulo.length}/{TITULO_MAXIMO}</span>
                    </div>
                    <div className={styles.grid2}>
                        <div className={styles.field}>
                            <label htmlFor="tipo">Tipo</label>
                            <Select
                                id="tipo"
                                value={form.tipo}
                                disabled={editandoAprovada || tipos.length === 0}
                                placeholder={tipos.length ? "Selecione um tipo" : "Nenhum tipo ativo"}
                                onValueChange={(choice) => alterar("tipo", choice as TipoGmud)}
                                options={tipos.map(item => ({
                                    value: item.id,
                                    label: item.ativa ? item.nome : `${item.nome} (inativo)`,
                                }))} />
                            {tipoSelecionado?.descricao && <span className={styles.fieldHint}>{tipoSelecionado.descricao}</span>}
                        </div>
                        <div className={styles.field}>
                            <label htmlFor="prioridade">Prioridade</label>
                            <Select
                                id="prioridade"
                                value={form.prioridade}
                                onValueChange={(choice) => alterar("prioridade", choice as PrioridadeGmud)}
                                options={[
                                    ...opcoes(PRIORIDADE).map((opcao) => ({ value: opcao.value, label: opcao.label })),
                                ]} />
                        </div>
                    </div>
                    <ListaTextos
                        id="protocoloIxc"
                        rotulo="Protocolos IXC"
                        placeholder="Número do protocolo"
                        maxLength={PROTOCOLO_MAXIMO}
                        dica="Opcional. Inclua quantos protocolos forem necessários."
                        rotuloItem="protocolo"
                        valores={form.protocolosIxc}
                        onChange={(valores) => alterar("protocolosIxc", valores)}
                    />
                    <ListaTextos
                        id="documentacao"
                        rotulo="Documentação"
                        placeholder="https://"
                        maxLength={DOCUMENTACAO_MAXIMO}
                        dica="Opcional. Links da documentação da mudança; inclua quantos forem necessários."
                        rotuloItem="link"
                        validar={validarDocumentacao}
                        valores={form.documentacoes}
                        onChange={(valores) => alterar("documentacoes", valores)}
                    />
                </Secao>

                <Secao id="descricao" titulo="Descrição">
                    <div className={styles.field}>
                        <label htmlFor="oQueSeraFeito">O que será feito</label>
                        <Textarea id="oQueSeraFeito" rows={3} value={form.oQueSeraFeito} onChange={(event) => alterar("oQueSeraFeito", event.target.value)} />
                    </div>
                    <div className={styles.field}>
                        <label htmlFor="justificativa">Justificativa</label>
                        <Textarea id="justificativa" rows={3} value={form.justificativa} onChange={(event) => alterar("justificativa", event.target.value)} />
                    </div>
                    <fieldset className={styles.fieldset}>
                        <legend className={styles.fieldLabel}>Ambientes afetados</legend>
                        <div className={styles.checkGrid}>
                            {[...catalogo.ambientes.map(item => ({
                                ...item,
                                nome: gmud?.ambientesSelecionados.find(saved => saved.id === item.id)?.nome ?? item.nome,
                            })), ...(gmud?.ambientesSelecionados ?? [])
                                .filter(item => !catalogo.ambientes.some(option => option.id === item.id))
                                .map(item => ({ ...item, ativa: false }))]
                                .filter(item => item.ativa || form.ambienteIds.includes(item.id))
                                .map(item => (
                                    <label key={item.id} className={styles.check}>
                                        <input type="checkbox" checked={form.ambienteIds.includes(item.id)}
                                            onChange={event => alterar("ambienteIds", event.target.checked
                                                ? [...form.ambienteIds, item.id] : form.ambienteIds.filter(id => id !== item.id))} />
                                        {item.nome}{!item.ativa && " (inativo)"}
                                    </label>
                                ))}
                        </div>
                        <span className={styles.fieldHint}>Marque pelo menos um.</span>
                    </fieldset>
                </Secao>

                <Secao id="impacto" titulo="Impacto">
                    <fieldset className={styles.fieldset}>
                        <legend className={styles.fieldLabel}>Departamentos impactados</legend>
                        {catalogo.departamentos.length === 0 ? (
                            <span className={styles.fieldHint}>Nenhum departamento disponível.</span>
                        ) : (
                            <div className={styles.checkGrid}>
                                {catalogo.departamentos.map(item => (
                                    <label key={item.id} className={styles.check}>
                                        <input type="checkbox" checked={form.departamentoImpactadoIds.includes(item.id)}
                                            onChange={event => alterar("departamentoImpactadoIds", event.target.checked
                                                ? [...form.departamentoImpactadoIds, item.id]
                                                : form.departamentoImpactadoIds.filter(id => id !== item.id))} />
                                        {item.nome}
                                    </label>
                                ))}
                            </div>
                        )}
                    </fieldset>
                    <div className={styles.field}>
                        <label htmlFor="impactoOpcao">Opção de impacto</label>
                        <Select id="impactoOpcao" value={form.impactoOpcaoId} onValueChange={choice => {
                            const id = choice;
                            const opcao = catalogo.impactos.find(item => item.id === id);
                            alterar("impactoOpcaoId", id);
                            if (opcao) {
                                alterar("haveraIndisponibilidade", opcao.haveraIndisponibilidade);
                                alterar("impactaClientes", opcao.impactaClientes);
                            }
                        }}
                            options={[
                                { value: "", label: "Preenchimento manual" },
                                ...(form.impactoOpcaoId && !catalogo.impactos.some(item => item.id === form.impactoOpcaoId) ? [{ value: form.impactoOpcaoId, label: `${gmud?.impactoOpcaoNome} (inativa)` }] : []),
                                ...catalogo.impactos.map(item => ({ value: item.id, label: gmud?.impactoOpcaoId === item.id ? gmud.impactoOpcaoNome ?? item.nome : item.nome })),
                            ]} />
                    </div>
                    <div className={styles.grid2}>
                        <div className={styles.field}>
                            <label className={styles.check}>
                                <input
                                    type="checkbox"
                                    checked={form.haveraIndisponibilidade}
                                    onChange={event => {
                                        alterar("impactoOpcaoId", "");
                                        alterar("haveraIndisponibilidade", event.target.checked);
                                    }}
                                />
                                Haverá indisponibilidade
                            </label>
                            {form.haveraIndisponibilidade && (
                                <>
                                    <label htmlFor="duracao">Duração estimada</label>
                                    <Select
                                        id="duracao"
                                        value={form.duracaoIndisponibilidadeMinutos}
                                        onValueChange={(choice) => alterar("duracaoIndisponibilidadeMinutos", choice)}
                                        options={[
                                            { value: "", label: "Selecione" },
                                            ...duracoes.map((minutos) => ({ value: minutos, label: formatarDuracao(minutos) })),
                                        ]} />
                                    <span className={styles.fieldHint}>Em horas, em blocos de 30 minutos.</span>
                                </>
                            )}
                        </div>
                        <div className={styles.field}>
                            <label className={styles.check}>
                                <input
                                    type="checkbox"
                                    checked={form.impactaClientes}
                                    onChange={event => {
                                        alterar("impactoOpcaoId", "");
                                        alterar("impactaClientes", event.target.checked);
                                    }}
                                />
                                Pode impactar clientes
                            </label>
                            {form.impactaClientes && (
                                <>
                                    <label htmlFor="clientes">Quantidade estimada de clientes</label>
                                    <Input
                                        id="clientes"
                                        type="number"
                                        min={1}
                                        inputMode="numeric"
                                        value={form.quantidadeClientes}
                                        onChange={(event) => alterar("quantidadeClientes", event.target.value)}
                                    />
                                    <label htmlFor="observacaoClientes">Observação</label>
                                    <Textarea
                                        id="observacaoClientes"
                                        rows={2}
                                        value={form.observacaoClientes}
                                        onChange={(event) => alterar("observacaoClientes", event.target.value)}
                                        placeholder="Ex.: clientes corporativos do POP Centro"
                                    />
                                </>
                            )}
                        </div>
                    </div>
                </Secao>

                <Secao id="equipe"
                    titulo="Equipe responsável"
                    dica="O responsável técnico e os executores operam a execução do serviço. Os validadores confirmam se estão de acordo antes da execução e comentam a execução depois de realizada a mudança."
                >
                    <div className={`${styles.field} ${styles.narrow}`}>
                        <label htmlFor="responsavel">Responsável técnico</label>
                        <Combobox id="responsavel" value={form.responsavelTecnicoId} placeholder="Busque pelo nome"
                            onValueChange={choice => alterar("responsavelTecnicoId", choice)}
                            options={opcoesUsuarios} />
                    </div>
                    <div className={styles.grid2}>
                        <SeletorUsuarios
                            id="executores"
                            rotulo="Executores"
                            dica="Todos os envolvidos diretamente na manutenção. Opcional."
                            usuarios={usuarios.filter((usuario) => usuario.id !== form.responsavelTecnicoId)}
                            valores={form.executorIds}
                            onChange={(valores) => alterar("executorIds", valores)}
                        />
                        <SeletorUsuarios
                            id="validadores"
                            rotulo="Validadores"
                            dica="Pelo menos um Editor ou Admin. Não podem ser o solicitante, o responsável técnico nem um executor."
                            usuarios={candidatosValidadores}
                            valores={form.validadorIds}
                            onChange={(valores) => alterar("validadorIds", valores)}
                        />
                    </div>
                    <SeletorUsuarios
                        id="gestoresEnvolvidos"
                        rotulo="Gestores envolvidos (nível Gestor)"
                        dica="Opcional. São identificados para acompanhamento e ciência; a participação não concede autorização para validar, aprovar ou executar."
                        usuarios={usuarios.filter((usuario) => usuario.nivelGestor)}
                        valores={form.gestorIds}
                        onChange={(valores) => alterar("gestorIds", valores)}
                    />
                    <div className={styles.field}>
                        <label htmlFor="recursosNecessarios">Recursos necessários para implementação</label>
                        <Textarea
                            id="recursosNecessarios"
                            rows={3}
                            value={form.recursosNecessarios}
                            onChange={(event) => alterar("recursosNecessarios", event.target.value)}
                            placeholder="Material necessário: equipamentos, peças, ferramentas, acessos"
                        />
                    </div>
                </Secao>

                <Secao id="risco" titulo="Risco">
                    <div className={`${styles.field} ${styles.narrow}`}>
                        <label htmlFor="risco">Nível de risco</label>
                        <Select id="risco" value={form.risco} onValueChange={(choice) => alterar("risco", choice as NivelRisco)}
                            options={[
                                ...opcoes(RISCO).map((opcao) => ({ value: opcao.value, label: opcao.label })),
                            ]} />
                    </div>
                    <div className={styles.grid2}>
                        <div className={styles.field}>
                            <label htmlFor="riscoExecucao">Risco da execução da mudança</label>
                            <Textarea
                                id="riscoExecucao"
                                rows={3}
                                value={form.riscoExecucao}
                                onChange={(event) => alterar("riscoExecucao", event.target.value)}
                                placeholder="O que pode dar errado durante a mudança"
                            />
                        </div>
                        <div className={styles.field}>
                            <label htmlFor="riscoNaoImplementacao">Risco da não implementação</label>
                            <Textarea
                                id="riscoNaoImplementacao"
                                rows={3}
                                value={form.riscoNaoImplementacao}
                                onChange={(event) => alterar("riscoNaoImplementacao", event.target.value)}
                                placeholder="O que pode acontecer se a mudança não for feita"
                            />
                        </div>
                    </div>
                </Secao>

                <Secao id="janela" titulo="Janela" dica="Horários no seu fuso. O deadline é o limite para tudo estar de volta ao normal.">
                    <div className={styles.dateFields}>
                        <div className={styles.field}>
                            <label htmlFor="inicio">Início previsto</label>
                            <DateTimePicker id="inicio" label="Início previsto" value={form.inicioPrevisto}
                                onChange={(value) => alterar("inicioPrevisto", value)} disabled={salvando} />
                        </div>
                        <div className={styles.field}>
                            <label htmlFor="fim">Fim previsto</label>
                            <DateTimePicker id="fim" label="Fim previsto" value={form.fimPrevisto}
                                onChange={(value) => alterar("fimPrevisto", value)} disabled={salvando} />
                        </div>
                        <div className={styles.field}>
                            <label htmlFor="deadline">Deadline</label>
                            <DateTimePicker id="deadline" label="Deadline" value={form.deadline}
                                onChange={(value) => alterar("deadline", value)} disabled={salvando} />
                        </div>
                        <div className={styles.field}>
                            <label htmlFor="dataAlternativa">Data alternativa (backup)</label>
                            <DateTimePicker id="dataAlternativa" label="Data alternativa (backup)" value={form.dataAlternativa}
                                onChange={(value) => alterar("dataAlternativa", value)} disabled={salvando} />
                            <span className={styles.fieldHint}>Já agendada e comunicada, caso a mudança não ocorra no início previsto. Opcional.</span>
                        </div>
                    </div>

                    <label className={styles.check}>
                        <input type="checkbox" checked={form.precisaBackup} onChange={(event) => alterar("precisaBackup", event.target.checked)} />
                        Precisa de backup de dados antes da mudança
                    </label>

                    {form.precisaBackup && (
                        <div className={styles.grid2}>
                            <div className={styles.field}>
                                <label htmlFor="backupResponsavel">Responsável pelo backup de dados</label>
                                <Input id="backupResponsavel" value={form.backupResponsavel} onChange={(event) => alterar("backupResponsavel", event.target.value)} />
                            </div>
                            <div className={styles.field}>
                                <label htmlFor="backupEm">Backup de dados em</label>
                                <DateTimePicker id="backupEm" label="Backup de dados em" value={form.backupEm}
                                    onChange={(value) => alterar("backupEm", value)} disabled={salvando} />
                            </div>
                        </div>
                    )}
                </Secao>

                <Secao id="execucao" titulo="Plano de execução" dica="Passos na ordem em que serão executados.">
                    <Passos itens={form.passosExecucao} usuarios={usuarios} onChange={(passos) => alterar("passosExecucao", passos)} />
                </Secao>

                <Secao id="comunicacao" titulo="Comunicação" dica="Quem precisa ser avisado e quando. Se a mudança pode impactar clientes, inclua pelo menos uma comunicação.">
                    <BuscaUsuarioAvisado
                        usuarios={usuarios}
                        jaIncluidos={form.comunicacoes.map((comunicacao) => comunicacao.usuarioId).filter(Boolean)}
                        onEscolher={(usuario) =>
                            alterar("comunicacoes", [
                                ...form.comunicacoes,
                                { chave: novaChave(), usuarioId: usuario.id, parte: usuario.nome, contato: usuario.email, canal: "Email", momento: "" },
                            ])
                        }
                    />
                    <ListaRepetivel
                        itens={form.comunicacoes}
                        rotulo="comunicação"
                        vazio="Nenhuma comunicação incluída."
                        onChange={(comunicacoes) => alterar("comunicacoes", comunicacoes)}
                        criar={(): ComunicacaoForm => ({ chave: novaChave(), usuarioId: "", parte: "", contato: "", canal: "", momento: "" })}
                        renderizar={(comunicacao, alterarComunicacao) => {
                            const avisado = comunicacao.usuarioId ? usuariosPorId.get(comunicacao.usuarioId) : undefined;
                            const semTelefone = avisado && !avisado.telefone && (comunicacao.canal === "Telefone" || comunicacao.canal === "WhatsApp");

                            return (
                                <div className={styles.grid4}>
                                    <div className={styles.field}>
                                        <label htmlFor={`${comunicacao.chave}-parte`}>Parte</label>
                                        <Input
                                            id={`${comunicacao.chave}-parte`}
                                            value={comunicacao.parte}
                                            readOnly={Boolean(comunicacao.usuarioId)}
                                            onChange={(event) => alterarComunicacao({ parte: event.target.value })}
                                            placeholder="Ex.: Clientes, Diretoria"
                                        />
                                        {comunicacao.usuarioId && <span className={styles.fieldHint}>Usuário da wiki</span>}
                                    </div>
                                    <div className={styles.field}>
                                        <label htmlFor={`${comunicacao.chave}-contato`}>Contato</label>
                                        <Input
                                            id={`${comunicacao.chave}-contato`}
                                            value={comunicacao.contato}
                                            onChange={(event) => alterarComunicacao({ contato: event.target.value })}
                                        />
                                        {semTelefone && <span className={styles.fieldHint}>Sem telefone no cadastro.</span>}
                                    </div>
                                    <div className={styles.field}>
                                        <label htmlFor={`${comunicacao.chave}-canal`}>Canal</label>
                                        <Select
                                            id={`${comunicacao.chave}-canal`}
                                            value={comunicacao.canal}
                                            onValueChange={(choice) => {
                                                const canal = choice as CanalComunicacao | "";
                                                const contato = contatoDoUsuario(avisado, canal);
                                                alterarComunicacao(contato === undefined ? { canal } : { canal, contato });
                                            }}
                                            options={[
                                                { value: "", label: "Selecione" },
                                                ...opcoes(CANAL).map((opcao) => ({ value: opcao.value, label: opcao.label })),
                                            ]} />
                                    </div>
                                    <div className={styles.field}>
                                        <label htmlFor={`${comunicacao.chave}-momento`}>Momento</label>
                                        <Select
                                            id={`${comunicacao.chave}-momento`}
                                            value={comunicacao.momento}
                                            onValueChange={(choice) => alterarComunicacao({ momento: choice as MomentoComunicacao | "" })}
                                            options={[
                                                { value: "", label: "Selecione" },
                                                ...opcoes(MOMENTO).map((opcao) => ({ value: opcao.value, label: opcao.label })),
                                            ]} />
                                    </div>
                                </div>
                            );
                        }}
                    />
                </Secao>

                {(erro || regras.length > 0) && (
                    <Callout tone="danger" role="alert" title={erro || "Revise as pendências antes de salvar."}>
                        {regras.length > 0 && <RegrasLista regras={regras.filter((regra) => regra.situacao !== "Ok")} />}
                    </Callout>
                )}

                <div className={styles.formFooter}>
                    <p>{alterado ? "Alterações não salvas." : "Nenhuma alteração pendente."}</p>
                    <ButtonLink to={voltarPara} state={state}>Cancelar</ButtonLink>
                    <Button type="submit" variant="primary" disabled={salvando}>
                        {salvando ? "Salvando…" : editandoAprovada ? "Salvar e reenviar para validação" : gmud ? "Salvar alterações" : "Salvar rascunho"}
                    </Button>
                </div>
            </form>
        </div>
    );
}
