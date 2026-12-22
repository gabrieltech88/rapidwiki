import test from "node:test";
import assert from "node:assert/strict";
import { getLoginDestination, internalDestination } from "../src/routes/loginDestination.ts";

test("preserves internal direct links, queries, and anchors", () => {
    const target = "/gmuds/42?busca=a%2Fb&estado=aberto#historico";
    assert.equal(getLoginDestination({ destination: target }), target);
    assert.equal(getLoginDestination({ gmudDestination: "/gmuds/42" }), "/gmuds/42");
    assert.equal(getLoginDestination({ destination: "/?q=manual" }), "/?q=manual");
});

test("rejects external, ambiguous, and authentication destinations", () => {
    for (const target of ["https://example.test/", "//example.test/", "/\\example.test/",
        "/%2fexample.test", "/%5cexample.test", "/%252fexample.test", "/\texample.test",
        "/%6cogin?x=1", "/x/../recover/../Reset-Password#token", "/change-password", "/%ZZ"]) {
        assert.equal(internalDestination(target), undefined, target);
        assert.equal(getLoginDestination({ destination: target }), "/");
    }
});
