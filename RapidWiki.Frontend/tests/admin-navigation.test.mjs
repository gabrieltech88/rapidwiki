import assert from "node:assert/strict";
import test from "node:test";
import { adminBack } from "../src/pages/Admin/adminNavigation.ts";

test("o retorno à administração mantém seção, filtros e página", () => {
    const adminOrigin = "/admin?aba=departments&q=ana&page=2&departamento=rede#lista";
    assert.equal(adminBack({ adminOrigin }), adminOrigin);
});

test("o retorno administrativo é restrito ao painel principal", () => {
    for (const adminOrigin of ["//example.test", "/admin/gmud", "/admin/saude-api", "/admin\n", "/admin\\other"]) {
        assert.equal(adminBack({ adminOrigin }), "/admin");
    }
    assert.equal(adminBack(null), "/admin");
});
