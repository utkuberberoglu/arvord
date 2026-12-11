// Produce, the order's Production step: for everyone who reads the order, how far it has come; for the person who acts,
// "Your step: ..." and the buttons that record the runs (Start run; then Finish run with the good and scrap pieces). The
// runs and the parts taken are the page's own fields, worked out by the process code, so they stay on the page once the
// order has ended (a finished step runs no script). Words and numbers come from the read-only command "work"; a run
// recorded asks the page to be worked out again (a "change", as a typed value does), so the Runs table shows it. The step
// moves only by its actions, Done and Cancel.
export default function (page) {
  const root = page.root;
  page
    .command("work")
    .then((work) => {
      const progress = root.querySelector("#progress");
      if (progress) {
        progress.textContent = work?.progress ?? "";
        progress.hidden = !work?.progress;
      }
      if (!page.canAct || !work?.isOpen) return;
      const step = root.querySelector("#your-step");
      if (step && work.sentence) {
        const lead = document.createElement("b");
        lead.textContent = "Your step:";
        step.replaceChildren(lead, ` ${work.sentence}`);
        step.hidden = false;
      }
      showControls(root.querySelector("#run-controls"), page, work.runOpen === true);
    })
    .catch(() => {}); // the fields and the actions still work
}

// Start run, or - while a run is open - its Good and Scrap boxes and Finish run. A refusal is said under them.
function showControls(box, page, runOpen) {
  if (!box) return;
  const row = document.createElement("div");
  row.className = "bpm-row";
  row.dataset.columns = "4";
  const problem = document.createElement("div");
  problem.className = "bpm-note is-error";
  problem.hidden = true;
  const button = document.createElement("button");
  button.type = "button";
  button.className = "btn-secondary";
  let values = () => ({});
  if (runOpen) {
    const good = numberBox("Good");
    const scrap = numberBox("Scrap");
    row.append(good.label, scrap.label);
    values = () => ({ good: good.number(), scrap: scrap.number() });
    button.textContent = "Finish run";
  } else {
    button.textContent = "Start run";
  }
  row.append(button);
  button.addEventListener("click", () => {
    button.disabled = true;
    problem.hidden = true;
    page
      .command(runOpen ? "finishRun" : "startRun", values())
      .then(() => page.root.dispatchEvent(new Event("change", { bubbles: true })))
      .catch((error) => {
        problem.textContent = error instanceof Error ? error.message : String(error);
        problem.hidden = false;
        button.disabled = false;
      });
  });
  box.replaceChildren(row, problem);
  box.hidden = false;
}

// A number box of this page only: what is typed goes with Finish run, never with the form (its change asks for no redraw).
function numberBox(caption) {
  const label = document.createElement("label");
  label.className = "field";
  const text = document.createElement("span");
  text.textContent = caption;
  const input = document.createElement("input");
  input.type = "number";
  input.min = "0";
  input.step = "any";
  input.inputMode = "decimal";
  input.addEventListener("change", (event) => event.stopPropagation());
  input.addEventListener("keydown", (event) => {
    if (event.key === "Enter") event.preventDefault(); // Enter does not take the step's action
  });
  label.append(text, input);
  return { label, number: () => (input.value.trim() === "" ? null : Number(input.value)) };
}
