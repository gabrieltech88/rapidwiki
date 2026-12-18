import assert from "node:assert/strict";
import test from "node:test";
import { gmudListBack, gmudListOrigin } from "../src/pages/Gmud/gmudNavigation.ts";

test("o retorno de uma GMUD preserva os filtros, a página e a âncora da lista", () => {
    const origin = gmudListOrigin({ search: "?search=rede&status=EmValidacao&page=2", hash: "#lista" });
    assert.equal(gmudListBack(origin), "/gmuds?search=rede&status=EmValidacao&page=2#lista");
});

test("destinos alheios à lista retornam ao catálogo padrão", () => {
    for (const gmudList of ["//example.test", "/gmuds/nova", "/gmuds/123", "/gmuds\n", "/gmuds\\outra"]) {
        assert.equal(gmudListBack({ gmudList }), "/gmuds");
    }
    assert.equal(gmudListBack(null), "/gmuds");
});
