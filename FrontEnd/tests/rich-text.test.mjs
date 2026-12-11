// The work tracker's rich text (FrontEnd/CLAUDE.md "Rich text"; the backend's RichText is the reference): a ticket's
// description and comments are a document of our own - {"v":1,"blocks":[...]} - or plain text (paragraphs apart by an empty
// line, a new line a line break, <@Id> a mention), and every reader takes both. What a document holds - mentions, words - is
// found wherever it sits (a table, a list, a code block). A DOM (the editor's surface, pasted HTML) is read back keeping only
// what the format allows. Node has no DOM: fromDom is given a few nodes of its own shape (DomNode); render, which builds a
// real DOM, is not tested here.
import { test } from "node:test";
import assert from "node:assert/strict";
import { filesOf, fromDom, isDocument, isEmpty, mentionsOf, parse, plainOf, serialize } from "../js/rich-text.js";

const AYSE = "11111111-1111-1111-1111-111111111111";
const CAN = "22222222-2222-2222-2222-222222222222";
const PICTURE = "33333333-3333-3333-3333-333333333333";
const names = [{ id: AYSE, name: "Ayşe Kaya" }, { id: CAN, name: "Can Demir" }];

// DOM nodes as fromDom reads them: an element's name, attributes and children; a text's value.
const text = (value) => ({ nodeType: 3, nodeValue: value, childNodes: [] });
const el = (name, attributes = {}, ...children) => ({
  nodeType: 1,
  nodeValue: null,
  localName: name,
  getAttribute: (key) => (Object.hasOwn(attributes, key) ? attributes[key] : null),
  childNodes: children.map((child) => (typeof child === "string" ? text(child) : child)),
});
const root = (...children) => el("div", {}, ...children);
const paragraph = (...content) => ({ type: "paragraph", content });

test("a plain text reads as paragraphs, line breaks and mentions", () => {
  const doc = parse(`First line\nsecond line <@${AYSE.toUpperCase()}>\n  \nAnother paragraph\n\n\n`);
  assert.deepEqual(doc, {
    v: 1,
    blocks: [
      paragraph({ text: "First line" }, { br: true }, { text: "second line " }, { mention: AYSE }),
      paragraph({ text: "Another paragraph" }),
    ],
  });
  assert.equal(isDocument(`Plain <@${AYSE}>`), false);
  assert.equal(plainOf(doc, names), "First line\nsecond line @Ayşe Kaya\nAnother paragraph");
});

test("nothing written is empty, a stored nothing too", () => {
  assert.equal(isEmpty(parse(null)), true);
  assert.equal(isEmpty(parse("")), true);
  assert.equal(isEmpty(parse("  \n  ")), true);
  assert.equal(isEmpty(parse("words")), false);
  assert.equal(isEmpty(parse(`<@${CAN}>`)), false);
});

test("a document is written and read back as it was", () => {
  const doc = {
    v: 1,
    blocks: [
      { type: "heading", level: 2, content: [{ text: "Plan" }] },
      paragraph({ text: "Use " }, { text: "bold", marks: ["b", "i"] }, { text: " and " }, { text: "a link", link: "https://example.com/a" }, { br: true }, { mention: CAN }),
      { type: "list", style: "check", items: [{ checked: true, blocks: [paragraph({ text: "done" })] }, { checked: false, blocks: [paragraph({ text: "open" })] }] },
      { type: "list", style: "number", items: [{ blocks: [paragraph({ text: "first" }), { type: "list", style: "bullet", items: [{ blocks: [paragraph({ text: "inner" })] }] }] }] },
      { type: "quote", blocks: [paragraph({ text: "said" })] },
      { type: "code", lang: "ts", text: "const a = 1;\nconst b = 2;" },
      { type: "panel", tone: "warning", blocks: [paragraph({ text: "careful" })] },
      { type: "rule" },
      { type: "table", header: true, rows: [[{ blocks: [paragraph({ text: "Name" })] }, { blocks: [] }], [{ blocks: [paragraph({ text: "x" })] }, { blocks: [paragraph({ text: "y" })] }]] },
      { type: "image", file: PICTURE },
    ],
  };
  const stored = serialize(doc);
  assert.equal(isDocument(stored), true);
  assert.deepEqual(parse(stored), doc);
  assert.equal(serialize(parse(stored)), stored, "written again, it is the same text");
  assert.deepEqual(filesOf(parse(stored)), [PICTURE]);
});

test("a document's marks are written in one order and a bullet list's items carry no tick", () => {
  const stored = serialize({ v: 1, blocks: [paragraph({ text: "x", marks: ["u", "b"] }), { type: "list", style: "bullet", items: [{ checked: true, blocks: [] }] }] });
  assert.match(stored, /"marks":\["b","u"\]/);
  assert.doesNotMatch(stored, /checked/);
});

test("what is not ours is read as plain text, what is ours and unknown is left out", () => {
  assert.deepEqual(parse('{"v":1, broken').blocks, [paragraph({ text: '{"v":1, broken' })]);
  const odd = parse(JSON.stringify({ v: 1, blocks: [{ type: "video", src: "x" }, paragraph({ text: "kept", link: "javascript:alert(1)" })] }));
  assert.deepEqual(odd.blocks, [paragraph({ text: "kept" })]);
});

test("mentions are found wherever they sit: in a table, in a list", () => {
  const doc = {
    v: 1,
    blocks: [
      { type: "table", header: false, rows: [[{ blocks: [paragraph({ text: "owner " }, { mention: AYSE })] }]] },
      { type: "list", style: "bullet", items: [{ blocks: [paragraph({ text: "ask " }, { mention: CAN }, { mention: AYSE })] }] },
    ],
  };
  assert.deepEqual(mentionsOf(doc).sort(), [AYSE, CAN].sort());
  assert.deepEqual(mentionsOf(parse(`Hi <@${CAN}>`)), [CAN]);
});

test("the words of a text include a table's and a code block's", () => {
  const doc = parse(serialize({
    v: 1,
    blocks: [
      { type: "table", header: true, rows: [[{ blocks: [paragraph({ text: "Alpha" })] }], [{ blocks: [paragraph({ text: "Omega" })] }]] },
      { type: "code", text: "let beta = 1;" },
      { type: "panel", tone: "info", blocks: [paragraph({ text: "gamma " }, { mention: AYSE })] },
      { type: "image", file: PICTURE },
      { type: "rule" },
    ],
  }));
  assert.equal(plainOf(doc, names), "Alpha\nOmega\nlet beta = 1;\ngamma @Ayşe Kaya");
  assert.equal(plainOf(parse(`<@${CAN}>`), []), "@Unknown");
});

test("only what the format allows is kept from a DOM", () => {
  const doc = fromDom(root(
    el("h2", { style: "color: red" }, "Plan"),
    el("p", { style: "font-size: 40px", class: "big" }, "Use ", el("b", {}, "bold"), ", ", el("i", {}, "italic"), ", ",
      el("s", {}, "struck"), ", ", el("u", {}, "under"), " and ", el("code", {}, "x()"), "."),
    el("script", {}, "alert(1)"),
    el("p", {}, el("a", { href: "javascript:alert(1)" }, "click"), " ", el("a", { href: "https://example.com", onclick: "steal()" }, "site")),
    el("ul", {}, el("li", {}, "one"), el("li", {}, "two")),
    el("table", {}, el("tbody", {},
      el("tr", {}, el("th", {}, "Who")),
      el("tr", {}, el("td", {}, el("span", { "data-mention": AYSE, contenteditable: "false", class: "mention" }, "@Ayşe Kaya"))))),
    el("style", {}, "p { color: red }"),
    el("custom-thing", { style: "x" }, el("p", {}, "inside")),
  ));
  assert.deepEqual(doc.blocks, [
    { type: "heading", level: 2, content: [{ text: "Plan" }] },
    paragraph({ text: "Use " }, { text: "bold", marks: ["b"] }, { text: ", " }, { text: "italic", marks: ["i"] }, { text: ", " },
      { text: "struck", marks: ["s"] }, { text: ", " }, { text: "under", marks: ["u"] }, { text: " and " }, { text: "x()", marks: ["code"] }, { text: "." }),
    paragraph({ text: "click " }, { text: "site", link: "https://example.com" }),
    { type: "list", style: "bullet", items: [{ blocks: [paragraph({ text: "one" })] }, { blocks: [paragraph({ text: "two" })] }] },
    { type: "table", header: true, rows: [[{ blocks: [paragraph({ text: "Who" })] }], [{ blocks: [paragraph({ mention: AYSE })] }]] },
    paragraph({ text: "inside" }),
  ]);
  const stored = serialize(doc);
  // Nothing of the style attributes, the classes, the script, the handler or the unsafe link is in it ("style" is not looked
  // for: a list's own key in the format is "style": "bullet").
  assert.doesNotMatch(stored, /alert|javascript|font-size|big|steal|color/);
});

test("the editor's own blocks are read back: a check list, a code block, a panel, a picture", () => {
  const doc = fromDom(root(
    el("ul", { "data-list": "check" }, el("li", { "data-checked": "true" }, "done"), el("li", { "data-checked": "false" }, "open", el("br"))),
    el("pre", { "data-lang": "TS" }, "a\nb\n\n"),
    el("div", { "data-tone": "success", role: "note" }, el("p", {}, "fine")),
    el("figure", { "data-file": PICTURE, contenteditable: "false" }, el("img", { src: "x" })),
    el("div", { "data-file": CAN, class: "rich-image is-missing" }, "Image removed"),
    el("p", {}, el("br")),
  ), { keepFile: (id) => id === PICTURE });
  assert.deepEqual(doc.blocks, [
    { type: "list", style: "check", items: [{ checked: true, blocks: [paragraph({ text: "done" })] }, { checked: false, blocks: [paragraph({ text: "open" })] }] },
    { type: "code", lang: "ts", text: "a\nb\n" },
    { type: "panel", tone: "success", blocks: [paragraph({ text: "fine" })] },
    { type: "image", file: PICTURE },
  ]);
});

test("pasted HTML: white space as a page shows it, a word processor's styles as marks", () => {
  const doc = fromDom(root(
    el("b", { style: "font-weight:normal", id: "docs-internal" },
      el("p", {}, el("span", { style: "font-weight:700" }, "Bold"), el("span", {}, "  plain\n  words ")),
      el("p", {}, el("span", { style: "font-style:italic;text-decoration:underline" }, "slanted"))),
    el("ul", {}, el("li", {}, el("input", { type: "checkbox", checked: "" }), " task"), el("ul", {}, el("li", {}, "nested"))),
  ), { pasted: true });
  assert.deepEqual(doc.blocks, [
    paragraph({ text: "Bold", marks: ["b"] }, { text: " plain words" }),
    paragraph({ text: "slanted", marks: ["i", "u"] }),
    { type: "list", style: "check", items: [{ checked: true, blocks: [paragraph({ text: "task" }), { type: "list", style: "bullet", items: [{ blocks: [paragraph({ text: "nested" })] }] }] }] },
  ]);
});

test("a text never nests deeper than the backend takes", () => {
  let inner = el("p", {}, "deep");
  for (let i = 0; i < 9; i++) inner = el("blockquote", {}, inner);
  const doc = fromDom(root(inner));
  let depth = 0;
  for (let blocks = doc.blocks; blocks.length > 0; blocks = blocks[0].blocks ?? []) depth++;
  assert.ok(depth <= 6, `nested ${depth} levels`);
  assert.equal(plainOf(doc), "deep");
});
