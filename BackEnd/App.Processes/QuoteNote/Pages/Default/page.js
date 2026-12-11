// Add note to a quote: under the Quote field the price's facts (the "about" command, worked out by the process code); when
// another price is chosen the facts and the notes so far are read again. "Take this price out of use" asks first, in place
// (the product's confirm bar): until "Take it out of use" is pressed the box stays unticked, so saving keeps the price in use.
export default function (page) {
  void facts(page);
  page.on("change", () => {
    void facts(page);
    page.refreshLists();
  });
  guardRemoval(page);
}

async function facts(page) {
  const place = page.root.querySelector("[data-quote-facts]");
  if (!place) return;
  let about = null;
  try {
    about = await page.command("about");
  } catch {
    about = null;
  }
  place.replaceChildren();
  if (!about) return;
  const list = document.createElement("dl");
  list.className = "meta";
  for (const [label, value] of [["Price", about.price], ["Valid until", about.validUntil]]) {
    const item = document.createElement("div");
    const term = document.createElement("dt");
    const text = document.createElement("dd");
    term.textContent = label;
    text.textContent = value;
    item.append(term, text);
    list.append(item);
  }
  place.append(list);
}

function guardRemoval(page) {
  const box = page.field("RemoveFromUse");
  const place = page.root.querySelector("[data-remove-confirm]");
  if (!box || !place || !page.canAct) return;
  const input = box.element.querySelector("input[type=checkbox]");
  if (!input || input.disabled) return;
  let confirmed = box.value === true;
  input.addEventListener("change", () => {
    if (!input.checked) {
      confirmed = false;
      place.replaceChildren();
      return;
    }
    if (confirmed) return;
    input.checked = false; // not until confirmed
    const bar = document.createElement("div");
    bar.className = "confirm-bar";
    const question = document.createElement("p");
    question.textContent = "Take this price out of use? It leaves Prices and new orders no longer take it; its notes and the orders made at it stay.";
    const actions = document.createElement("div");
    actions.className = "confirm-actions";
    const keep = document.createElement("button");
    keep.type = "button";
    keep.className = "btn-secondary";
    keep.textContent = "Keep it in use";
    keep.addEventListener("click", () => place.replaceChildren());
    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "btn-danger";
    remove.textContent = "Take it out of use";
    remove.addEventListener("click", () => {
      confirmed = true;
      place.replaceChildren();
      box.value = true;
    });
    actions.append(keep, remove);
    bar.append(question, actions);
    place.replaceChildren(bar);
    keep.focus();
  });
}
