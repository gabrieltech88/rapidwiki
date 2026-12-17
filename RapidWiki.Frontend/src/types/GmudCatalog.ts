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

export interface GmudCatalog {
    ambientes: GmudCatalogOption[];
    impactos: GmudCatalogOption[];
}
