export function fontesDestinatario(selecionado: boolean, porFiltros: boolean, manual: boolean) {
    return {
        porFiltros: selecionado && porFiltros,
        manual: selecionado && manual,
    };
}
