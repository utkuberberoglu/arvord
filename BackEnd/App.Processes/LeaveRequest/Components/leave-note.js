// <leave-note>: the Check note as a box of several lines while it is written, and as its whole text where it is read (the
// standard field is one line, which cuts a longer note). The note is one paragraph: a line break typed becomes a space, since
// the page hands a text over as one line. The contract: BackEnd/App.Sdk/web/bpm-component.d.ts
class LeaveNote extends HTMLElement {
  #box = null; // the box while the note can be written
  #text = null;

  // The page sets field, then editable, then value.
  field = null;
  editable = false;

  get value() {
    return this.#box === null ? this.#text : this.#box.value.replace(/\s+/g, " ").trim() || null;
  }

  set value(value) {
    this.#text = value ?? null;
    const label = document.createElement(this.editable ? "label" : "div");
    label.className = `field leave-note${this.editable ? "" : " is-read"}`;
    const name = document.createElement("span");
    name.textContent = this.field.label;
    if (this.editable) {
      this.#box = document.createElement("textarea"); // its own "change" event tells the page
      this.#box.name = this.field.fieldId;
      this.#box.value = this.#text ?? "";
      label.append(name, this.#box);
    } else {
      const text = document.createElement("p");
      text.className = "leave-note-text";
      text.textContent = this.#text ?? "No note.";
      label.append(name, text);
    }
    this.replaceChildren(label);
  }
}

customElements.define("leave-note", LeaveNote);
