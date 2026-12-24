// Set a password with the link an administrator gave (password.html?token=): an invitation - the person has none yet -
// or a reset. The backend says whose the link is and whether it still works; once the password is saved the link and
// every session of the person end, and the sign-in page opens with their e-mail filled in (passed in this tab's
// storage, not in the address).
import { getPasswordLink, setPassword } from "../api/auth.js";
import { element, errorText, hideError, showError } from "../dom.js";
import { SIGN_IN_EMAIL } from "./login.js";
import { t } from "../i18n.js";

export async function renderPassword(): Promise<void> {
  const token = new URLSearchParams(location.search).get("token") ?? "";
  const form = element<HTMLFormElement>("password-form");
  let email = "";
  try {
    const link = await getPasswordLink(token);
    email = link.email ?? "";
    element("title").textContent = link.isNew ? t("password.setYours") : t("password.chooseNew");
    element("person").textContent = link.name ?? "";
    element("email").textContent = email;
    element("rule").textContent = t("password.rule", { count: link.minLength ?? 10 });
    form.hidden = false;
    element<HTMLInputElement>("password").focus();
  } catch (error) {
    element("gone-text").textContent = errorText(error);
    element("gone").hidden = false;
    return;
  }

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    hideError();
    const password = element<HTMLInputElement>("password").value;
    if (password !== element<HTMLInputElement>("again").value) {
      showError(new Error(t("password.notSame")));
      return;
    }
    const submit = form.querySelector<HTMLButtonElement>("button[type=submit]");
    if (submit) submit.disabled = true;
    try {
      await setPassword(token, password);
      try {
        sessionStorage.setItem(SIGN_IN_EMAIL, email);
      } catch {
        // storage unavailable: they type it
      }
      location.replace("login.html?set=1");
    } catch (error) {
      showError(error);
    } finally {
      if (submit) submit.disabled = false;
    }
  });
}
