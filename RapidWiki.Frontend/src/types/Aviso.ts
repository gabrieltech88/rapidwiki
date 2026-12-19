export const permissoesAviso = {
    consultar: "comunicacao.consultar-avisos",
    criar: "comunicacao.criar-aviso",
    atualizar: "comunicacao.atualizar-aviso",
    publicar: "comunicacao.publicar-aviso",
    agendar: "comunicacao.agendar-aviso",
    fixar: "comunicacao.fixar-aviso",
    confirmar: "comunicacao.confirmar-ciencia",
} as const;

export const prioridadesAviso = ["Normal", "Importante", "Urgente"] as const;
export type PrioridadeAviso = typeof prioridadesAviso[number];
export type RecursoAviso = "Procedimento" | "Gmud";
export type AbaAvisos = "Recentes" | "Historico" | "Gerenciar" | "Pendentes";

export interface PublicoAviso {
    geral: boolean;
    departamentos: string[];
    cargos: string[];
    incluidos: string[];
    excluidos: string[];
}

export interface AvisoInput {
    titulo: string;
    conteudo: string;
    categoriaId: string;
    prioridade: PrioridadeAviso;
    publico: PublicoAviso;
    recursoTipo: RecursoAviso | null;
    recursoId: string | null;
    agendadoPara: string | null;
    requerCiencia: boolean;
    versao: number | null;
}

export interface OpcaoAviso {
    id: string;
    nome: string;
}

export interface PessoaAviso extends OpcaoAviso {
    departamentos: string[];
    cargos: string[];
}

export interface OpcoesAviso {
    categorias: OpcaoAviso[];
    departamentos: OpcaoAviso[];
    cargos: OpcaoAviso[];
    pessoas: PessoaAviso[];
}

export interface AvisoResumo {
    id: string;
    titulo: string;
    previa?: string | null;
    categoriaId: string;
    categoria: string;
    prioridade: PrioridadeAviso;
    autor: string;
    criadoEm: string;
    publicadoEm: string | null;
    agendadoPara: string | null;
    geral: boolean;
    fixado: boolean;
    podeGerenciar: boolean;
    podeFixar: boolean;
    falhaAgendamento: string | null;
    versao: number;
    requerCiencia: boolean;
    cienciaPendente: boolean;
}

export interface AvisoDetalhe {
    resumo: AvisoResumo;
    conteudo: string;
    recursoPath: string | null;
    edicao: AvisoInput | null;
    destinatario: boolean;
    podeConsultarIndicadores: boolean;
}

export interface PaginaAvisos {
    itens: AvisoResumo[];
    temProxima: boolean;
    categorias: OpcaoAviso[];
}

export interface VersaoAvisoResumo {
    numero: number;
    titulo: string;
    prioridade: PrioridadeAviso;
    criadaEm: string;
}

export interface CienciaIndividual {
    usuarioId: string;
    nome: string;
    visualizadaEm: string | null;
    confirmadaEm: string | null;
}

export interface IndicadoresAviso {
    versao: VersaoAvisoResumo;
    conteudo: string;
    requerCiencia: boolean;
    destinatarios: number;
    visualizacoes: number;
    confirmacoes: number;
    pendentes: number;
    percentualVisualizado: number;
    percentualConfirmado: number | null;
    pessoas: CienciaIndividual[];
    temProxima: boolean;
}

export interface HistoricoCiencia {
    nome: string;
    versoes: { versao: number; visualizadaEm: string | null; confirmadaEm: string | null }[];
}
