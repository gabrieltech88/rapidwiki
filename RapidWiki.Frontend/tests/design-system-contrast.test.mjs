import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";

const css = readFileSync(new URL("../src/design-system/theme.css", import.meta.url), "utf8");
const themeBlocks = [...css.matchAll(/^\[data-rw-theme(?:(?:=")(dark)")?\]\s*\{([^}]+)\}/gm)];
const themes = Object.fromEntries(themeBlocks.map(([, theme = "light", block]) => {
    const colors = [...block.matchAll(/--rw-([\w-]+): #([0-9a-f]{6});/g)];
    return [theme, Object.fromEntries(colors.map(([, token, color]) => [token, color]))];
}));

function luminance(color) {
    const channels = color.match(/../g).map(hex => {
        const value = Number.parseInt(hex, 16) / 255;
        return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
    });
    return 0.2126 * channels[0] + 0.7152 * channels[1] + 0.0722 * channels[2];
}

function contrast(left, right) {
    const values = [luminance(left), luminance(right)].sort((a, b) => b - a);
    return (values[0] + 0.05) / (values[1] + 0.05);
}

function verify(color, background, minimum, tokens) {
    assert.ok(tokens[color] && tokens[background], `Missing color pair: ${color}/${background}`);
    const ratio = contrast(tokens[color], tokens[background]);
    assert.ok(ratio >= minimum, `${color}/${background} is ${ratio.toFixed(2)}:1, expected ${minimum}:1`);
}

for (const theme of ["light", "dark"]) {
    const tokens = themes[theme];
    test(`${theme}: surfaces and borders use neutral grays`, () => {
        for (const name of ["canvas", "surface", "surface-subtle", "hover", "selected", "border", "border-control"]) {
            assert.match(tokens[name] ?? "", /^([0-9a-f]{2})\1\1$/);
        }
    });
    test(`${theme}: text, interactive labels and semantic statuses meet 4.5:1`, () => {
        for (const text of ["text", "text-secondary", "text-muted"]) {
            for (const background of ["canvas", "surface", "surface-subtle", "hover"]) {
                verify(text, background, 4.5, tokens);
            }
        }
        for (const background of ["canvas", "surface", "surface-subtle", "hover", "selected"]) {
            verify("link", background, 4.5, tokens);
        }
        for (const tone of ["primary", "danger"]) {
            for (const state of ["", "-hover", "-active"]) {
                verify("on-" + tone, tone + state, 4.5, tokens);
            }
        }
        for (const tone of ["info", "success", "warning", "danger"]) {
            verify(tone, tone === "info" ? "surface-subtle" : tone + "-soft", 4.5, tokens);
        }
        verify("danger", "surface", 4.5, tokens);
    });

    test(`${theme}: focus and input boundaries meet 3:1 against adjacent surfaces`, () => {
        for (const token of ["focus", "border-control", "danger"]) {
            for (const surface of ["canvas", "surface", "surface-subtle", "selected"]) {
                verify(token, surface, 3, tokens);
            }
        }
    });
}
