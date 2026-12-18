import assert from "node:assert/strict";
import test from "node:test";
import { listPage, procedureListBack, procedureListOrigin, withListPage } from "../src/routes/contentNavigation.ts";
import { mindMapBack, mindMapOrigin } from "../src/pages/MindMaps/mindMapNavigation.ts";

test("preserva a consulta, a página e o fragmento ao voltar à lista de origem", () => {
    const location = { pathname: "/departments/noc/procedures", search: "?q=rede&page=2", hash: "#resultados" };
    assert.equal(procedureListBack(procedureListOrigin(location)), "/departments/noc/procedures?q=rede&page=2#resultados");
    assert.equal(procedureListBack({ procedureList: "/drafts?page=3" }), "/drafts?page=3");
    assert.equal(procedureListBack({ procedureList: "//example.com/" }), undefined);
    assert.equal(procedureListBack({ procedureList: "/departments/../procedures" }), undefined);
});

test("a paginação mantém os filtros e limita valores inválidos", () => {
    const params = new URLSearchParams("q=rede&page=3");
    assert.equal(withListPage(params, 1).toString(), "q=rede");
    assert.equal(withListPage(params, 4).toString(), "q=rede&page=4");
    assert.equal(listPage(params), 3);
    assert.equal(listPage(new URLSearchParams("page=-1")), 1);
    assert.equal(listPage(new URLSearchParams("page=Infinity")), 268435455);
});

test("restaura catálogo, status, pesquisa e página após abrir mapas", () => {
    const filters = new URLSearchParams("search=fluxo&page=2&status=rascunhos");
    const department = new URLSearchParams(mindMapOrigin("noc", true, filters));
    assert.equal(mindMapBack(department), "/departments/noc/mind-maps?status=rascunhos&search=fluxo&page=2");
    assert.equal(mindMapBack(new URLSearchParams(mindMapOrigin(undefined, true, filters))), "/drafts/mind-maps?search=fluxo&page=2");
    assert.equal(mindMapBack(new URLSearchParams(mindMapOrigin("noc", false, filters))), "/departments/noc/mind-maps?search=fluxo&page=2");
    assert.equal(mindMapBack(new URLSearchParams()), "/departments");
});
