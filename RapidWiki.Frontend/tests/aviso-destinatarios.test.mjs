import assert from "node:assert/strict";
import test from "node:test";
import { fontesDestinatario } from "../src/pages/Avisos/fontesDestinatario.ts";

test("distingue inclusões automáticas, manuais e sobrepostas", () => {
    assert.deepEqual(fontesDestinatario(true, true, false), { porFiltros: true, manual: false });
    assert.deepEqual(fontesDestinatario(true, false, true), { porFiltros: false, manual: true });
    assert.deepEqual(fontesDestinatario(true, true, true), { porFiltros: true, manual: true });
});

test("uma exclusão oculta os dois indicadores sem alterar as origens", () => {
    assert.deepEqual(fontesDestinatario(false, true, true), { porFiltros: false, manual: false });
});
