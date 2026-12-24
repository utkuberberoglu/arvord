// The notice that the server's address (Server:Address in BackEnd/WebApp.API/appsettings.json) is missing, or is not the
// address this page was opened at (user decision 2026-11-05): on the sign-in page, and for administrators on every page.
// The pages themselves need no address (they call the server they came from); the phone app is built with it, so a
// wrong one is found here first. The words for a missing one come from the server (InfoDto.AddressProblem).
import { getInfo } from "./api/info.js";
import type { InfoDto } from "./api/types.js";
import { inApp } from "./app-bridge.js";
import { t } from "./i18n.js";

/** known: the server's answer when the page has it already (the sign-in page), else it is asked for. */
export async function showAddressNotice(known?: InfoDto): Promise<void> {
  if (inApp || document.querySelector(".address-notice") !== null) return;
  let text: string | null = null;
  try {
    const info = known ?? await getInfo();
    if (!info.address) text = info.addressProblem ?? null;
    else if (info.address !== location.origin)
      text = t("addressNotice.wrong", { origin: location.origin, address: info.address });
  } catch {
    return; // a help, not a must: the page works without it
  }
  if (text === null) return;
  const notice = document.createElement("div");
  notice.className = "address-notice";
  notice.setAttribute("role", "status");
  const words = document.createElement("p");
  words.textContent = text;
  const close = document.createElement("button");
  close.type = "button";
  close.className = "address-notice-close";
  close.setAttribute("aria-label", t("addressNotice.hide"));
  close.textContent = "×";
  close.addEventListener("click", () => notice.remove());
  notice.append(words, close);
  document.body.append(notice);
}
