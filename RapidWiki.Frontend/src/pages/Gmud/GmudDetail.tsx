import { DateTimePicker } from "@/components/DateTimePicker/DateTimePicker";
import { Dialog } from "@base-ui/react/dialog";
import clsx from "clsx";
import {
    AlertCircle,
    ArrowLeft,
    CheckCircle2,
    ClipboardCheck,
    GitBranchPlus,
    MessageSquare,
    Pencil,
    Play,
    Send,
    ThumbsDown,
    ThumbsUp,
    Trash2,
} from "lucide-react";
import { useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import { Link, useNavigate, useParams } from "react-router";

import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";
import {
    ACAO,
    CANAL,
    formatarDataHora,
    formatarDuracao,
    MOMENTO,
    opcoes,
    PAPEL,
    paraInputLocal,
    deInputLocal,
    PRIORIDADE,
    RESULTADO,
    RISCO,
    STATUS_AVALIACAO,
    STATUS_PASSO,
    STATUS_VALIDACAO,
    TIPO_OCORRENCIA,
} from "@/lib/gmud";
import { getDepartments, getDepartmentsForProcedure } from "@/services/departmentService";
import {
    aprovarEmergencialGmud,
    cancelarGmud,
    deleteGmud,
    encerrarExecucaoGmud,
    enviarGmud,
    getGmud,
    GmudApiError,
    iniciarExecucaoGmud,
    registrarAvaliacaoGmud,
    registrarComunicacaoGmud,
    registrarOcorrenciaGmud,
    registrarPassoGmud,
    registrarValidacaoGmud,
} from "@/services/gmudService";
import type {
    DepartamentoResumo,
    GmudDetalhe,
    GmudPasso,
    GmudRegra,
    ResultadoGmud,
    StatusAvaliacao,
    StatusPassoGmud,
    StatusValidacao,
    TipoOcorrencia,
} from "@/types/Gmud";

import styles from "./Gmud.module.css";
import { GmudPdfButton } from "./GmudPdfButton";
import { Carregando, GmudBadges, RegrasLista, StatusBadge } from "./GmudParts";

type Dialogo =
    | { tipo: "aprovar" | "cancelar" | "excluir" | "iniciar" | "encerrar" | "ocorrencia" }
    | { tipo: "validacao"; status: StatusValidacao }
    | { tipo: "avaliacao"; status: StatusAvaliacao };

interface Falha {
    mensagem: string;
    regras: GmudRegra[];
}

const TOM_VALIDACAO: Record<StatusValidacao, string | undefined> = {
    Pendente: styles.toneWarning,
    DeAcordo: styles.toneSuccess,
    NaoDeAcordo: styles.toneDanger,
};

const TOM_AVALIACAO: Record<StatusAvaliacao, string | undefined> = {
    Pendente: styles.toneWarning,
    SemRessalvas: styles.toneSuccess,
    ComRessalvas: styles.toneWarning,
};

const TOM_PASSO: Record<StatusPassoGmud, string | undefined> = {
    Pendente: undefined,
    Feito: styles.toneSuccess,
    Pulado: styles.toneWarning,
    Falhou: styles.toneDanger,
};

function paraFalha(error: unknown, fallback: string): Falha {
    return error instanceof GmudApiError
        ? { mensagem: error.message, regras: error.regras }
        : { mensagem: fallback, regras: [] };
}

function Item({ rotulo, children }: { rotulo: string; children: ReactNode }) {
    return (
        <div>
            <dt>{rotulo}</dt>
            <dd>{children}</dd>
        </div>
    );
}

function Texto({ titulo, valor }: { titulo: string; valor: string }) {
    if (!valor.trim()) {
        return null;
    }

    return (
        <div className={styles.textBlock}>
            <h3>{titulo}</h3>
            <p>{valor}</p>
        </div>
    );
}

function Secao({ titulo, acoes, children }: { titulo: string; acoes?: ReactNode; children: ReactNode }) {
    return (
        <section className={styles.section}>
            <div className={styles.sectionHeader}>
                <h2>{titulo}</h2>
                {acoes}
            </div>
            {children}
        </section>
    );
}

function Registro({ usuario, data }: { usuario: { nome: string } | null; data: string | null }) {
    if (!usuario || !data) {
        return null;
    }

    return <div className={styles.muted}>{usuario.nome} · {formatarDataHora(data)}</div>;
}

function TabelaPassos({ passos, podeRegistrar, ocupado, onRegistrar }: {
    passos: GmudPasso[];
    podeRegistrar: boolean;
    ocupado: boolean;
    onRegistrar: (passo: GmudPasso, status: StatusPassoGmud) => void;
}) {
    if (passos.length === 0) {
        return <p className={styles.sectionHint}>Nenhum passo.</p>;
    }

    return (
        <div className={styles.tableWrapper}>
            <table className={styles.table}>
                <thead>
                    <tr>
                        <th>#</th>
                        <th>Passo</th>
                        <th>Responsável</th>
                        <th>Status</th>
                    </tr>
                </thead>
                <tbody>
                    {passos.map((passo) => (
                        <tr key={passo.id}>
                            <td className={styles.muted}>{passo.ordem}</td>
                            <td className={styles.preWrap}>{passo.descricao}</td>
                            <td>
                                {passo.responsavel}
                                {passo.responsavelUsuario && (
                                    <div className={styles.muted}>Conta da wiki: {passo.responsavelUsuario.nome}</div>
                                )}
                            </td>
                            <td>
                                {podeRegistrar ? (
                                    <select
                                        value={passo.status}
                                        disabled={ocupado}
                                        onChange={(event) => onRegistrar(passo, event.target.value as StatusPassoGmud)}
                                        aria-label={`Status do passo ${passo.ordem}`}
                                    >
                                        {opcoes(STATUS_PASSO).map((opcao) => (
                                            <option key={opcao.value} value={opcao.value}>{opcao.label}</option>
                                        ))}
                                    </select>
                                ) : (
                                    <span className={clsx(styles.badge, TOM_PASSO[passo.status])}>{STATUS_PASSO[passo.status]}</span>
                                )}
                                <Registro usuario={passo.executadoPor} data={passo.executadoEm} />
                            </td>
                        </tr>
                    ))}
                </tbody>
            </table>
        </div>
    );
}

export function GmudDetail() {
    const { gmudId = "" } = useParams();
    const navigate = useNavigate();
    const notify = useToast();
    const { can, hasRole } = useAuth();
    const canWrite = can("departamentos.listar-para-procedimento") && (hasRole("Admin") || hasRole("Editor"));

    const [estado, setEstado] = useState<{ id: string; gmud?: GmudDetalhe; erro?: string }>();
    const [falha, setFalha] = useState<Falha | null>(null);
    const [ocupado, setOcupado] = useState(false);
    const [dialogo, setDialogo] = useState<Dialogo | null>(null);
    const [erroDialogo, setErroDialogo] = useState<Falha | null>(null);
    const [texto, setTexto] = useState("");
    const [fimReal, setFimReal] = useState("");
    const [fimRealSugerido, setFimRealSugerido] = useState("");
    const [resultado, setResultado] = useState<ResultadoGmud>("Sucesso");
    const [tipoOcorrencia, setTipoOcorrencia] = useState<TipoOcorrencia>("Problema");
    const [departamentoOcorrencia, setDepartamentoOcorrencia] = useState("");
    const [departamentos, setDepartamentos] = useState<DepartamentoResumo[] | null>(null);
    const pedido = useRef(0);

    // Só a resposta do pedido mais recente atualiza a tela.
    const buscar = useCallback(() => {
        const atual = ++pedido.current;

        return getGmud(gmudId).then(
            (gmud) => {
                if (atual === pedido.current) {
                    setEstado({ id: gmudId, gmud });
                }
            },
            (error: unknown) => {
                if (atual === pedido.current) {
                    setEstado({ id: gmudId, erro: error instanceof Error ? error.message : "Não foi possível carregar a GMUD." });
                }
            },
        );
    }, [gmudId]);

    useEffect(() => {
        buscar();
    }, [buscar]);

    const gmud = estado?.id === gmudId ? estado.gmud : undefined;

    function abrir(novo: Dialogo) {
        setDialogo(novo);
        setErroDialogo(null);
        setTexto("");
        const agora = paraInputLocal(new Date().toISOString());
        setFimReal(agora);
        setFimRealSugerido(agora);
        setResultado("Sucesso");
        setTipoOcorrencia("Problema");
        setDepartamentoOcorrencia("");

        if (novo.tipo === "ocorrencia" && departamentos === null) {
            const carregar = canWrite ? getDepartmentsForProcedure : getDepartments;
            carregar()
                .then((lista) => setDepartamentos(lista.map((departamento) => ({ id: departamento.id, nome: departamento.name }))))
                .catch(() => setDepartamentos([]));
        }
    }

    /** Executa uma ação direta (sem diálogo) e recarrega a GMUD. */
    async function executar(acao: () => Promise<void>, sucesso: string, fallback: string) {
        setOcupado(true);
        setFalha(null);

        try {
            await acao();
            await buscar();
            notify({ type: "success", message: sucesso });
        } catch (error) {
            const detalhe = paraFalha(error, fallback);

            if (detalhe.regras.length > 0) {
                setFalha(detalhe);
            } else {
                notify({ type: "error", message: detalhe.mensagem });
            }
        } finally {
            setOcupado(false);
        }
    }

    async function confirmarDialogo() {
        if (!gmud || !dialogo) {
            return;
        }

        const id = gmud.id;
        let acao: () => Promise<void>;
        let sucesso: string;

        switch (dialogo.tipo) {
            case "aprovar":
                acao = () => aprovarEmergencialGmud(id, texto);
                sucesso = "Aprovação registrada.";
                break;
            case "cancelar":
                acao = () => cancelarGmud(id, texto);
                sucesso = "GMUD cancelada.";
                break;
            case "iniciar":
                acao = () => iniciarExecucaoGmud(id);
                sucesso = "Execução iniciada.";
                break;
            case "encerrar": {
                // Sem alteração no campo, vale o instante exato: o input corta os segundos e poderia ficar antes do início real.
                const fim = fimReal === fimRealSugerido ? new Date().toISOString() : deInputLocal(fimReal);

                if (!fim) {
                    setErroDialogo({ mensagem: "Informe o fim real.", regras: [] });
                    return;
                }

                acao = () => encerrarExecucaoGmud(id, fim, resultado, texto);
                sucesso = "Execução encerrada. Os validadores agora comentam a execução.";
                break;
            }
            case "ocorrencia":
                acao = () => registrarOcorrenciaGmud(id, tipoOcorrencia, texto, departamentoOcorrencia || null);
                sucesso = "Ocorrência registrada.";
                break;
            case "validacao": {
                const { status } = dialogo;
                acao = () => registrarValidacaoGmud(id, status, texto);
                sucesso = "Posição registrada.";
                break;
            }
            case "avaliacao": {
                const { status } = dialogo;
                acao = () => registrarAvaliacaoGmud(id, status, texto);
                sucesso = "Comentário registrado.";
                break;
            }
            case "excluir":
                acao = () => deleteGmud(id);
                sucesso = "Rascunho excluído.";
                break;
        }

        setOcupado(true);
        setErroDialogo(null);

        try {
            await acao();
            notify({ type: "success", message: sucesso });
            setDialogo(null);

            if (dialogo.tipo === "excluir") {
                navigate("/gmuds", { replace: true });
                return;
            }

            setFalha(null);
            await buscar();
        } catch (error) {
            setErroDialogo(paraFalha(error, "Não foi possível concluir a ação."));
        } finally {
            setOcupado(false);
        }
    }

    if (!estado || estado.id !== gmudId) {
        return <Carregando />;
    }

    if (!gmud) {
        return (
            <div className={styles.page}>
                <Link to="/gmuds" className={styles.back}>
                    <ArrowLeft size={15} aria-hidden="true" /> GMUDs
                </Link>
                <div className={styles.empty}>
                    <AlertCircle size={22} aria-hidden="true" />
                    <p>{estado.erro}</p>
                    <button type="button" className={styles.button} onClick={() => void buscar()}>Tentar novamente</button>
                </div>
            </div>
        );
    }

    const { acoes } = gmud;
    const regrasVisiveis =
        gmud.status === "Rascunho" ? { titulo: "Pendências para o envio", regras: gmud.regrasEnvio }
            : gmud.status === "EmValidacao" ? { titulo: "Validação", regras: gmud.regrasValidacao }
                // F01 trata dos campos do diálogo de encerramento; antes dele, só confunde.
                : gmud.status === "EmExecucao" ? { titulo: "Condições para encerrar a execução", regras: gmud.regrasEncerramento.filter((regra) => regra.codigo !== "F01") }
                    : gmud.status === "ValidacaoExecucao" ? { titulo: "Condições para a conclusão", regras: gmud.regrasConclusao }
                        : null;
    const mostrarAvaliacao = gmud.status === "ValidacaoExecucao" || gmud.status === "Concluida";
    // Quem ainda falta responder, para o solicitante cobrar fora da wiki.
    const aguardando = gmud.status === "EmValidacao"
        ? gmud.validadores.filter((validador) => validador.statusValidacao !== "DeAcordo")
        : gmud.status === "ValidacaoExecucao"
            ? gmud.validadores.filter((validador) => validador.statusAvaliacao === "Pendente")
            : [];
    const pendenciasEnvio = gmud.regrasEnvio.filter((regra) => regra.situacao === "Erro").length;
    const prazoAberto = acoes.podeRegistrarOcorrencia;
    const opcoesDepartamento = departamentos ?? [];

    const textoObrigatorio =
        dialogo?.tipo === "cancelar"
        || dialogo?.tipo === "ocorrencia"
        || dialogo?.tipo === "avaliacao"
        || (dialogo?.tipo === "validacao" && dialogo.status === "NaoDeAcordo")
        || (dialogo?.tipo === "encerrar" && resultado !== "Sucesso");

    const configuracaoDialogo = dialogo && {
        aprovar: {
            titulo: "Aprovar GMUD emergencial",
            descricao: "Registra a aprovação posterior desta GMUD emergencial como gerente. A GMUD conclui quando todos os validadores também tiverem comentado a execução.",
            confirmar: "Aprovar",
            rotuloTexto: "Parecer (opcional)",
        },
        cancelar: {
            titulo: "Cancelar GMUD",
            descricao: "A GMUD é encerrada sem execução e fica no histórico.",
            confirmar: "Cancelar GMUD",
            rotuloTexto: "Motivo do cancelamento",
        },
        excluir: {
            titulo: "Excluir rascunho",
            descricao: "O rascunho nunca foi enviado e será excluído definitivamente.",
            confirmar: "Excluir",
            rotuloTexto: null,
        },
        iniciar: {
            titulo: "Iniciar execução",
            descricao: gmud.tipo === "Emergencial"
                ? "A GMUD emergencial recebe o código e começa agora. Os validadores comentam a execução depois e um gerente aprova."
                : "Registra o início real da execução agora.",
            confirmar: "Iniciar execução",
            rotuloTexto: null,
        },
        encerrar: {
            titulo: "Encerrar execução",
            descricao: "Registre como a mudança terminou. Em seguida, cada validador comenta a execução; com o último comentário, a GMUD é concluída.",
            confirmar: "Encerrar execução",
            rotuloTexto: resultado === "Sucesso" ? "Observações e lições aprendidas (opcional)" : "Observações e lições aprendidas",
        },
        ocorrencia: {
            titulo: "Registrar ocorrência",
            descricao: "Relate um problema ou impacto percebido depois da conclusão. A ocorrência não pode ser editada depois.",
            confirmar: "Registrar",
            rotuloTexto: "Descrição",
        },
        validacao: {
            titulo: dialogo.tipo === "validacao" && dialogo.status === "NaoDeAcordo" ? "Não de acordo" : "De acordo",
            descricao: dialogo.tipo === "validacao" && dialogo.status === "NaoDeAcordo"
                ? "A GMUD volta para rascunho com o motivo no histórico, e todos os validadores precisarão validar de novo depois do ajuste."
                : "Confirma que você concorda com o plano e a janela desta GMUD. Quando todos os validadores estiverem de acordo, a GMUD fica aprovada.",
            confirmar: "Registrar",
            rotuloTexto: dialogo.tipo === "validacao" && dialogo.status === "NaoDeAcordo" ? "Motivo" : "Observação (opcional)",
        },
        avaliacao: {
            titulo: dialogo.tipo === "avaliacao" && dialogo.status === "ComRessalvas" ? "Execução com ressalvas" : "Execução sem ressalvas",
            descricao: "Comente como foi a execução. Quando todos os validadores comentarem, a GMUD é concluída.",
            confirmar: "Registrar",
            rotuloTexto: "Comentário sobre a execução",
        },
    }[dialogo.tipo];

    return (
        <div className={styles.page}>
            <Link to="/gmuds" className={styles.back}>
                <ArrowLeft size={15} aria-hidden="true" /> GMUDs
            </Link>

            <header className={styles.header}>
                <div>
                    <span className={styles.code}>{gmud.codigo ?? "Sem código (rascunho nunca enviado)"}</span>
                    <div className={styles.title}>
                        <h1>{gmud.titulo || "Sem título"}</h1>
                    </div>
                    <div className={styles.metadata}>
                        <GmudBadges
                            status={gmud.status}
                            tipo={gmud.tipo}
                            prioridade={gmud.prioridade}
                            risco={gmud.risco}
                            aprovacaoPendente={gmud.aprovacaoPendente}
                        />
                        <span>Solicitada por {gmud.solicitante.nome} em {formatarDataHora(gmud.criadoEm)}</span>
                    </div>
                </div>
            </header>

            <div className={`${styles.actions} ${styles.actionsBar}`}>
                <GmudPdfButton key={gmud.id} id={gmud.id} />
                {acoes.podeEditar && (
                    <Link to={`/gmuds/${gmud.id}/editar`} className={styles.button}>
                        <Pencil size={14} aria-hidden="true" /> Editar
                    </Link>
                )}
                {acoes.podeEnviar && (
                    <button
                        type="button"
                        className={styles.primaryButton}
                        disabled={ocupado}
                        onClick={() => void executar(() => enviarGmud(gmud.id), "GMUD enviada para validação.", "Não foi possível enviar a GMUD.")}
                    >
                        <Send size={14} aria-hidden="true" /> Enviar para validação
                    </button>
                )}
                {acoes.podeValidar && (
                    <>
                        <button type="button" className={styles.primaryButton} disabled={ocupado} onClick={() => abrir({ tipo: "validacao", status: "DeAcordo" })}>
                            <ThumbsUp size={14} aria-hidden="true" /> De acordo
                        </button>
                        <button type="button" className={styles.dangerButton} disabled={ocupado} onClick={() => abrir({ tipo: "validacao", status: "NaoDeAcordo" })}>
                            <ThumbsDown size={14} aria-hidden="true" /> Não de acordo
                        </button>
                    </>
                )}
                {acoes.podeAvaliar && (
                    <>
                        <button type="button" className={styles.primaryButton} disabled={ocupado} onClick={() => abrir({ tipo: "avaliacao", status: "SemRessalvas" })}>
                            <MessageSquare size={14} aria-hidden="true" /> Execução sem ressalvas
                        </button>
                        <button type="button" className={styles.button} disabled={ocupado} onClick={() => abrir({ tipo: "avaliacao", status: "ComRessalvas" })}>
                            <MessageSquare size={14} aria-hidden="true" /> Execução com ressalvas
                        </button>
                    </>
                )}
                {acoes.podeAprovarEmergencial && (
                    <button type="button" className={styles.primaryButton} disabled={ocupado} onClick={() => abrir({ tipo: "aprovar" })}>
                        <CheckCircle2 size={14} aria-hidden="true" /> Aprovar como gerente
                    </button>
                )}
                {acoes.podeIniciarExecucao && (
                    <button type="button" className={styles.primaryButton} disabled={ocupado} onClick={() => abrir({ tipo: "iniciar" })}>
                        <Play size={14} aria-hidden="true" /> Iniciar execução
                    </button>
                )}
                {acoes.podeEncerrarExecucao && (
                    <button type="button" className={styles.primaryButton} disabled={ocupado} onClick={() => abrir({ tipo: "encerrar" })}>
                        <ClipboardCheck size={14} aria-hidden="true" /> Encerrar execução
                    </button>
                )}
                {acoes.podeCriarCorrecao && (
                    <Link to={`/gmuds/nova?origem=${gmud.id}`} className={styles.button}>
                        <GitBranchPlus size={14} aria-hidden="true" /> Nova GMUD de correção
                    </Link>
                )}
                {acoes.podeCancelar && (
                    <button type="button" className={styles.dangerButton} disabled={ocupado} onClick={() => abrir({ tipo: "cancelar" })}>
                        Cancelar GMUD
                    </button>
                )}
                {acoes.podeExcluir && (
                    <button type="button" className={styles.dangerButton} disabled={ocupado} onClick={() => abrir({ tipo: "excluir" })}>
                        <Trash2 size={14} aria-hidden="true" /> Excluir rascunho
                    </button>
                )}
            </div>

            <div className={styles.layout}>
                {falha && (
                    <div className={`${styles.alert} ${styles.alertDanger}`} role="alert">
                        <p>{falha.mensagem}</p>
                        <RegrasLista regras={falha.regras.filter((regra) => regra.situacao !== "Ok")} />
                    </div>
                )}

                {gmud.gmudOrigem && (
                    <div className={`${styles.alert} ${styles.alertInfo}`}>
                        <p>
                            GMUD de correção da{" "}
                            <Link to={`/gmuds/${gmud.gmudOrigem.id}`}><strong>{gmud.gmudOrigem.codigo ?? "GMUD original"}</strong></Link>
                            {" "}— {gmud.gmudOrigem.titulo}.
                        </p>
                    </div>
                )}

                {gmud.aprovacaoPendente && (
                    <div className={`${styles.alert} ${styles.alertInfo}`}>
                        <p>
                            GMUD emergencial executada sem validação prévia. Um gerente registra a aprovação posterior; a GMUD só
                            conclui depois dela e dos comentários dos validadores sobre a execução.
                        </p>
                    </div>
                )}

                {regrasVisiveis && regrasVisiveis.regras.length > 0 && (
                    <Secao titulo={regrasVisiveis.titulo}>
                        {gmud.status === "Rascunho" && (
                            <p className={styles.sectionHint}>
                                {pendenciasEnvio === 0
                                    ? gmud.tipo === "Emergencial"
                                        ? "Tudo preenchido. O responsável técnico ou um executor pode iniciar a execução."
                                        : "Tudo preenchido. A GMUD pode ser enviada para validação."
                                    : `${pendenciasEnvio} pendência${pendenciasEnvio !== 1 ? "s" : ""} impede${pendenciasEnvio !== 1 ? "m" : ""} o envio.`}
                            </p>
                        )}
                        {gmud.status === "EmValidacao" && (
                            <p className={styles.sectionHint}>
                                Cada validador apontado dá o De acordo. Com todos de acordo, a GMUD fica aprovada.
                            </p>
                        )}
                        {gmud.status === "EmExecucao" && (
                            <p className={styles.sectionHint}>
                                Fim real, resultado e observações são informados ao encerrar a execução.
                            </p>
                        )}
                        <RegrasLista regras={regrasVisiveis.regras} />
                    </Secao>
                )}

                <Secao titulo="Validadores">
                    {aguardando.length > 0 && (
                        <div className={`${styles.alert} ${styles.alertInfo}`}>
                            <p>
                                <strong>
                                    {gmud.status === "EmValidacao" ? "Aguardando o De acordo de: " : "Aguardando o comentário da execução de: "}
                                </strong>
                                {aguardando.map((validador) => validador.usuario.nome).join(", ")}.
                            </p>
                        </div>
                    )}

                    {gmud.validadores.length === 0 ? (
                        <p className={styles.sectionHint}>Nenhum validador apontado.</p>
                    ) : (
                        <div className={`${styles.tableWrapper} ${styles.spacedTop}`}>
                            <table className={styles.table}>
                                <thead>
                                    <tr>
                                        <th>Validador</th>
                                        {gmud.tipo === "Normal" && <th>Validação do plano</th>}
                                        {mostrarAvaliacao && <th>Comentário da execução</th>}
                                    </tr>
                                </thead>
                                <tbody>
                                    {gmud.validadores.map((validador) => (
                                        <tr key={validador.id}>
                                            <td>{validador.usuario.nome}</td>
                                            {gmud.tipo === "Normal" && (
                                                <td>
                                                    <span className={clsx(styles.badge, TOM_VALIDACAO[validador.statusValidacao])}>
                                                        {STATUS_VALIDACAO[validador.statusValidacao]}
                                                    </span>
                                                    {validador.observacaoValidacao && <div className={styles.muted}>{validador.observacaoValidacao}</div>}
                                                    {validador.validadoEm && <div className={styles.muted}>{formatarDataHora(validador.validadoEm)}</div>}
                                                </td>
                                            )}
                                            {mostrarAvaliacao && (
                                                <td>
                                                    <span className={clsx(styles.badge, TOM_AVALIACAO[validador.statusAvaliacao])}>
                                                        {STATUS_AVALIACAO[validador.statusAvaliacao]}
                                                    </span>
                                                    {validador.comentarioAvaliacao && <div className={styles.muted}>{validador.comentarioAvaliacao}</div>}
                                                    {validador.avaliadoEm && <div className={styles.muted}>{formatarDataHora(validador.avaliadoEm)}</div>}
                                                </td>
                                            )}
                                        </tr>
                                    ))}
                                </tbody>
                            </table>
                        </div>
                    )}
                </Secao>

                <Secao titulo="Descrição">
                    <dl className={styles.details}>
                        <Item rotulo="Prioridade">{PRIORIDADE[gmud.prioridade]}</Item>
                        <Item rotulo="Protocolos IXC">{gmud.protocolosIxc.length > 0 ? gmud.protocolosIxc.join(", ") : "—"}</Item>
                        <Item rotulo="Ambientes afetados">{gmud.ambientesAfetados.length > 0 ? gmud.ambientesAfetados.join(", ") : "—"}</Item>
                        <Item rotulo="Documentação">
                            {gmud.documentacoes.length > 0 ? (
                                <ul className={styles.linkList}>
                                    {gmud.documentacoes.map((url) => (
                                        <li key={url}>
                                            <a href={url} target="_blank" rel="noopener noreferrer">{url}</a>
                                        </li>
                                    ))}
                                </ul>
                            ) : "—"}
                        </Item>
                    </dl>
                    <Texto titulo="O que será feito" valor={gmud.oQueSeraFeito} />
                    <Texto titulo="Justificativa" valor={gmud.justificativa} />
                </Secao>

                <Secao titulo="Impacto e equipe responsável">
                    {gmud.impactoOpcaoNome && <Item rotulo="Opção de impacto">{gmud.impactoOpcaoNome}</Item>}
                    <dl className={styles.details}>
                        <Item rotulo="Indisponibilidade">
                            {gmud.haveraIndisponibilidade ? `Sim, ${formatarDuracao(gmud.duracaoIndisponibilidadeMinutos)}` : "Não"}
                        </Item>
                        <Item rotulo="Pode impactar clientes">
                            {gmud.impactaClientes ? `Sim, cerca de ${gmud.quantidadeClientes ?? "?"}` : "Não"}
                        </Item>
                        <Item rotulo="Responsável técnico">{gmud.responsavelTecnico?.nome ?? "—"}</Item>
                        <Item rotulo="Executores">
                            {gmud.executores.length > 0 ? gmud.executores.map((executor) => executor.nome).join(", ") : "—"}
                        </Item>
                        <Item rotulo="Gestores envolvidos (nível Gestor)">
                            {gmud.gestoresEnvolvidos.length > 0
                                ? gmud.gestoresEnvolvidos.map((gestor) => gestor.nome).join(", ")
                                : "—"}
                        </Item>
                    </dl>
                    {gmud.gestoresEnvolvidos.length > 0 && (
                        <p className={styles.sectionHint}>
                            Identificados para acompanhamento e ciência; o vínculo não concede permissões para validar, aprovar ou executar.
                        </p>
                    )}
                    {gmud.impactaClientes && <Texto titulo="Observação sobre os clientes" valor={gmud.observacaoClientes} />}
                    <Texto titulo="Recursos necessários para implementação" valor={gmud.recursosNecessarios} />
                </Secao>

                <Secao titulo="Janela e risco">
                    <dl className={styles.details}>
                        <Item rotulo="Início previsto">{formatarDataHora(gmud.inicioPrevisto)}</Item>
                        <Item rotulo="Fim previsto">{formatarDataHora(gmud.fimPrevisto)}</Item>
                        <Item rotulo="Deadline">{formatarDataHora(gmud.deadline)}</Item>
                        <Item rotulo="Data alternativa (backup)">{formatarDataHora(gmud.dataAlternativa)}</Item>
                        <Item rotulo="Risco">{RISCO[gmud.risco]}</Item>
                        <Item rotulo="Backup de dados">
                            {gmud.precisaBackup ? `${gmud.backupResponsavel || "—"} · ${formatarDataHora(gmud.backupEm)}` : "Não precisa"}
                        </Item>
                    </dl>
                    <Texto titulo="Risco da execução da mudança" valor={gmud.riscoExecucao} />
                    <Texto titulo="Risco da não implementação" valor={gmud.riscoNaoImplementacao} />
                </Secao>

                <Secao titulo="Plano de execução">
                    <TabelaPassos
                        passos={gmud.passosExecucao}
                        podeRegistrar={acoes.podeRegistrarPassos}
                        ocupado={ocupado}
                        onRegistrar={(passo, status) => void executar(
                            () => registrarPassoGmud(gmud.id, passo.id, status),
                            `Passo ${passo.ordem}: ${STATUS_PASSO[status].toLowerCase()}.`,
                            "Não foi possível registrar o passo.",
                        )}
                    />
                </Secao>

                <Secao titulo="Comunicação">
                    {gmud.comunicacoes.length === 0 ? (
                        <p className={styles.sectionHint}>Nenhuma comunicação prevista.</p>
                    ) : (
                        <div className={styles.tableWrapper}>
                            <table className={styles.table}>
                                <thead>
                                    <tr>
                                        <th>Parte</th>
                                        <th>Contato</th>
                                        <th>Canal</th>
                                        <th>Momento</th>
                                        <th>Enviada</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    {gmud.comunicacoes.map((comunicacao) => (
                                        <tr key={comunicacao.id}>
                                            <td>{comunicacao.parte}</td>
                                            <td>{comunicacao.contato || "—"}</td>
                                            <td>{comunicacao.canal ? CANAL[comunicacao.canal] : "—"}</td>
                                            <td>{comunicacao.momento ? MOMENTO[comunicacao.momento] : "—"}</td>
                                            <td>
                                                {acoes.podeRegistrarComunicacoes ? (
                                                    <label className={styles.check}>
                                                        <input
                                                            type="checkbox"
                                                            checked={comunicacao.enviada}
                                                            disabled={ocupado}
                                                            onChange={(event) => void executar(
                                                                () => registrarComunicacaoGmud(gmud.id, comunicacao.id, event.target.checked),
                                                                event.target.checked ? "Comunicação marcada como enviada." : "Envio desmarcado.",
                                                                "Não foi possível registrar a comunicação.",
                                                            )}
                                                        />
                                                        {comunicacao.enviada ? "Sim" : "Não"}
                                                    </label>
                                                ) : (
                                                    comunicacao.enviada ? "Sim" : "Não"
                                                )}
                                                <Registro usuario={comunicacao.enviadaPor} data={comunicacao.enviadaEm} />
                                            </td>
                                        </tr>
                                    ))}
                                </tbody>
                            </table>
                        </div>
                    )}
                </Secao>

                {(gmud.aprovador || gmud.parecerAprovacao) && (
                    <Secao titulo="Aprovação do gerente">
                        <dl className={styles.details}>
                            <Item rotulo="Gerente">{gmud.aprovador?.nome ?? "—"}</Item>
                            <Item rotulo="Aprovada em">{formatarDataHora(gmud.aprovadoEm)}</Item>
                        </dl>
                        <Texto titulo="Parecer" valor={gmud.parecerAprovacao ?? ""} />
                    </Secao>
                )}

                {gmud.inicioReal && (
                    <Secao titulo="Encerramento">
                        <dl className={styles.details}>
                            <Item rotulo="Início real">{formatarDataHora(gmud.inicioReal)}</Item>
                            <Item rotulo="Fim real">{formatarDataHora(gmud.fimReal)}</Item>
                            <Item rotulo="Resultado">{gmud.resultado ? RESULTADO[gmud.resultado] : "Em execução"}</Item>
                            {gmud.concluidaEm && <Item rotulo="Concluída em">{formatarDataHora(gmud.concluidaEm)}</Item>}
                        </dl>
                        <Texto titulo="Observações e lições aprendidas" valor={gmud.observacoesEncerramento} />
                    </Secao>
                )}

                {gmud.status === "Concluida" && (
                    <Secao
                        titulo={`Ocorrências (${gmud.ocorrencias.length})`}
                        acoes={prazoAberto && (
                            <button type="button" className={styles.button} disabled={ocupado} onClick={() => abrir({ tipo: "ocorrencia" })}>
                                <AlertCircle size={14} aria-hidden="true" /> Registrar ocorrência
                            </button>
                        )}
                    >
                        <p className={styles.sectionHint}>
                            {prazoAberto
                                ? `Problemas percebidos depois da conclusão podem ser registrados até ${formatarDataHora(gmud.ocorrenciasAte)}.`
                                : `Prazo para ocorrências encerrado em ${formatarDataHora(gmud.ocorrenciasAte)}. A GMUD está encerrada definitivamente.`}
                        </p>
                        <div className={`${styles.list} ${styles.listSpaced}`}>
                            {gmud.ocorrencias.map((ocorrencia) => (
                                <div key={ocorrencia.id} className={styles.occurrence}>
                                    <div className={`${styles.metadata} ${styles.flush}`}>
                                        <span className={clsx(styles.badge, ocorrencia.tipo !== "Outro" && styles.toneWarning)}>
                                            {TIPO_OCORRENCIA[ocorrencia.tipo]}
                                        </span>
                                        {ocorrencia.departamento && <span>Setor: {ocorrencia.departamento.nome}</span>}
                                        <span>{ocorrencia.registradaPor.nome} · {formatarDataHora(ocorrencia.registradaEm)}</span>
                                    </div>
                                    <p>{ocorrencia.descricao}</p>
                                </div>
                            ))}
                        </div>
                    </Secao>
                )}

                {gmud.correcoes.length > 0 && (
                    <Secao titulo="GMUDs de correção">
                        <div className={`${styles.list} ${styles.listSpaced}`}>
                            {gmud.correcoes.map((correcao) => (
                                <Link key={correcao.id} to={`/gmuds/${correcao.id}`} className={styles.card}>
                                    <div className={styles.cardTop}>
                                        <span className={styles.code}>{correcao.codigo ?? "Sem código"}</span>
                                        <h2>{correcao.titulo}</h2>
                                        <StatusBadge status={correcao.status} />
                                    </div>
                                </Link>
                            ))}
                        </div>
                    </Secao>
                )}

                <Secao titulo="Histórico">
                    <ol className={styles.timeline}>
                        {[...gmud.historico].reverse().map((registro) => (
                            <li key={registro.id} className={styles.timelineItem}>
                                <div className={styles.timelineHead}>
                                    <strong>{registro.usuario.nome}</strong>
                                    <span className={styles.badge}>{PAPEL[registro.papel]}</span>
                                    <span>{ACAO[registro.acao]}</span>
                                    {registro.statusAnterior && registro.statusAnterior !== registro.statusNovo && (
                                        <StatusBadge status={registro.statusNovo} />
                                    )}
                                    <span className={styles.muted}>{formatarDataHora(registro.data)}</span>
                                </div>
                                {registro.comentario && <p className={styles.timelineComment}>{registro.comentario}</p>}
                            </li>
                        ))}
                    </ol>
                </Secao>
            </div>

            <Dialog.Root open={dialogo !== null} onOpenChange={(aberto) => !aberto && !ocupado && setDialogo(null)}>
                <Dialog.Portal>
                    <Dialog.Backdrop className={styles.backdrop} />
                    <Dialog.Popup className={styles.dialog}>
                        {configuracaoDialogo && (
                            <form
                                onSubmit={(event) => {
                                    event.preventDefault();
                                    void confirmarDialogo();
                                }}
                            >
                                <Dialog.Title>{configuracaoDialogo.titulo}</Dialog.Title>
                                <Dialog.Description className={styles.dialogDescription}>{configuracaoDialogo.descricao}</Dialog.Description>

                                <div className={styles.dialogBody}>
                                    {dialogo?.tipo === "encerrar" && (
                                        <>
                                            <div className={styles.grid2}>
                                                <div className={styles.field}>
                                                    <label htmlFor="fimReal">Fim real</label>
                                                    <DateTimePicker id="fimReal" label="Fim real" value={fimReal}
                                                        onChange={setFimReal} required disabled={ocupado} />
                                                </div>
                                                <div className={styles.field}>
                                                    <label htmlFor="resultado">Resultado</label>
                                                    <select id="resultado" value={resultado} onChange={(event) => setResultado(event.target.value as ResultadoGmud)}>
                                                        {opcoes(RESULTADO).map((opcao) => (
                                                            <option key={opcao.value} value={opcao.value}>{opcao.label}</option>
                                                        ))}
                                                    </select>
                                                </div>
                                            </div>
                                            <RegrasLista regras={gmud.regrasEncerramento} />
                                        </>
                                    )}

                                    {dialogo?.tipo === "ocorrencia" && (
                                        <div className={styles.grid2}>
                                            <div className={styles.field}>
                                                <label htmlFor="tipoOcorrencia">Tipo</label>
                                                <select id="tipoOcorrencia" value={tipoOcorrencia} onChange={(event) => setTipoOcorrencia(event.target.value as TipoOcorrencia)}>
                                                    {opcoes(TIPO_OCORRENCIA).map((opcao) => (
                                                        <option key={opcao.value} value={opcao.value}>{opcao.label}</option>
                                                    ))}
                                                </select>
                                            </div>
                                            <div className={styles.field}>
                                                <label htmlFor="setorOcorrencia">Setor afetado (opcional)</label>
                                                <select id="setorOcorrencia" value={departamentoOcorrencia} onChange={(event) => setDepartamentoOcorrencia(event.target.value)}>
                                                    <option value="">Não informar</option>
                                                    {opcoesDepartamento.map((departamento) => (
                                                        <option key={departamento.id} value={departamento.id}>{departamento.nome}</option>
                                                    ))}
                                                </select>
                                            </div>
                                        </div>
                                    )}

                                    {configuracaoDialogo.rotuloTexto && (
                                        <div className={styles.field}>
                                            <label htmlFor="textoDialogo">{configuracaoDialogo.rotuloTexto}</label>
                                            <textarea
                                                id="textoDialogo"
                                                rows={4}
                                                value={texto}
                                                required={textoObrigatorio}
                                                onChange={(event) => setTexto(event.target.value)}
                                            />
                                        </div>
                                    )}

                                    {erroDialogo && (
                                        <div className={`${styles.alert} ${styles.alertDanger}`} role="alert">
                                            <p>{erroDialogo.mensagem}</p>
                                            {erroDialogo.regras.length > 0 && (
                                                <RegrasLista regras={erroDialogo.regras.filter((regra) => regra.situacao !== "Ok")} />
                                            )}
                                        </div>
                                    )}
                                </div>

                                <div className={styles.dialogActions}>
                                    <Dialog.Close className={styles.button} disabled={ocupado}>Voltar</Dialog.Close>
                                    <button
                                        type="submit"
                                        className={["cancelar", "excluir"].includes(dialogo?.tipo ?? "") || (dialogo?.tipo === "validacao" && dialogo.status === "NaoDeAcordo")
                                            ? styles.dangerButton
                                            : styles.primaryButton}
                                        disabled={ocupado || (textoObrigatorio && !texto.trim())}
                                    >
                                        {ocupado ? "Aguarde…" : configuracaoDialogo.confirmar}
                                    </button>
                                </div>
                            </form>
                        )}
                    </Dialog.Popup>
                </Dialog.Portal>
            </Dialog.Root>
        </div>
    );
}
