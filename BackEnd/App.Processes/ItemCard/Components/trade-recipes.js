// <trade-recipes> - the item card's recipes: the package's custom component for its Recipes table field (SDK 1.17,
// App.Sdk/web/bpm-component.d.ts; EXPERIENCE.md N12). The table field stays one level: each row is one part of one recipe
// and carries its recipe's name, default, loss % and time per piece; a recipe without parts is a row without a part
// (ItemCard/ItemCardRules.cs -> RecipeRows reads them the same way). This draws them as two of the product's tables: the
// recipes (one default - "Make default" on another -, loss %, time per piece, how many parts) and the chosen recipe's parts
// (a part chosen by code or name, per piece, scrap %, needed per piece). It decides nothing: the process code works out a
// part's name, unit and what one piece needs of it ([FieldStates], the computed columns) and checks everything on Save.

// The Recipes table's columns (TemplateWorkflowFields.Id in db/package-inventory.sql, ItemCardFormData.cs).
const COLUMN = {
  recipe: "51e5bdc5-c4e7-4f0b-9359-fe9e2a660c38",
  isDefault: "07b28ad0-f0d3-449d-b777-78aa84ad933c",
  loss: "fa73d8e0-24f9-428e-84c2-65f6888fdbd5",
  minutes: "f9083968-7b7c-43a7-877c-0f13cf02c493",
  part: "cfce89cf-b0d7-4b4e-8137-3c59acf02eff",
  partName: "ea725896-1a86-4e19-baf5-fe124497a847",
  partUnit: "ac517ba4-caf9-4cb9-b847-447121676395",
  perPiece: "f3349dee-e7e5-459d-ae77-699676646cbe",
  scrap: "753a9adc-b546-48b7-9dd5-b80b7db62576",
  needed: "42bd3174-0c55-4dec-a3c1-f8ce1415d253",
};
const LOOKUP_DELAY = 250; // ms of quiet typing before asking for choices (as the product's fields)
const numberFormat = new Intl.NumberFormat("en-GB", { maximumFractionDigits: 6 });

// Which recipe's parts are shown, by the field: the page is drawn again after every change and this keeps the choice.
const shown = new Map();

const text = (value) => (value === null || value === undefined ? "" : String(value).trim());
const number = (value) => (value === null || value === undefined || value === "" || Number.isNaN(Number(value)) ? null : Number(value));
const same = (a, b) => a.toLowerCase() === b.toLowerCase();

function element(tag, className, content) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (content !== undefined) node.textContent = content;
  return node;
}

// A table's one row across its columns when it has none.
function emptyRow(words, span) {
  const cell = element("td", "empty", words);
  cell.colSpan = span;
  const tr = element("tr");
  tr.append(cell);
  return tr;
}

// The rows as recipes, in their order: { name, isDefault, loss, minutes, parts: [{ code, name, unit, perPiece, scrap, needed }] }.
function group(rows) {
  const recipes = [];
  for (const row of rows) {
    if (row === null || typeof row !== "object") continue;
    const name = text(row[COLUMN.recipe]);
    let recipe = recipes.find((r) => same(r.name, name));
    if (!recipe) {
      recipe = { name, isDefault: false, loss: null, minutes: null, parts: [] };
      recipes.push(recipe);
    }
    recipe.isDefault ||= row[COLUMN.isDefault] === true;
    recipe.loss ??= number(row[COLUMN.loss]);
    recipe.minutes ??= number(row[COLUMN.minutes]);
    const part = {
      code: text(row[COLUMN.part]),
      name: text(row[COLUMN.partName]),
      unit: text(row[COLUMN.partUnit]),
      perPiece: number(row[COLUMN.perPiece]),
      scrap: number(row[COLUMN.scrap]),
      needed: number(row[COLUMN.needed]),
    };
    if (part.code !== "" || part.perPiece !== null || part.scrap !== null) recipe.parts.push(part);
  }
  return recipes;
}

// The recipes back as the table's rows (what is sent): one row per part, the recipe's values on each.
function flatten(recipes) {
  const rows = [];
  const put = (row, column, value) => {
    if (value !== null && value !== undefined && value !== "") row[column] = value;
  };
  for (const recipe of recipes) {
    const head = {};
    put(head, COLUMN.recipe, recipe.name);
    if (recipe.isDefault) head[COLUMN.isDefault] = true;
    put(head, COLUMN.loss, recipe.loss);
    put(head, COLUMN.minutes, recipe.minutes);
    const parts = recipe.parts.filter((p) => p.code !== "" || p.perPiece !== null || p.scrap !== null);
    if (parts.length === 0) {
      if (Object.keys(head).length > 0) rows.push(head);
      continue;
    }
    for (const part of parts) {
      const row = { ...head };
      put(row, COLUMN.part, part.code);
      put(row, COLUMN.perPiece, part.perPiece);
      put(row, COLUMN.scrap, part.scrap);
      rows.push(row);
    }
  }
  return rows;
}

class TradeRecipes extends HTMLElement {
  #field = null;
  #editable = false;
  #recipes = [];
  #timer = 0;
  #choices = null;

  get field() {
    return this.#field;
  }

  set field(value) {
    this.#field = value;
  }

  get editable() {
    return this.#editable;
  }

  set editable(value) {
    this.#editable = Boolean(value);
    this.render();
  }

  get value() {
    return flatten(this.#recipes);
  }

  set value(rows) {
    this.#recipes = group(Array.isArray(rows) ? rows : []);
    this.render();
  }

  get #id() {
    return this.#field?.fieldId ?? "";
  }

  // A column's heading as the design names it.
  #label(column, fallback) {
    return this.#field?.columns?.find((c) => c.fieldId === column)?.label ?? fallback;
  }

  // The recipe whose parts are shown: the one chosen, else the default, else the first.
  get #current() {
    const name = shown.get(this.#id);
    return this.#recipes.find((r) => name !== undefined && same(r.name, name)) ?? this.#recipes.find((r) => r.isDefault) ?? this.#recipes[0] ?? null;
  }

  #changed() {
    this.dispatchEvent(new Event("change", { bubbles: true }));
  }

  render() {
    const recipes = this.#recipeTable();
    const current = this.#current;
    const heading = element("h4", "bpm-section-title", current ? `Parts of ${current.name || "the new recipe"}` : "Parts");
    const parts = this.#partTable(current);
    this.replaceChildren(recipes, heading, parts);
  }

  // ---- The recipes ------------------------------------------------------------------------------

  #recipeTable() {
    const box = element("div", "table-field is-lines");
    const table = element("table", "table table-editor trade-lines");
    const head = element("tr");
    head.append(
      element("th", "", ""),
      element("th", "", this.#label(COLUMN.recipe, "Recipe")),
      element("th", "", this.#label(COLUMN.isDefault, "Default")),
      element("th", "is-number", this.#label(COLUMN.loss, "Loss %")),
      element("th", "is-number", this.#label(COLUMN.minutes, "Time per piece (min)")),
      element("th", "is-number", "Parts"),
    );
    if (this.#editable) head.append(element("th", "table-editor-actions"));
    table.createTHead().append(head);
    const body = table.createTBody();
    const current = this.#current;
    this.#recipes.forEach((recipe, index) => body.append(this.#recipeRow(recipe, index, recipe === current)));
    if (this.#recipes.length === 0) body.append(emptyRow("No recipes", this.#editable ? 7 : 6));
    box.append(table);
    if (this.#editable) {
      const add = element("button", "btn-link", "+ Add row");
      add.type = "button";
      add.addEventListener("click", () => {
        const recipe = { name: "", isDefault: this.#recipes.length === 0, loss: null, minutes: null, parts: [] };
        this.#recipes.push(recipe);
        shown.set(this.#id, "");
        this.render();
        this.querySelector(`input[name="${CSS.escape(`${this.#id}/recipe/${this.#recipes.length - 1}/name`)}"]`)?.focus();
      });
      box.append(add);
    }
    return box;
  }

  #recipeRow(recipe, index, isShown) {
    const tr = element("tr");
    tr.dataset.row = "";
    const name = `${this.#id}/recipe/${index}`;

    // Which recipe's parts are shown below (a choice of this page only: nothing is sent).
    const pick = element("td");
    const radio = element("input");
    radio.type = "radio";
    radio.name = `${this.#id}/shown`;
    radio.checked = isShown;
    radio.setAttribute("aria-label", `Show the parts of ${recipe.name || "this recipe"}`);
    radio.addEventListener("change", (event) => {
      event.stopPropagation(); // a choice of view: nothing to work out
      shown.set(this.#id, recipe.name);
      this.render();
    });
    pick.append(radio);

    const isDefault = element("td");
    if (recipe.isDefault) {
      const pill = element("bpm-status", "", "Default");
      pill.setAttribute("tone", "done");
      isDefault.append(pill);
    } else if (this.#editable) {
      const make = element("button", "btn-link", "Make default");
      make.type = "button";
      make.addEventListener("click", () => {
        for (const other of this.#recipes) other.isDefault = other === recipe;
        this.render();
        this.#changed();
      });
      isDefault.append(make);
    }

    const count = element("td", "is-number trade-calc", String(recipe.parts.filter((p) => p.code !== "").length));
    if (!this.#editable) {
      tr.append(pick, element("td", "", recipe.name), isDefault, element("td", "is-number", this.#number(recipe.loss)),
        element("td", "is-number", this.#number(recipe.minutes)), count);
      return tr;
    }

    const nameCell = element("td");
    const nameInput = this.#input(`${name}/name`, "text", recipe.name, this.#label(COLUMN.recipe, "Recipe"), (value) => {
      if (shown.has(this.#id) && same(shown.get(this.#id), recipe.name)) shown.set(this.#id, value);
      recipe.name = value;
    });
    nameCell.append(nameInput);
    const loss = element("td", "is-number");
    loss.append(this.#input(`${name}/loss`, "number", recipe.loss, this.#label(COLUMN.loss, "Loss %"), (value) => (recipe.loss = number(value))));
    const minutes = element("td", "is-number");
    minutes.append(this.#input(`${name}/minutes`, "number", recipe.minutes, this.#label(COLUMN.minutes, "Time per piece (min)"), (value) => (recipe.minutes = number(value))));
    tr.append(pick, nameCell, isDefault, loss, minutes, count, this.#remove(() => {
      this.#recipes.splice(this.#recipes.indexOf(recipe), 1);
      if (recipe.isDefault && this.#recipes.length === 1) this.#recipes[0].isDefault = true;
    }, `Remove ${recipe.name || "this recipe"}`));
    return tr;
  }

  // ---- The chosen recipe's parts ----------------------------------------------------------------

  #partTable(recipe) {
    const box = element("div", "table-field is-lines");
    const table = element("table", "table table-editor trade-lines");
    const head = element("tr");
    head.append(
      element("th", "is-number", "#"),
      element("th", "", this.#label(COLUMN.part, "Part")),
      element("th", "is-number", this.#label(COLUMN.perPiece, "Per piece")),
      element("th", "is-number", this.#label(COLUMN.scrap, "Scrap %")),
      element("th", "is-number", this.#label(COLUMN.needed, "Needed per piece")),
    );
    if (this.#editable) head.append(element("th", "table-editor-actions"));
    table.createTHead().append(head);
    const body = table.createTBody();
    const index = recipe ? this.#recipes.indexOf(recipe) : -1;
    (recipe?.parts ?? []).forEach((part, row) => body.append(this.#partRow(recipe, part, index, row)));
    if (!recipe || recipe.parts.length === 0) body.append(emptyRow(recipe ? "No parts yet" : "Add a recipe first", this.#editable ? 6 : 5));
    box.append(table);
    if (this.#editable && recipe) {
      const add = element("button", "btn-link", "+ Add row");
      add.type = "button";
      add.addEventListener("click", () => {
        recipe.parts.push({ code: "", name: "", unit: "", perPiece: null, scrap: null, needed: null });
        this.render();
        this.querySelector(`input[name="${CSS.escape(`${this.#id}/part/${index}/${recipe.parts.length - 1}/code`)}"]`)?.focus();
      });
      box.append(add);
      this.#choices = element("ul", "field-choices is-cell");
      this.#choices.hidden = true;
      this.#choices.addEventListener("pointerdown", (event) => event.preventDefault()); // keep the focus in the cell
      box.append(this.#choices);
    }
    return box;
  }

  #partRow(recipe, part, recipeIndex, row) {
    const tr = element("tr");
    tr.dataset.row = "";
    const unit = part.unit ? element("span", "trade-unit", part.unit) : null;
    const needed = element("td", "is-number trade-calc", this.#number(part.needed));
    if (unit && part.needed !== null) needed.append(unit.cloneNode(true));
    const code = element("td");
    if (!this.#editable) {
      code.append(document.createTextNode(part.code));
      if (part.name) code.append(element("span", "history-note", part.name));
      const per = element("td", "is-number", this.#number(part.perPiece));
      if (unit) per.append(unit);
      tr.append(element("td", "is-number", String(row + 1)), code, per, element("td", "is-number", this.#number(part.scrap)), needed);
      return tr;
    }
    const name = `${this.#id}/part/${recipeIndex}/${row}`;
    const input = this.#input(`${name}/code`, "text", part.code, this.#label(COLUMN.part, "Part"), (value) => (part.code = value));
    input.autocomplete = "off";
    this.#lookup(input, part);
    code.append(input);
    if (part.name) code.append(element("span", "history-note", part.name));
    const per = element("td", "is-number");
    per.append(this.#input(`${name}/per`, "number", part.perPiece, this.#label(COLUMN.perPiece, "Per piece"), (value) => (part.perPiece = number(value))));
    if (unit) per.append(unit);
    const scrap = element("td", "is-number");
    scrap.append(this.#input(`${name}/scrap`, "number", part.scrap, this.#label(COLUMN.scrap, "Scrap %"), (value) => (part.scrap = number(value))));
    tr.append(element("td", "is-number", String(row + 1)), code, per, scrap, needed, this.#remove(() => {
      recipe.parts.splice(recipe.parts.indexOf(part), 1);
    }, `Remove ${part.code || "this part"}`));
    return tr;
  }

  // ---- Pieces -----------------------------------------------------------------------------------

  // A typed cell: the model follows what is typed; its own "change" goes up to the page, which works the page out again.
  #input(name, type, value, label, set) {
    const input = element("input");
    input.type = type;
    if (type === "number") input.step = "any";
    input.name = name;
    input.value = value === null || value === undefined ? "" : String(value);
    input.setAttribute("aria-label", label);
    input.addEventListener("input", () => set(input.value.trim()));
    return input;
  }

  #remove(take, label) {
    const td = element("td", "table-editor-actions");
    const button = element("button", "table-editor-remove", "×");
    button.type = "button";
    button.title = label;
    button.setAttribute("aria-label", label);
    button.addEventListener("click", () => {
      take();
      this.render();
      this.#changed();
    });
    td.append(button);
    return td;
  }

  #number(value) {
    return value === null || value === undefined ? "" : numberFormat.format(value);
  }

  // A part is chosen by code or name from the process code's list (the column's [Lookup]), as the product's cells are.
  #lookup(input, part) {
    const ask = () => {
      window.clearTimeout(this.#timer);
      this.#timer = window.setTimeout(() => {
        this.dispatchEvent(new CustomEvent("bpm-lookup", {
          bubbles: true,
          detail: { fieldId: COLUMN.part, query: input.value, show: (items) => this.#show(input, part, items) },
        }));
      }, LOOKUP_DELAY);
    };
    input.addEventListener("input", ask);
    input.addEventListener("focus", ask);
    input.addEventListener("blur", () => {
      if (this.#choices) this.#choices.hidden = true;
    });
    input.addEventListener("keydown", (event) => {
      const open = this.#choices !== null && !this.#choices.hidden;
      if (event.key === "Escape" && open) this.#choices.hidden = true;
      if (event.key === "Enter" && open) {
        event.preventDefault();
        this.#choices.querySelector("li[data-index]")?.click();
      }
    });
  }

  #show(input, part, items) {
    const choices = this.#choices;
    const box = choices?.parentElement;
    if (!choices || !box || document.activeElement !== input) return;
    choices.replaceChildren(...items.map((item, index) => {
      const row = element("li", "", item.text ?? "");
      row.dataset.index = String(index);
      if (item.detail) row.append(element("span", "field-choice-detail", item.detail));
      row.addEventListener("click", () => {
        part.code = text(item.value);
        input.value = part.code;
        choices.hidden = true;
        input.dispatchEvent(new Event("change", { bubbles: true }));
      });
      return row;
    }));
    if (items.length === 0) choices.append(element("li", "field-choice-none", "No match"));
    const outer = box.getBoundingClientRect();
    const cell = input.getBoundingClientRect();
    choices.style.top = `${cell.bottom - outer.top}px`;
    choices.style.left = `${cell.left - outer.left}px`;
    choices.style.minWidth = `${cell.width}px`;
    choices.hidden = false;
  }
}

if (!customElements.get("trade-recipes")) customElements.define("trade-recipes", TradeRecipes);
