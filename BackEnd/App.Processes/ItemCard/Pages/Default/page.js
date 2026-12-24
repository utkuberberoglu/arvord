// Item: the record page (EXPERIENCE.md "Item"). The closed sections read their values back after their titles - the "card"
// command works the summaries out from what is typed, asked again only when those values changed (the page is drawn again
// after every change). "Remove from use" asks first in the product's confirm bar; only "Remove from use" there sets the
// value Save reads, so saving without confirming keeps the item in use. Where it cannot be removed the line says why and
// there is no box. Nothing is decided here: page.js draws what the process code answers.
const SUMMARIES = { stock: "stock", price: "price", recipes: "recipes", alternates: "alternates", suppliers: "suppliers", brand: "brand" };
const READ = ["ItemCode", "Unit", "Tracking", "LotPrefix", "ShelfLifeDays", "ReorderLevels", "Barcodes", "OtherUnits", "TaxRate", "Prices",
  "WeightKg", "LengthMm", "WidthMm", "HeightMm", "Recipes", "Alternates", "Suppliers", "Brand", "Model", "Documents"];

let latest = null; // the page drawn last
let known = null; // { key, card }: the card for these values
let asking = null; // the key whose card is being asked for
let confirming = false; // "Remove from use" ticked, not confirmed yet
let code = null; // the code the confirmation is about

// What the card depends on (a file by its Id only: its link changes with every answer).
function keyOf(page) {
  return JSON.stringify(READ.map((name) => page.field(name)?.value ?? null), (key, value) => (key === "url" ? undefined : value));
}

export default function (page) {
  latest = page;
  const now = page.field("ItemCode")?.value ?? null;
  if (now !== code) {
    code = now;
    confirming = false;
  }
  wire(page);
  if (known) draw(page, known.card);
  const key = keyOf(page);
  if (known?.key === key || asking === key) return;
  asking = key;
  page.command("card")
    .then((card) => {
      known = { key, card };
      if (latest && latest.root.isConnected && keyOf(latest) === key) draw(latest, card);
    })
    .catch(() => {})
    .finally(() => {
      if (asking === key) asking = null;
    });
}

function draw(page, card) {
  for (const [id, name] of Object.entries(SUMMARIES)) {
    const section = page.section(id);
    const title = section?.element.querySelector(".bpm-section-title");
    if (!title) continue;
    let summary = title.querySelector(".trade-fold-summary");
    if (!summary) {
      summary = document.createElement("span");
      summary.className = "trade-fold-summary";
      title.append(summary);
    }
    summary.textContent = card.summaries?.[name] ?? "";
    if (card.problems?.[name]) section.collapse(false); // a value Save would refuse: open, and the summary says why
  }

  const real = page.field("RemoveFromUse");
  const removed = card.removed === true && real?.value === true;
  const caption = page.field("ItemName")?.element.querySelector(".field > span");
  caption?.querySelector("[data-removed]")?.remove();
  if (removed && caption) {
    const pill = document.createElement("bpm-status");
    pill.setAttribute("tone", "stopped");
    pill.dataset.removed = "";
    pill.textContent = "Removed from use";
    caption.append(" ", pill);
  }

  const block = page.root.querySelector("[data-item-remove]");
  if (!block) return;
  block.hidden = card.exists !== true;
  const box = block.querySelector('input[name="item-remove-from-use"]');
  const problem = block.querySelector("[data-remove-problem]");
  const bar = block.querySelector("[data-remove-confirm]");
  const cannot = !card.removed && typeof card.problem === "string" && card.problem !== "";
  box.closest("label").hidden = cannot;
  problem.hidden = !cannot;
  problem.textContent = cannot ? card.problem : "";
  box.checked = real?.value === true || confirming;
  bar.hidden = !(confirming && real?.value !== true && !cannot);
  bar.querySelector("[data-remove-text]").textContent = card.confirm ?? "";
}

// The box people tick and the confirm bar (the page is new on every draw: wired each time).
function wire(page) {
  const block = page.root.querySelector("[data-item-remove]");
  const box = block?.querySelector('input[name="item-remove-from-use"]');
  const real = page.field("RemoveFromUse");
  if (!block || !box || !real || block.dataset.wired) return;
  block.dataset.wired = "1";
  const bar = block.querySelector("[data-remove-confirm]");
  box.addEventListener("change", (event) => {
    event.stopPropagation(); // nothing is sent until it is confirmed
    if (box.checked && known?.card.removed) {
      real.value = true; // a removed item ticked again stays removed
    } else if (box.checked) {
      confirming = true;
      bar.hidden = false;
      bar.querySelector("[data-remove-keep]")?.focus();
    } else {
      confirming = false;
      bar.hidden = true;
      if (real.value === true) real.value = false; // unticked: kept in use, or put back
    }
  });
  bar.querySelector("[data-remove-keep]")?.addEventListener("click", () => {
    confirming = false;
    box.checked = false;
    bar.hidden = true;
  });
  bar.querySelector("[data-remove-yes]")?.addEventListener("click", () => {
    confirming = false;
    bar.hidden = true;
    real.value = true;
  });
}
