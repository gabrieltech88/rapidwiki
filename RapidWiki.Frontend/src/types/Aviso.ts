export const permissoesAviso = {
    consultar: "comunicacao.consultar-avisos",
    criar: "comunicacao.criar-aviso",
    atualizar: "comunicacao.atualizar-aviso",
    publicar: "comunicacao.publicar-aviso",
    agendar: "comunicacao.agendar-aviso",
    fixar: "comunicacao.fixar-aviso",
} as const;

export const prioridadesAviso = ["Normal", "Importante", "Urgente"] as const;
export type PrioridadeAviso = typeof prioridadesAviso[number];
export type RecursoAviso = "Procedimento" | "Gmud";
export type AbaAvisos = "Recentes" | "Historico" | "Gerenciar";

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
}

export interface AvisoDetalhe {
    resumo: AvisoResumo;
    conteudo: string;
    recursoPath: string | null;
    edicao: AvisoInput | null;
}

export interface PaginaAvisos {
    itens: AvisoResumo[];
    temProxima: boolean;
    categorias: OpcaoAviso[];
}
