import { checkFiles } from "../api/files.js";
import type { FileCheckDto } from "../api/types.js";
import { element, formatDate, hideError, showError, sizeText, textElement } from "../dom.js";
import { locale, t, tParts, type TextKey } from "../i18n.js";

// Administration → Files (user decision 2026-11-20): "Check files" asks the backend to read every file the product keeps and
// say which are missing from the folder or changed since they were uploaded (FileCheck). It only says - nothing is deleted
// or mended. The answer lists the first problem files; the counts are the backend's.

const PROBLEMS: Record<string, TextKey> = {
  Missing: "filesPage.missing",
  Changed: "filesPage.changed",
};

export async function renderFiles(): Promise<void> {
  // The intro names the setting and the folder as code, inside its sentence.
  element("files-intro").replaceChildren(...tParts("filesPage.intro", { path: textElement("code", "Files:Path"), fallback: textElement("code", "App_Data/Files") }));
  const button = element<HTMLButtonElement>("check");
  button.addEventListener("click", () => void run(button));
}

async function run(button: HTMLButtonElement): Promise<void> {
  hideError();
  button.disabled = true;
  element("result").hidden = true;
  element("status").textContent = t("filesPage.checking");
  try {
    draw(await checkFiles());
    element("status").textContent = "";
  } catch (error) {
    element("status").textContent = "";
    showError(error);
  } finally {
    button.disabled = false;
  }
}

function draw(check: FileCheckDto): void {
  const files = check.files ?? 0;
  const missing = check.missing ?? 0;
  const changed = check.changed ?? 0;
  const facts = { count: files.toLocaleString(locale()), size: sizeText(check.bytes ?? 0), seconds: check.seconds ?? 0 };
  const counted = files === 1 ? t("filesPage.checkedOne", facts) : t("filesPage.checkedMany", facts);
  const summary = element("summary");
  summary.textContent = `${counted}: ` + (missing + changed === 0
    ? (files === 0 ? t("filesPage.noneYet") : t("filesPage.allThere"))
    : [missing > 0 ? t("filesPage.missingCount", { count: missing }) : "", changed > 0 ? t("filesPage.changedCount", { count: changed }) : ""].filter(Boolean).join(", ") + ".");
  summary.classList.toggle("has-problems", missing + changed > 0);

  const problems = check.problems ?? [];
  element("problems").replaceChildren(...problems.map((p) => {
    const row = document.createElement("tr");
    row.append(
      textElement("td", p.name ?? ""),
      textElement("td", PROBLEMS[p.problem ?? ""] ? t(PROBLEMS[p.problem ?? ""]!) : p.problem ?? ""),
      textElement("td", sizeText(p.size ?? 0), "num"),
      textElement("td", formatDate(p.uploadedAt)),
      textElement("td", p.uploadedBy ?? "—"),
    );
    return row;
  }));
  element("problems-wrap").hidden = problems.length === 0;
  const more = missing + changed - problems.length;
  element("more").textContent = more > 0 ? t("filesPage.moreNotListed", { count: more }) : "";
  element("more").hidden = more <= 0;
  element("result").hidden = false;
}
