// Warehouses: the list and the small form it edits, in the product's dialog (EXPERIENCE.md "Warehouses", "Warehouse dialog").
// The search fills the list again 300 ms after it changed. "New warehouse" and a row's Edit open the dialog with what the
// "warehouse" command answers (a row's Edit link would open this page with the warehouse filled: the same dialog then opens by
// itself); Save runs the "save" command, closes the dialog and fills the list again; Cancel or Esc closes it without saving.
// "Remove from use" asks first in the product's confirm bar; where the warehouse cannot go, the line says why and there is no
// box. Nothing is decided here: page.js draws what the process code answers.
const FIELDS = ["WarehouseName", "WarehouseType", "IsDefault", "Street", "City", "PostalCode", "Region", "Country"];

const message = (error) => (error instanceof Error ? error.message : String(error));

// The warehouse a row's Edit link carries (task.html?template=…&fill={"<field>":"<id>"}).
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
  const dialog = root.querySelector("[data-warehouse-dialog]");
  if (!dialog || dialog.dataset.wired) return;
  dialog.dataset.wired = "1";
  const said = root.querySelector("[data-warehouse-said]");
  const error = dialog.querySelector("[data-warehouse-error]");
  const save = dialog.querySelector("[data-warehouse-save]");
  const removal = dialog.querySelector("[data-warehouse-remove]");
  const box = removal.querySelector('input[name="warehouse-remove-from-use"]');
  const problem = removal.querySelector("[data-remove-problem]");
  const bar = removal.querySelector("[data-remove-confirm]");
  let editing = null; // the warehouse in the dialog (null: a new one)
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
  root.querySelector("[data-new-warehouse]")?.addEventListener("click", () => void open(null));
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
      info = await page.command("warehouse", id ? { id } : {});
    } catch (failure) {
      tell(message(failure));
      return;
    }
    editing = info.found ? info.id : null;
    dialog.querySelector("[data-warehouse-title]").textContent = info.found ? info.name : "New warehouse";
    set("WarehouseName", info.found ? info.name : null);
    set("WarehouseType", info.type ?? null);
    set("IsDefault", info.isDefault === true);
    set("Street", info.street ?? null);
    set("City", info.city ?? null);
    set("PostalCode", info.postalCode ?? null);
    set("Region", info.region ?? null);
    set("Country", info.country ?? null);
    const defaultSaid = dialog.querySelector("[data-default-said]");
    defaultSaid.textContent = info.found && info.isDefault
      ? `${info.name} is the default warehouse: work that names no warehouse uses it.`
      : info.default ? `${info.default} is the default now. Ticking this moves the default here: work that names no warehouse uses it.` : "";
    defaultSaid.hidden = defaultSaid.textContent === "";
    confirmed = false;
    removal.hidden = !info.found;
    const cannot = typeof info.problem === "string" && info.problem !== "";
    box.closest("label").hidden = cannot;
    box.checked = false;
    problem.hidden = !cannot;
    problem.textContent = cannot ? info.problem : "";
    bar.hidden = true;
    bar.querySelector("[data-remove-text]").textContent = info.confirm ?? "";
    if (!dialog.open) dialog.showModal();
    page.field("WarehouseName")?.element.querySelector("input")?.focus();
  }

  function closed() {
    editing = null;
    confirmed = false;
    set("Warehouse", null);
    for (const name of FIELDS) set(name, name === "IsDefault" ? false : null);
  }

  dialog.addEventListener("close", closed);
  dialog.querySelector("[data-warehouse-cancel]").addEventListener("click", () => dialog.close());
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

  // Opened by a row's Edit link: the warehouse is filled.
  const filled = page.field("Warehouse")?.value;
  if (typeof filled === "string" && filled !== "") void open(filled);
}
