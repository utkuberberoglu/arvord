// A new installation's first administrator (owner's decision 2026-12-10): the sign-in page sends here while the server
// says nobody is an administrator (InfoDto.needsAdministrator). The installer types the setup code the server wrote to
// App_Data/setup-code.txt and its log, the administrator's name, e-mail and password; the backend makes the person and
// signs them in. Once there is an administrator this page only leads to sign in.
import { firstAdministrator } from "../api/auth.js";
import { getInfo } from "../api/info.js";
import { element, hideError, showError } from "../dom.js";
import { keepSession } from "../session.js";
import { t } from "../i18n.js";

export async function renderSetup(): Promise<void> {
  const info = await getInfo();
  if (!info.needsAdministrator) {
    location.replace("login.html");
    return;
  }
  const form = element<HTMLFormElement>("setup-form");
  element("rule").textContent = t("password.rule", { count: info.minPasswordLength ?? 10 });
  form.hidden = false;
  element<HTMLInputElement>("code").focus();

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
      keepSession(await firstAdministrator({
        code: element<HTMLInputElement>("code").value,
        firstName: element<HTMLInputElement>("first-name").value,
        lastName: element<HTMLInputElement>("last-name").value,
        email: element<HTMLInputElement>("email").value,
        password,
      }));
      location.replace("index.html");
    } catch (error) {
      showError(error);
    } finally {
      if (submit) submit.disabled = false;
    }
  });
}
