import type { DepartamentoResumo, TipoGmud } from "./Gmud";

export type GmudCatalogKind = "ambiente" | "impacto";

export interface GmudCatalogInput {
    nome: string;
    haveraIndisponibilidade: boolean;
    impactaClientes: boolean;
}

export interface GmudCatalogOption extends GmudCatalogInput {
    id: string;
    ativa: boolean;
}

export interface GmudTipoCatalogo {
    id: TipoGmud;
    nome: string;
    descricao: string;
    ativa: boolean;
}

export interface GmudCatalog {
    tipos: GmudTipoCatalogo[];
    departamentos: DepartamentoResumo[];
    ambientes: GmudCatalogOption[];
    impactos: GmudCatalogOption[];
}
