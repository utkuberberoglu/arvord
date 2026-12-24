// <bpm-account-dialog> - the person's own account changes, one dialog for them all (user decisions 2026-10-27, 2026-10-29):
// change password, two-step sign-in (set it up, new recovery codes, turn it off), sign out everywhere, and a plain message.
// The Profile page and the user menu open it (accountDialog()); the rules - a password's length, a code's check - are the
// backend's, its message shown as it is.
import {
  changePassword,
  disableTwoFactor,
  enableTwoFactor,
  getTwoFactor,
  newRecoveryCodes,
  setUpTwoFactor,
  signOutEverywhere,
} from "../api/auth.js";
import { errorText, textElement } from "../dom.js";
import { endSession, keepSession } from "../session.js";
import { t } from "../i18n.js";

export class AccountDialog extends HTMLElement {
  readonly #dialog = document.createElement("dialog");

  connectedCallback(): void {
    if (this.childElementCount > 0) return;
    this.#dialog.className = "dialog user-dialog";
    this.append(this.#dialog);
  }

  // One dialog, its content made for what was chosen.
  #open(title: string, ...content: Node[]): void {
    const form = part("form", "form");
    form.method = "dialog";
    form.append(textElement("h3", title), ...content);
    this.#dialog.replaceChildren(form);
    if (!this.#dialog.open) this.#dialog.showModal();
    form.querySelector<HTMLElement>("input, button.btn-primary")?.focus();
  }

  #close = (): void => this.#dialog.close();

  /** A plain message with Close. */
  message(title: string, text: string): void {
    this.#open(title, textElement("p", text, "form-text"), actions(button(t("common.close"), "btn-primary", this.#close)));
  }

  changePassword(): void {
    const current = input(t("accountDialog.currentPassword"), "password", "current-password");
    const next = input(t("accountDialog.newPassword"), "password", "new-password");
    const again = input(t("accountDialog.newPasswordAgain"), "password", "new-password");
    const problem = message();
    const save = button(t("accountDialog.changePassword"), "btn-primary");
    this.#open(
      t("accountDialog.changePassword"),
      current.label,
      next.label,
      again.label,
      textElement("p", t("accountDialog.staySignedIn"), "form-text"),
      problem,
      actions(button(t("common.cancel"), "btn-secondary", this.#close), save),
    );
    save.addEventListener("click", async (event) => {
      event.preventDefault();
      if (next.input.value !== again.input.value) {
        show(problem, t("accountDialog.notSame"));
        return;
      }
      save.disabled = true;
      try {
        keepSession(await changePassword({ currentPassword: current.input.value, newPassword: next.input.value }));
        this.message(t("accountDialog.changePassword"), t("accountDialog.passwordChanged"));
      } catch (error) {
        show(problem, errorText(error));
      } finally {
        save.disabled = false;
      }
    });
  }

  /** Two-step sign-in, as it is now; changed: called once it is turned on or off. */
  async twoFactor(changed?: () => void): Promise<void> {
    try {
      const state = await getTwoFactor();
      if (state.isOn) this.#twoFactorOn(state.recoveryCodesLeft ?? 0, changed);
      else this.#twoFactorOff(changed);
    } catch (error) {
      this.message(t("accountDialog.twoStep"), errorText(error));
    }
  }

  #twoFactorOff(changed?: () => void): void {
    const start = button(t("accountDialog.setItUp"), "btn-primary");
    this.#open(
      t("accountDialog.twoStep"),
      textElement("p", t("accountDialog.twoStepAbout"), "form-text"),
      actions(button(t("common.cancel"), "btn-secondary", this.#close), start),
    );
    start.addEventListener("click", async (event) => {
      event.preventDefault();
      start.disabled = true;
      try {
        this.#setUp(await setUpTwoFactor(), changed);
      } catch (error) {
        this.message(t("accountDialog.twoStep"), errorText(error));
      }
    });
  }

  #setUp(setup: { key?: string | null; qrCode?: string | null }, changed?: () => void): void {
    const qr = document.createElement("img");
    qr.className = "user-qr";
    qr.src = setup.qrCode ?? "";
    qr.alt = t("accountDialog.qrAlt");
    const key = textElement("code", setup.key ?? "", "user-key");
    const code = input(t("accountDialog.codeFromApp"), "text", "one-time-code");
    code.input.inputMode = "numeric";
    code.input.maxLength = 8;
    const password = input(t("accountDialog.yourPassword"), "password", "current-password");
    const problem = message();
    const turnOn = button(t("accountDialog.turnOn"), "btn-primary");
    this.#open(
      t("accountDialog.setUpTitle"),
      textElement("p", t("accountDialog.stepScan"), "form-text"),
      qr,
      textElement("p", t("accountDialog.cannotScan"), "form-text"),
      key,
      textElement("p", t("accountDialog.stepType"), "form-text"),
      code.label,
      password.label,
      problem,
      actions(button(t("common.cancel"), "btn-secondary", this.#close), turnOn),
    );
    turnOn.addEventListener("click", async (event) => {
      event.preventDefault();
      turnOn.disabled = true;
      try {
        const result = await enableTwoFactor({ key: setup.key ?? "", code: code.input.value, password: password.input.value });
        if (result.session) keepSession(result.session);
        changed?.();
        this.#codes(t("accountDialog.isOnTitle"), result.codes ?? [], t("accountDialog.isOnNote"));
      } catch (error) {
        show(problem, errorText(error));
      } finally {
        turnOn.disabled = false;
      }
    });
  }

  #twoFactorOn(left: number, changed?: () => void): void {
    const password = input(t("accountDialog.yourPassword"), "password", "current-password");
    const problem = message();
    const codes = button(t("accountDialog.newCodes"), "btn-secondary");
    const off = button(t("accountDialog.turnOff"), "btn-danger");
    this.#open(
      t("accountDialog.twoStep"),
      textElement("p", left === 1 ? t("accountDialog.isOnCodesOne") : t("accountDialog.isOnCodesMany", { count: left }), "form-text"),
      textElement("p", t("accountDialog.toChange"), "form-text"),
      password.label,
      problem,
      actions(button(t("common.close"), "btn-secondary", this.#close), codes, off),
    );
    codes.addEventListener("click", async (event) => {
      event.preventDefault();
      codes.disabled = true;
      try {
        const result = await newRecoveryCodes({ password: password.input.value });
        changed?.();
        this.#codes(t("accountDialog.newCodes"), result.codes ?? [], t("accountDialog.oldCodesGone"));
      } catch (error) {
        show(problem, errorText(error));
      } finally {
        codes.disabled = false;
      }
    });
    off.addEventListener("click", async (event) => {
      event.preventDefault();
      off.disabled = true;
      try {
        keepSession(await disableTwoFactor({ password: password.input.value }));
        changed?.();
        this.message(t("accountDialog.twoStep"), t("accountDialog.isOff"));
      } catch (error) {
        show(problem, errorText(error));
      } finally {
        off.disabled = false;
      }
    });
  }

  // The recovery codes, shown once: copy them or write them down.
  #codes(title: string, codes: string[], note: string): void {
    const list = part("ol", "user-codes");
    list.append(...codes.map((c) => textElement("li", c)));
    const copy = button(t("accountDialog.copyCodes"), "btn-secondary");
    copy.addEventListener("click", async (event) => {
      event.preventDefault();
      try {
        await navigator.clipboard.writeText(codes.join("\n"));
        copy.textContent = t("accountDialog.copied");
      } catch {
        copy.textContent = t("accountDialog.selectAndCopy");
      }
    });
    this.#open(title, textElement("p", note, "form-text"), list,
      textElement("p", t("accountDialog.keepSafe"), "form-text"),
      actions(copy, button(t("common.done"), "btn-primary", this.#close)));
  }

  signOutEverywhere(): void {
    const go = button(t("accountDialog.signOutEverywhere"), "btn-danger");
    const problem = message();
    this.#open(
      t("accountDialog.signOutEverywhere"),
      textElement("p", t("accountDialog.signOutEverywhereNote"), "form-text"),
      problem,
      actions(button(t("common.cancel"), "btn-secondary", this.#close), go),
    );
    go.addEventListener("click", async (event) => {
      event.preventDefault();
      go.disabled = true;
      try {
        await signOutEverywhere();
        await endSession();
      } catch (error) {
        show(problem, errorText(error));
        go.disabled = false;
      }
    });
  }
}

/** The page's one account dialog (made the first time it is needed). */
export function accountDialog(): AccountDialog {
  let dialog = document.querySelector("bpm-account-dialog");
  if (dialog === null) {
    dialog = document.createElement("bpm-account-dialog");
    document.body.append(dialog);
  }
  return dialog;
}

function part<K extends keyof HTMLElementTagNameMap>(tag: K, className: string): HTMLElementTagNameMap[K] {
  const element = document.createElement(tag);
  element.className = className;
  return element;
}

function input(label: string, type: string, autocomplete: string): { label: HTMLLabelElement; input: HTMLInputElement } {
  const field = part("label", "field");
  const box = document.createElement("input");
  box.type = type;
  box.autocomplete = autocomplete as AutoFill;
  box.required = true;
  field.append(label, box);
  return { label: field, input: box };
}

function button(label: string, className: string, run?: () => void): HTMLButtonElement {
  const b = textElement("button", label, className);
  b.type = run ? "button" : "submit";
  if (run) b.addEventListener("click", run);
  return b;
}

function actions(...buttons: HTMLButtonElement[]): HTMLElement {
  const row = part("div", "form-actions");
  row.append(...buttons);
  return row;
}

function message(): HTMLElement {
  const p = part("p", "error");
  p.setAttribute("role", "alert");
  p.hidden = true;
  return p;
}

function show(problem: HTMLElement, text: string): void {
  problem.textContent = text;
  problem.hidden = false;
}

customElements.define("bpm-account-dialog", AccountDialog);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-account-dialog": AccountDialog;
  }
}
