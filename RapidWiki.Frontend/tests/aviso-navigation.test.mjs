import assert from "node:assert/strict";
import test from "node:test";
import { avisoOrigem, paginaAvisos } from "../src/pages/Avisos/avisoNavigation.ts";

test("retorna ao mural ou às notificações com os parâmetros e a âncora", () => {
    assert.equal(avisoOrigem({ avisoOrigem: "/avisos?aba=Pendentes&busca=rede&pagina=2#lista" }),
        "/avisos?aba=Pendentes&busca=rede&pagina=2#lista");
    assert.equal(avisoOrigem({ avisoOrigem: "/notifications?page=3" }), "/notifications?page=3");
    for (const path of ["//example.test", "/avisos/novo", "/notifications/1", "/avisos\n"]) {
        assert.equal(avisoOrigem({ avisoOrigem: path }), "/avisos");
    }
    assert.equal(avisoOrigem(null, "/avisos?aba=Gerenciar"), "/avisos?aba=Gerenciar");
});

test("consulta apenas páginas decimais válidas dentro do limite do mural", () => {
    for (const pagina of ["-1", "Infinity", "0", "2.5", "1e4", "100001"]) {
        assert.equal(paginaAvisos(new URLSearchParams({ pagina })), 1);
    }
    assert.equal(paginaAvisos(new URLSearchParams("pagina=2")), 2);
});
