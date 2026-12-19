import assert from "node:assert/strict";
import test from "node:test";
import { healthForPeriod } from "../src/pages/Admin/healthPeriod.ts";

test("amostras anteriores só podem ser exibidas ou reaproveitadas no período correspondente", () => {
    const oneHour = { hours: 1, data: { requests: 11 } };
    const day = { hours: 24, data: { requests: 240 } };
    assert.equal(healthForPeriod(oneHour, 24), undefined);
    assert.equal(healthForPeriod(day, 1), undefined);
    assert.equal(healthForPeriod(oneHour, 1), oneHour);
    assert.equal(healthForPeriod(day, 24), day);
});

test("um erro de outro período também não é exibido", () => {
    const error = { hours: 24, error: "API indisponível" };
    assert.equal(healthForPeriod(error, 1), undefined);
    assert.equal(healthForPeriod(error, 24), error);
});
