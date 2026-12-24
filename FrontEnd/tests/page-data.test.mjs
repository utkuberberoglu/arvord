// What a process page reads from its process code (SDK 1.17, FrontEnd/CLAUDE.md "What process pages get for the trade
// package"): a state in a list cell ({ text, tone, detail }, the tone one of eight, drawn as the product's pill), a row that
// opens onto a table of its own ({ columns, labels, rows, empty }), the address of a button that starts another process
// filled from a row or from the page (task.html?template=&fill=, back to the page when it ends at its start), a list's
// words when its command fails, and a Dropdown's chosen record ({ id, text }; 2026-12-04: a grid's Dropdown column too).
import { test } from "node:test";
import assert from "node:assert/strict";
import { cellState, listFailure, numberText, referenceOf, startHref, toneStatus, treeTable } from "../js/page-data.js";

test("each tone is drawn as one of the product's pills; draft is its own", () => {
  assert.equal(toneStatus("draft"), "draft");
  assert.equal(toneStatus("waiting"), "pending");
  assert.equal(toneStatus("warning"), "pending");
  assert.equal(toneStatus("open"), "running");
  assert.equal(toneStatus("part"), "running");
  assert.equal(toneStatus("done"), "completed");
  assert.equal(toneStatus("stopped"), "cancelled");
  assert.equal(toneStatus("problem"), "overdue");
  assert.equal(toneStatus("Waiting"), "pending", "the tone's name in any case");
  assert.equal(toneStatus("purple"), "", "an unknown tone: the plain pill");
  assert.equal(toneStatus(null), "");
});

test("a state is a cell value with a word and a tone; its second line only when it says something", () => {
  assert.deepEqual(cellState({ text: "Waiting for approval", tone: "waiting", detail: "Approve · waits for Priya Nair" }),
    { text: "Waiting for approval", tone: "waiting", detail: "Approve · waits for Priya Nair" });
  assert.deepEqual(cellState({ text: "Closed", tone: "done", detail: null }), { text: "Closed", tone: "done", detail: null });
  assert.deepEqual(cellState({ text: "Low", tone: "warning", detail: "" }), { text: "Low", tone: "warning", detail: null });
});

test("any other cell value is not a state and is drawn as before", () => {
  assert.equal(cellState("Waiting"), null);
  assert.equal(cellState(12), null);
  assert.equal(cellState(null), null);
  assert.equal(cellState([{ text: "a", tone: "done" }]), null);
  assert.equal(cellState({ id: "f1", name: "desk.jpg", url: "/api/Files/content/x" }), null, "a file");
  assert.equal(cellState({ text: "No tone" }), null);
});

test("the rows under a row may be a table of their own, with its columns, headings and empty words", () => {
  const own = treeTable({
    columns: ["No", "Started"],
    labels: ["Count", "Started"],
    rows: [{ no: 1058, started: "2026-11-23" }, "not a row"],
    empty: "No counts yet.",
  });
  assert.deepEqual(own, {
    columns: ["No", "Started"],
    labels: ["Count", "Started"],
    rows: [{ no: 1058, started: "2026-11-23" }],
    empty: "No counts yet.",
  });
  assert.deepEqual(treeTable({ columns: ["No"], rows: [] }), { columns: ["No"], labels: [], rows: [], empty: null });
});

test("plain rows, or anything without columns and rows, are not a table of their own", () => {
  assert.equal(treeTable([{ id: "1" }]), null);
  assert.equal(treeTable({ rows: [] }), null);
  assert.equal(treeTable({ columns: ["No"] }), null);
  assert.equal(treeTable(null), null);
});

test("a start button's address fills the new form from its source, a table's column as one row, and comes back", () => {
  const values = { code: "DK-140", qty: 4, empty: null };
  const href = startHref(
    {
      label: "Count",
      processId: "11111111-1111-1111-1111-111111111111",
      when: null,
      fills: [
        { fieldId: "f-item", columnId: null, from: "code" },
        { fieldId: "f-lines", columnId: "c-item", from: "code" },
        { fieldId: "f-lines", columnId: "c-qty", from: "qty" },
        { fieldId: "f-note", columnId: null, from: "empty" },
      ],
    },
    (from) => values[from],
  );
  assert.ok(href.startsWith("task.html?"));
  const query = new URLSearchParams(href.slice("task.html?".length));
  assert.equal(query.get("template"), "11111111-1111-1111-1111-111111111111");
  assert.equal(query.get("back"), "1", "a form that ends at its start goes back to the page that opened it");
  assert.deepEqual(JSON.parse(query.get("fill") ?? ""), { "f-item": "DK-140", "f-lines": [{ "c-item": "DK-140", "c-qty": 4 }] },
    "an empty value is left out");
});

test("a start button with nothing to fill opens the empty form", () => {
  const query = new URLSearchParams(startHref({ label: "New item", processId: "p1", when: null, fills: [] }, () => null).slice(10));
  assert.equal(query.get("fill"), "{}");
});

test("a list that could not be read says why in one sentence", () => {
  assert.equal(listFailure("Cannot reach the server."), "The list could not be read: Cannot reach the server.");
  assert.equal(listFailure("the server did not answer"), "The list could not be read: the server did not answer.");
});

test("numbers read as lists show them", () => {
  assert.equal(numberText(5200), "5,200");
  assert.equal(numberText(1622.4), "1,622.4");
  assert.equal(numberText(0.15), "0.15");
});

test("a Dropdown's value - a field's or a grid cell's - is a chosen record; text typed or pasted is none", () => {
  assert.deepEqual(referenceOf({ id: "a1", text: "Acme" }), { id: "a1", text: "Acme" });
  assert.deepEqual(referenceOf({ id: "a1" }), { id: "a1", text: "" }, "a record whose text is missing still holds its Id");
  assert.equal(referenceOf("Acme"), null, "text alone");
  assert.equal(referenceOf(null), null);
  assert.equal(referenceOf(12), null);
  assert.equal(referenceOf({ text: "Acme" }), null, "no Id");
  assert.equal(referenceOf({ text: "Waiting", tone: "waiting" }), null, "a list cell's state");
  assert.equal(referenceOf([{ id: "a1", text: "Acme" }]), null, "rows");
});
