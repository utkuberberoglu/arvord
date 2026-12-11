// The screens' language (2026-12-06, i18n.ts; every language its own file, English too): every language's file has en.ts's keys
// with the same {places}; every key a page names (data-i18n="...", data-i18n-attr="aria-label:...") is one of en.ts's - the
// compiler checks the code's; t() fills the places, and a sentence with element parts keeps them where its words put them.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync, readdirSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { t, tParts } from "../js/i18n.js";
import en from "../js/i18n/en.js";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const languages = readdirSync(join(root, "js", "i18n")).filter((name) => name.endsWith(".js"));

const places = (text) => [...text.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort();

test("every language has English's keys, each with the same {places}", async () => {
  assert.ok(languages.includes("tr.js"));
  for (const file of languages) {
    const words = (await import(`../js/i18n/${file}`)).default;
    assert.deepEqual(Object.keys(words).sort(), Object.keys(en).sort(), file);
    for (const [key, english] of Object.entries(en)) assert.deepEqual(places(words[key]), places(english), `${file}: ${key}`);
  }
});

// The code's keys are the compiler's to check (t() takes a TextKey; a key held in data is typed so too, as the menu's key()):
// a "<area>.<name>" string of the code is not always a key ("organization.html", "ticket.changed"). The pages' keys are this test's.
test("every key a page marks is one of English's", () => {
  const missing = [];
  for (const file of readdirSync(root).filter((name) => name.endsWith(".html"))) {
    const html = readFileSync(join(root, file), "utf8");
    for (const match of html.matchAll(/\sdata-i18n="([^"]*)"/g)) if (!(match[1] in en)) missing.push(`${file}: ${match[1]}`);
    for (const match of html.matchAll(/\sdata-i18n-attr="([^"]*)"/g)) {
      for (const pair of match[1].split(/\s+/).filter(Boolean)) {
        const key = pair.split(":")[1];
        if (!key || !(key in en)) missing.push(`${file}: ${pair}`);
      }
    }
  }
  assert.deepEqual(missing, []);
});

test("t fills the places; a sentence with parts keeps them where its words put them", () => {
  assert.equal(t("home.open", { count: 3 }), "3 open");
  const name = { tag: "strong" };
  assert.deepEqual(tParts("home.actsForMe", { name, day: "Fri 12 Oct" }), [name, " can act on your tasks until ", "Fri 12 Oct", "."]);
});
