// Taxes: the list and the small form it edits, in the product's dialog - the Warehouses page's shape (EXPERIENCE.md
// "Warehouses", "Warehouse dialog"). The search fills the list again 300 ms after it changed. "New tax" and a row's Edit open the
// dialog with what the "tax" command answers (a row's Edit link would open this page with the tax filled: the same dialog then
// opens by itself); Save runs the "save" command, closes the dialog and fills the list again; Cancel or Esc closes it without
// saving. "Remove from use" asks first in the product's confirm bar. Nothing is decided here: page.js draws what the process code
// answers (the sentence about documents that use the tax included).
const FIELDS = ["TaxName", "Rate"];

const message = (error) => (error instanceof Error ? error.message : String(error));

// The tax a row's Edit link carries (task.html?template=…&fill={"<field>":"<id>"}).
function idOf(href) {
  try {
    const fill = JSON.parse(new URL(href, window.location.href).searchParams.get("fill") ?? "{}");
    const id = Object.values(fill)[0];
    return typeof id === "string" && id !== "" ? id : null;
  } catch {
    return null;
  }
}

export default function (page) {
  const root = page.root;
  const dialog = root.querySelector("[data-tax-dialog]");
  if (!dialog || dialog.dataset.wired) return;
  dialog.dataset.wired = "1";
  const said = root.querySelector("[data-tax-said]");
  const error = dialog.querySelector("[data-tax-error]");
  const note = dialog.querySelector("[data-tax-note]");
  const save = dialog.querySelector("[data-tax-save]");
  const removal = dialog.querySelector("[data-tax-remove]");
  const box = removal.querySelector('input[name="tax-remove-from-use"]');
  const bar = removal.querySelector("[data-remove-confirm]");
  let editing = null; // the tax in the dialog (null: a new one)
  let confirmed = false; // "Remove from use" confirmed
  let timer = 0;

  const set = (name, value) => {
    const field = page.field(name);
    if (field) field.value = value;
  };
  const tell = (text) => {
    said.textContent = text ?? "";
    said.hidden = !text;
  };

  page.field("Search")?.element.addEventListener("change", () => {
    window.clearTimeout(timer);
    timer = window.setTimeout(() => page.refreshLists(), 300);
  });
  root.querySelector("[data-new-tax]")?.addEventListener("click", () => void open(null));
  root.addEventListener("click", (event) => {
    const link = event.target instanceof Element ? event.target.closest('a.tree-link[data-action="Edit"]') : null;
    const id = link ? idOf(link.href) : null;
    if (!id) return;
    event.preventDefault();
    void open(id);
  });

  async function open(id) {
    tell(null);
    error.hidden = true;
    let info;
    try {
      info = await page.command("tax", id ? { id } : {});
    } catch (failure) {
      tell(message(failure));
      return;
    }
    editing = info.found ? info.id : null;
    dialog.querySelector("[data-tax-title]").textContent = info.found ? info.name : "New tax";
    set("TaxName", info.found ? info.name : null);
    set("Rate", info.found ? info.rate : null);
    note.textContent = info.note ?? "";
    note.hidden = !info.note;
    confirmed = false;
    removal.hidden = !info.found;
    box.checked = false;
    bar.hidden = true;
    bar.querySelector("[data-remove-text]").textContent = info.confirm ?? "";
    if (!dialog.open) dialog.showModal();
    page.field("TaxName")?.element.querySelector("input")?.focus();
  }

  function closed() {
    editing = null;
    confirmed = false;
    set("Tax", null);
    for (const name of FIELDS) set(name, null);
  }

  dialog.addEventListener("close", closed);
  dialog.querySelector("[data-tax-cancel]").addEventListener("click", () => dialog.close());
  save.addEventListener("click", async () => {
    error.hidden = true;
    save.disabled = true;
    try {
      const text = await page.command("save", { id: editing, remove: confirmed });
      dialog.close();
      tell(text);
      page.refreshLists();
    } catch (failure) {
      error.textContent = message(failure);
      error.hidden = false;
    } finally {
      save.disabled = false;
    }
  });

  box.addEventListener("change", (event) => {
    event.stopPropagation(); // nothing is sent until it is confirmed
    confirmed = false;
    bar.hidden = !box.checked;
    if (box.checked) bar.querySelector("[data-remove-keep]")?.focus();
  });
  bar.querySelector("[data-remove-keep]").addEventListener("click", () => {
    box.checked = false;
    bar.hidden = true;
  });
  bar.querySelector("[data-remove-yes]").addEventListener("click", () => {
    confirmed = true;
    bar.hidden = true;
  });

  // Opened by a row's Edit link: the tax is filled.
  const filled = page.field("Tax")?.value;
  if (typeof filled === "string" && filled !== "") void open(filled);
}
