// The page designer's styles (FrontEnd/CLAUDE.md "Rich layout"): page.css is the author's text with one block the designer
// writes (/* bpm:designer begin ... end */, a rule per element .bpm-page-root [data-bpm-id="x"]); CSS outside the block is
// never touched and hand-written declarations inside it are kept.
import { test } from "node:test";
import assert from "node:assert/strict";
import { PageStyles, newStyleId, scaled, amountOf } from "../js/screens/page-style.js";

const authors = "h1 { color: red; }\n.note { font-weight: bold; }";

test("the author's CSS outside the designer's block stays as written", () => {
  const styles = new PageStyles(authors);
  styles.set("a1", "marginTop", "12px");
  const written = styles.toString();
  assert.ok(written.startsWith(authors), "the author's text comes first, unchanged");
  assert.match(written, /bpm:designer begin/);
  assert.match(written, /\.bpm-page-root \[data-bpm-id="a1"\] \{[^}]*margin-top: 12px/);
});

test("taking away the designer's last setting leaves exactly the author's text", () => {
  const styles = new PageStyles(authors);
  styles.set("a1", "marginTop", "12px");
  const again = new PageStyles(styles.toString());
  again.set("a1", "marginTop", "");
  assert.equal(again.toString().trim(), authors);
});

test("a declaration the designer has no setting for is kept in its rule", () => {
  const text = `${authors}\n\n/* bpm:designer begin */\n.bpm-page-root [data-bpm-id="b2"] { margin-top: 4px; cursor: pointer; }\n/* bpm:designer end */\n`;
  const styles = new PageStyles(text);
  assert.equal(styles.get("b2").marginTop, "4px");
  styles.set("b2", "marginTop", "8px");
  const written = styles.toString();
  assert.match(written, /cursor: pointer/);
  assert.match(written, /margin-top: 8px/);
  assert.doesNotMatch(written, /margin-top: 4px/);
});

test("a short margin is read as its four sides", () => {
  const styles = new PageStyles(`/* bpm:designer begin */\n.bpm-page-root [data-bpm-id="c3"] { margin: 1px 2px 3px 4px; }\n/* bpm:designer end */`);
  const style = styles.get("c3");
  assert.deepEqual([style.marginTop, style.marginRight, style.marginBottom, style.marginLeft], ["1px", "2px", "3px", "4px"]);
});

// The designer's canvas draws the page itself (WYSIWYG, 2026-12-02): it gets the whole page.css - the author's rules and
// the designer's block, as the page and the preview get them - kept inside the canvas, so the designer around it is untouched.
test("the canvas gets the whole page.css, kept inside the canvas", () => {
  const styles = new PageStyles(authors);
  styles.set("d4", "marginTop", "6px");
  styles.set(null, "marginTop", "2px");
  const within = styles.within(".page-canvas");
  assert.ok(within.startsWith("@scope (.page-canvas) {"), "every rule is kept to the canvas");
  assert.ok(within.trimEnd().endsWith("}"));
  assert.ok(within.includes(authors), "the author's rules as written");
  assert.match(within, /\.bpm-page-root \[data-bpm-id="d4"\] \{[^}]*margin-top: 6px/);
  assert.match(within, /\.bpm-page-root \{[^}]*margin-top: 2px/);
});

test("a module's shared stylesheet stays first on the canvas, outside the scope where CSS would drop it (SDK 1.17)", () => {
  const shared = '@import url("/processes/styles/Inventory/trade.css");';
  const within = new PageStyles(`/* shared look */\n${shared}\n\n${authors}`).within(".page-canvas");
  assert.ok(within.startsWith(`${shared}\n@scope (.page-canvas) {`), within);
  assert.equal(within.split("@import").length, 2, "imported once");
  assert.ok(within.includes(authors));
});

test("a page without page.css gives the canvas nothing but an empty scope", () => {
  assert.equal(new PageStyles(null).within(".page-canvas").replace(/\s+/g, " ").trim(), "@scope (.page-canvas) { }");
});

test("a module's shared stylesheet imported at the top of page.css stays first when the designer saves (SDK 1.17)", () => {
  const shared = '@import url("/processes/styles/Inventory/trade.css");';
  const styles = new PageStyles(`${shared}\n\n${authors}`);
  styles.set("e5", "marginTop", "4px");
  assert.ok(styles.toString().startsWith(shared), "an @import works only before every rule");
});

// An element taken off the page (its field deleted, or removed) takes its rule with it (owner, 2026-12-02: nothing left that
// the next developer must make sense of, or that a new element would take over).
test("an element taken off the page takes its rule out of the block; the author's CSS stays as written", () => {
  const text = `${authors}\n\n/* bpm:designer begin */\n.bpm-page-root [data-bpm-id="g1"] { margin-top: 4px; cursor: pointer; }\n.bpm-page-root [data-bpm-id="h2"] { color: red; }\n/* bpm:designer end */\n`;
  const styles = new PageStyles(text);
  assert.ok(styles.has("g1"));
  styles.drop("g1");
  assert.ok(!styles.has("g1"));
  const written = styles.toString();
  assert.doesNotMatch(written, /g1|cursor/, "the rule goes with its hand-written declarations");
  assert.match(written, /data-bpm-id="h2"/);
  styles.drop("h2");
  assert.equal(styles.toString().trim(), authors, "no rule left: no block, the author's text as it was");
});

test("a new element's style id is not one already taken", () => {
  const taken = new Set();
  for (let i = 0; i < 200; i++) {
    const id = newStyleId((x) => taken.has(x));
    assert.ok(!taken.has(id), `${id} given twice`);
    taken.add(id);
  }
});

test("a slider's amount and its value go back and forth", () => {
  for (const key of ["marginTop", "paddingLeft"]) {
    const value = scaled(key, 3);
    assert.equal(amountOf(value), 3, `${key}: ${value}`);
  }
});
