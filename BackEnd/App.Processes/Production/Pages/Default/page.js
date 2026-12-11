// Produce, the order (its start): "Your step: ..." for the person who acts, the facts that help choose how many, the short
// parts' lines tinted amber and - when the order cannot be sent - why, with the short parts and their Order buttons. Every
// word and number is the process code's (the read-only command "order"); this only draws them. It runs again each time
// the page is drawn (after every change), so it sets everything from scratch.
export default function (page) {
  const root = page.root;
  const step = root.querySelector("#your-step");
  if (step) step.hidden = !page.canAct;
  page
    .command("order")
    .then((order) => {
      showFacts(root.querySelector("#facts"), order?.facts ?? []);
      const shortCodes = new Set(order?.shortCodes ?? []);
      tintShort(page.field("Parts"), shortCodes);
      const blocked = root.querySelector("#cannot-send");
      const note = root.querySelector("#cannot-send-note");
      const list = blocked?.querySelector("bpm-tree");
      if (blocked && note) {
        note.textContent = order?.problem ?? "";
        blocked.hidden = !order?.problem;
      }
      if (list) list.hidden = shortCodes.size === 0;
    })
    .catch(() => {}); // the page still works; Send says what is wrong
}

// The facts line (the product's .meta: label over value).
function showFacts(list, facts) {
  if (!list) return;
  list.replaceChildren(
    ...facts.map((fact) => {
      const item = document.createElement("div");
      const label = document.createElement("dt");
      label.textContent = fact.label;
      const value = document.createElement("dd");
      value.textContent = fact.value;
      item.append(label, value);
      return item;
    }),
  );
  list.hidden = facts.length === 0;
}

// The lines of "Parts it will take" whose part the code said is short: tinted amber (trade.css, .trade-lines tr.is-attention).
function tintShort(field, codes) {
  const table = field?.element.querySelector("table");
  if (!table) return;
  table.classList.add("trade-lines");
  for (const row of table.querySelectorAll("tbody tr")) {
    const code = row.cells[0]?.textContent?.trim() ?? "";
    row.classList.toggle("is-attention", codes.has(code));
  }
}
