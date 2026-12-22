import assert from "node:assert/strict";
import test from "node:test";
import { readSession } from "../src/contexts/sessionVerification.ts";
import { getLoginDestination } from "../src/routes/loginDestination.ts";

const user = { id: "example", name: "Pessoa de exemplo", role: "User", nivel: "leitor", permissoes: [], mustChangePassword: false };
const failure = status => Object.assign(new Error("Falha na consulta"), { isAxiosError: true, response: { status } });

test("successful verification returns an explicit authenticated result", async () => {
    assert.deepEqual(await readSession(async () => user), { status: "authenticated", user });
});

test("a 401 after sign-in is an explicit session not established result", async () => {
    assert.deepEqual(await readSession(async () => { throw failure(401); }), { status: "not-established" });
});

test("server, network and response failures cannot authenticate the session", async () => {
    for (const error of [failure(503), new Error("offline"), new Error("invalid response")]) {
        assert.deepEqual(await readSession(async () => { throw error; }), { status: "unavailable" });
    }
});

test("recovering the verification lets the authenticated flow resume its original destination", async () => {
    const state = { destination: "/procedures/42?origem=busca#etapas" };
    const attempts = [failure(503), user];
    const probe = async () => {
        const value = attempts.shift();
        if (value instanceof Error) throw value;
        return value;
    };
    assert.equal((await readSession(probe)).status, "unavailable");
    assert.equal((await readSession(probe)).status, "authenticated");
    assert.equal(getLoginDestination(state), "/procedures/42?origem=busca#etapas");
});
