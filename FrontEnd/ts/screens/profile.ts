import { getTwoFactor } from "../api/auth.js";
import { uploadFile } from "../api/files.js";
import { getMe } from "../api/me.js";
import { photoOf, removeMyPhoto, setMyPhoto } from "../api/people.js";
import { accountDialog } from "../components/account-dialog.js";
import { avatar, element, errorText, hideError, showError } from "../dom.js";
import { getCurrentUserId } from "../session.js";
import { t } from "../i18n.js";

// The person's own profile (user decision 2026-10-29; Sally): who they are with their picture - the name, e-mail and
// position are the organization's, read only -, then sign-in and security. The picture is cut to a square from its middle
// and made small here - the server takes it as it comes (at most Files:PhotoMaxBytes) -; drawing it again also drops what a
// camera writes in a file (its place, its device). An image dropped on the picture is taken too.

const PICTURE_SIZE = 512;
const PICTURE_QUALITY = 0.88;

export async function renderProfile(): Promise<void> {
  const me = await getMe();
  const userId = getCurrentUserId() ?? "";
  element("name").textContent = me.name ?? "—";
  element("email").textContent = me.email ?? "—";
  const place = [me.positionName, me.departmentName].filter(Boolean).join(" · ");
  element("place").textContent = place;
  element("place").hidden = place === "";
  element("admin").hidden = !me.isAdmin;

  const picture = element("picture");
  const upload = element<HTMLButtonElement>("upload");
  const remove = element<HTMLButtonElement>("remove");
  const file = element<HTMLInputElement>("file");
  const drawPicture = async (): Promise<void> => {
    picture.replaceChildren(avatar(me.name, userId));
    const has = (await photoOf(userId)) !== undefined;
    remove.hidden = !has;
    upload.textContent = has ? t("profilePage.changePicture") : t("profilePage.uploadPicture");
  };
  const take = async (chosen: File | undefined): Promise<void> => {
    if (!chosen) return;
    await busy(upload, t("profilePage.uploading"), async () => {
      const uploaded = await uploadFile(await square(chosen));
      await setMyPhoto(uploaded.id ?? "");
    });
    await drawPicture();
  };
  await drawPicture();

  upload.addEventListener("click", () => file.click());
  file.addEventListener("change", () => {
    const chosen = file.files?.[0];
    file.value = "";
    void take(chosen);
  });
  remove.addEventListener("click", async () => {
    await busy(remove, t("profilePage.removing"), removeMyPhoto);
    await drawPicture();
  });
  // An image dragged onto the picture.
  picture.addEventListener("dragover", (event) => {
    event.preventDefault();
    picture.classList.add("is-drop");
  });
  picture.addEventListener("dragleave", () => picture.classList.remove("is-drop"));
  picture.addEventListener("drop", (event) => {
    event.preventDefault();
    picture.classList.remove("is-drop");
    void take(event.dataTransfer?.files[0]);
  });

  element("password").addEventListener("click", () => accountDialog().changePassword());
  const twoStep = element<HTMLButtonElement>("two-step");
  const drawTwoStep = async (): Promise<void> => {
    const state = element("two-step-state");
    try {
      const now = await getTwoFactor();
      const left = now.recoveryCodesLeft ?? 0;
      state.textContent = now.isOn ? t("assistantPage.on") : t("assistantPage.off");
      state.dataset["on"] = String(now.isOn ?? false);
      state.hidden = false;
      element("two-step-line").textContent = now.isOn
        ? (left === 1 ? t("profilePage.codesLeftOne") : t("profilePage.codesLeftMany", { count: left }))
        : t("profilePage.twoStepOff");
      twoStep.textContent = now.isOn ? t("profilePage.manage") : t("profilePage.setUp");
    } catch (error) {
      state.hidden = true;
      element("two-step-line").textContent = errorText(error);
    }
  };
  twoStep.addEventListener("click", () => void accountDialog().twoFactor(() => void drawTwoStep()));
  await drawTwoStep();
}

// One change at a time: the button waits and says so, a failure is said above the cards.
async function busy(button: HTMLButtonElement, working: string, work: () => Promise<void>): Promise<void> {
  hideError();
  const label = button.textContent;
  button.disabled = true;
  button.textContent = working;
  try {
    await work();
  } catch (error) {
    showError(error);
  } finally {
    button.disabled = false;
    button.textContent = label;
  }
}

// The picture's middle square, at most PICTURE_SIZE across, as a JPEG.
async function square(file: File): Promise<File> {
  let image: ImageBitmap;
  try {
    image = await createImageBitmap(file, { imageOrientation: "from-image" });
  } catch {
    throw new Error(t("profilePage.unreadable"));
  }
  const side = Math.min(image.width, image.height);
  const size = Math.min(side, PICTURE_SIZE);
  const canvas = document.createElement("canvas");
  canvas.width = size;
  canvas.height = size;
  const context = canvas.getContext("2d");
  if (context === null) throw new Error(t("profilePage.cannotPrepare"));
  context.drawImage(image, (image.width - side) / 2, (image.height - side) / 2, side, side, 0, 0, size, size);
  image.close();
  const blob = await new Promise<Blob | null>((done) => canvas.toBlob(done, "image/jpeg", PICTURE_QUALITY));
  if (blob === null) throw new Error(t("profilePage.cannotPrepare"));
  return new File([blob], "picture.jpg", { type: "image/jpeg" });
}
