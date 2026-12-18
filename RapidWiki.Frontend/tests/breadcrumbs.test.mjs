import assert from "node:assert/strict";
import test from "node:test";
import { breadcrumbTrail } from "../src/components/AppLayout/breadcrumbTrail.ts";

const department = "10000000-0000-4000-8000-000000000001";

function crumbs(pathname, { search = "", can = () => true } = {}) {
    return breadcrumbTrail({ pathname, search, can, departmentName: id => id === department ? "Operações" : undefined });
}

test("department aliases show the same contextual trail", () => {
    const root = "/departments/" + department;
    assert.deepEqual(crumbs(root), crumbs(root + "/procedures"));
    assert.deepEqual(crumbs(root + "/arquivos").slice(-2), [
        { label: "Operações", to: root + "/procedures" },
        { label: "Arquivos" },
    ]);
});

test("map edit retains the catalog origin and direct link query", () => {
    const search = "?department=" + department + "&from=drafts";
    assert.deepEqual(crumbs("/mind-maps/123/edit", { search }).slice(-3), [
        { label: "Operações", to: "/departments/" + department + "/mind-maps?status=rascunhos" },
        { label: "Mapa mental", to: "/mind-maps/123" + search },
        { label: "Editar mapa mental" },
    ]);
});

test("breadcrumbs do not link to restricted parent destinations", () => {
    const can = () => false;
    assert.deepEqual(crumbs("/admin/saude-api", { can }).slice(-2), [
        { label: "Administração", to: undefined },
        { label: "Saúde da API" },
    ]);
    assert.deepEqual(crumbs("/gmuds/123/editar", { can }).slice(-3), [
        { label: "GMUDs", to: undefined },
        { label: "Detalhe da GMUD", to: undefined },
        { label: "Editar GMUD" },
    ]);
});

test("reserved routes are identified as actions and legacy drafts keep the same label", () => {
    assert.equal(crumbs("/avisos/novo").at(-1)?.label, "Novo aviso");
    assert.equal(crumbs("/gmuds/nova", { search: "?origem=123" }).at(-1)?.label, "GMUD de correção");
    assert.equal(crumbs("/procedures/drafts").at(-1)?.label, "Procedimentos");
});
