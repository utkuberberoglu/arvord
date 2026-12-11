// Company: draws what the process code worked out in its read-only "summary" command - nothing is decided here: each closed
// section's values read back in its title, and Remove from use, the package's one way (as Item and Warehouses): the box people
// tick asks first in the product's confirm bar with what removing touches; only "Remove from use" there sets the value Save
// reads, so saving without confirming keeps the company in use. Where it cannot go (our own company) the line says why and
// there is no box; a removed company shows "Removed from use" by its name and is put back by unticking. The page is drawn
// again after every change (the code shows our own company as what it is), and this runs again with it: one "summary" per
// drawing.
const SECTIONS = { "company-contacts": "contacts", "company-addresses": "addresses", "company-terms": "terms", "company-registration": "registration" };

let removed = false; // the company on the page is removed from use (the last summary said so)
let confirming = false; // "Remove from use" ticked, not confirmed yet
let code = null; // the code the confirmation is about

export default function (page) {
  const now = page.field("CompanyCode")?.value ?? null;
  if (now !== code) {
    code = now;
    confirming = false;
  }
  wire(page);
  void draw(page);
}

async function draw(page) {
  let summary;
  try {
    summary = await page.command("summary");
  } catch {
    return; // the page and its form still work without it
  }
  if (!summary || !page.root.isConnected) return;
  for (const [id, key] of Object.entries(SECTIONS)) foldSummary(page.root.querySelector(`#${id}`), summary[key]);
  removal(page, summary.removal);
}

// A closed section's title reads what it holds back ("3 · Laura Chen is the main contact").
function foldSummary(section, text) {
  const title = section?.querySelector(".bpm-section-title");
  if (!title) return;
  let span = title.querySelector(".trade-fold-summary");
  if (!span) {
    span = document.createElement("span");
    span.className = "trade-fold-summary";
    title.append(span);
  }
  span.textContent = text ?? "";
}

// Remove from use, for a company already saved (info null: a new one has nothing to remove).
function removal(page, info) {
  const real = page.field("RemoveFromUse");
  removed = info?.removed === true;
  const caption = page.field("CompanyName")?.element.querySelector(".field > span");
  caption?.querySelector("[data-removed]")?.remove();
  if (removed && real?.value === true && caption) {
    const pill = document.createElement("bpm-status");
    pill.setAttribute("tone", "stopped");
    pill.dataset.removed = "";
    pill.textContent = "Removed from use";
    caption.append(" ", pill);
  }

  const block = page.root.querySelector("[data-company-remove]");
  if (!block) return;
  block.hidden = !info;
  if (!info) return;
  const box = block.querySelector('input[name="company-remove-from-use"]');
  const problem = block.querySelector("[data-remove-problem]");
  const bar = block.querySelector("[data-remove-confirm]");
  const cannot = !removed && typeof info.problem === "string" && info.problem !== "";
  box.closest("label").hidden = cannot;
  problem.hidden = !cannot;
  problem.textContent = cannot ? info.problem : "";
  box.checked = real?.value === true || confirming;
  bar.hidden = !(confirming && real?.value !== true && !cannot);
  bar.querySelector("[data-remove-text]").textContent = info.confirm ?? "";
}

// The box people tick and the confirm bar (the page is new on every draw: wired each time).
function wire(page) {
  const block = page.root.querySelector("[data-company-remove]");
  const box = block?.querySelector('input[name="company-remove-from-use"]');
  const real = page.field("RemoveFromUse");
  if (!block || !box || !real || block.dataset.wired) return;
  block.dataset.wired = "1";
  const bar = block.querySelector("[data-remove-confirm]");
  box.addEventListener("change", (event) => {
    event.stopPropagation(); // nothing is sent until it is confirmed
    if (box.checked && removed) {
      real.value = true; // a removed company ticked again stays removed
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
