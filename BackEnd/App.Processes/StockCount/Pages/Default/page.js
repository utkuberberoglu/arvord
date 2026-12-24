// Count: the count sheet (EXPERIENCE.md "Count"). The "sheet" command says which step this is, its sentence, which lines
// differ and which were left empty, and the sheet's facts; this only draws them: the step's sentence for the person who acts,
// the lines that differ amber and the empty ones muted, "Lines · Counted · Differ" under the sheet while it is counted, and
// for the approver the change in one line and, for the one who approves, "Only lines that differ" (a box of this page alone -
// nothing is sent; not on the Count step at all). The
// command is asked again only when the warehouse or the sheet changed (the page is drawn again after every change).
let latest = null; // the page drawn last
let known = null; // { key, sheet }
let asking = null;
let onlyDiffer = true; // the approver's box: ticked at first

function keyOf(page) {
  return JSON.stringify([page.field("Warehouse")?.value ?? null, page.field("Lines")?.value ?? null]);
}

export default function (page) {
  latest = page;
  wire(page);
  if (known) draw(page, known.sheet);
  const key = keyOf(page);
  if (known?.key === key || asking === key) return;
  asking = key;
  page.command("sheet")
    .then((sheet) => {
      known = { key, sheet };
      if (latest && latest.root.isConnected && keyOf(latest) === key) draw(latest, sheet);
    })
    .catch(() => {})
    .finally(() => {
      if (asking === key) asking = null;
    });
}

function draw(page, sheet) {
  const root = page.root;
  const approving = sheet.step === "approve";

  const sentence = root.querySelector("[data-count-sentence]");
  if (sentence) {
    sentence.textContent = page.canAct && sheet.sentence ? sheet.sentence : "";
    sentence.hidden = !(page.canAct && sheet.sentence);
  }

  const differs = new Set(sheet.differs ?? []);
  const uncounted = new Set(sheet.uncounted ?? []);
  // "Only lines that differ" is the approver's: the page leaves it out of the Count step (data-bpm-hide) and shows it to the
  // person who approves; whoever only reads the count sees every line.
  const choosing = approving && page.canAct;
  const box = root.querySelector("[data-only-differ]");
  if (box) {
    box.hidden = !choosing;
    box.querySelector("input").checked = onlyDiffer;
  }
  const table = page.field("Lines")?.element.querySelector("table");
  table?.classList.add("trade-lines");
  const hide = choosing && onlyDiffer && differs.size > 0;
  (table ? [...table.querySelectorAll("tbody tr[data-row]")] : []).forEach((tr, index) => {
    tr.classList.toggle("is-attention", differs.has(index));
    tr.classList.toggle("is-finished", uncounted.has(index));
    tr.hidden = hide && !differs.has(index);
  });

  facts(root.querySelector("[data-count-facts]"), approving ? [] : [["Lines", sheet.lines], ["Counted", sheet.counted], ["Differ", sheet.differ]]);
  facts(root.querySelector("[data-count-change]"), approving
    ? [["Counted", `${sheet.counted} of ${sheet.lines} line${sheet.lines === 1 ? "" : "s"}`], ["Differ", sheet.differ], ...(sheet.change ? [["Change", sheet.change]] : [])]
    : []);
}

// The product's facts line (dl.meta): a label over each value; hidden when there is nothing to say.
function facts(list, pairs) {
  if (!list) return;
  list.replaceChildren(...pairs.map(([label, value]) => {
    const item = document.createElement("div");
    const term = document.createElement("dt");
    term.textContent = label;
    const said = document.createElement("dd");
    said.textContent = String(value ?? "");
    item.append(term, said);
    return item;
  }));
  list.hidden = pairs.length === 0;
}

function wire(page) {
  const input = page.root.querySelector("[data-only-differ] input");
  if (!input || input.dataset.wired) return;
  input.dataset.wired = "1";
  input.addEventListener("change", (event) => {
    event.stopPropagation(); // a view of this page: nothing is sent
    onlyDiffer = input.checked;
    if (known) draw(page, known.sheet);
  });
}
