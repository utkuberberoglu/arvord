// Sign in (user decision 2026-10-27): e-mail and password, then - for whoever turned it on - the two-step code or a
// recovery code. Every message is the backend's. A person already signed in goes straight on. Afterwards: the page
// they were sent here from (?return=), or Home.
import { showAddressNotice } from "../address-notice.js";
import { signIn, signInWithCode } from "../api/auth.js";
import { getInfo } from "../api/info.js";
import type { InfoDto, SignInDto } from "../api/types.js";
import { element, errorText, hideError, showError } from "../dom.js";
import { keepSession, returnAddress, startSession } from "../session.js";
import { t } from "../i18n.js";

/** The e-mail the sign-in form starts with (password.ts leaves it, once). */
export const SIGN_IN_EMAIL = "bpm.signin.email";

export async function renderLogin(): Promise<void> {
  if (await startSession()) {
    location.replace(returnAddress());
    return;
  }
  // A new installation has nobody to sign in: its first administrator is made on the setup page. The answer serves the
  // address notice too (one request).
  let info: InfoDto | undefined;
  try {
    info = await getInfo();
  } catch {
    // not reached: the form stays, and signing in says what is wrong
  }
  if (info?.needsAdministrator) {
    location.replace("setup.html");
    return;
  }
  void showAddressNotice(info); // the installer's first page: what is still to fill in
  const query = new URLSearchParams(location.search);
  const email = element<HTMLInputElement>("email");
  const password = element<HTMLInputElement>("password");
  const remember = element<HTMLInputElement>("remember");
  const form = element<HTMLFormElement>("sign-in");
  const codeForm = element<HTMLFormElement>("code-step");
  try {
    email.value = sessionStorage.getItem(SIGN_IN_EMAIL) ?? "";
    sessionStorage.removeItem(SIGN_IN_EMAIL);
  } catch {
    // storage unavailable: an empty form
  }
  if (query.get("set") === "1") {
    const note = element("note");
    note.textContent = t("signIn.passwordSaved");
    note.hidden = false;
  }
  (email.value ? password : email).focus();

  let ticket = "";
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    hideError();
    const submit = form.querySelector<HTMLButtonElement>("button[type=submit]");
    if (submit) submit.disabled = true;
    try {
      const answer = await signIn({ email: email.value, password: password.value, remember: remember.checked, app: false });
      if (answer.needsCode) {
        ticket = answer.ticket ?? "";
        showCodeStep(false);
        return;
      }
      done(answer);
    } catch (error) {
      showError(error);
      password.select();
    } finally {
      if (submit) submit.disabled = false;
    }
  });

  // The code: six digits from the app, or a recovery code (letters and digits).
  const code = element<HTMLInputElement>("code");
  const codeError = element("code-error");
  let recovery = false;
  const showCodeStep = (useRecovery: boolean): void => {
    recovery = useRecovery;
    form.hidden = true;
    codeForm.hidden = false;
    codeError.hidden = true;
    element("code-label").textContent = recovery ? t("signIn.recoveryCode") : t("signIn.code");
    element("code-text").textContent = recovery ? t("signIn.typeRecovery") : t("signIn.typeCode");
    element("use-recovery").textContent = recovery ? t("signIn.useAppCode") : t("signIn.useRecovery");
    code.inputMode = recovery ? "text" : "numeric";
    code.autocomplete = recovery ? "off" : "one-time-code";
    code.value = "";
    code.focus();
  };
  element("use-recovery").addEventListener("click", () => showCodeStep(!recovery));
  element("code-back").addEventListener("click", () => {
    codeForm.hidden = true;
    form.hidden = false;
    password.value = "";
    password.focus();
  });
  codeForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    codeError.hidden = true;
    const submit = codeForm.querySelector<HTMLButtonElement>("button[type=submit]");
    if (submit) submit.disabled = true;
    try {
      done(await signInWithCode(ticket, code.value));
    } catch (error) {
      codeError.textContent = errorText(error);
      codeError.hidden = false;
      code.select();
    } finally {
      if (submit) submit.disabled = false;
    }
  });
}

function done(session: SignInDto): void {
  keepSession(session);
  location.replace(returnAddress());
}
