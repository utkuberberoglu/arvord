import { apiUrl, del, get, put } from "./http.js";
import { onNews } from "./realtime.js";
import type { PeoplePhotosDto } from "./types.js";

// Everyone's picture (user decision 2026-10-29): one list per page (GET api/People/Photos), asked for when the first avatar
// needs it; a "person.photo" news asks again and every avatar on the page takes its new picture. A picture's link is lasting,
// so the browser keeps the image.

type Photos = Map<string, string>;
let photos: Promise<Photos> | null = null;

function remember(answer: PeoplePhotosDto): Photos {
  return new Map((answer.photos ?? []).map((p) => [p.userId ?? "", p.url ? apiUrl(p.url) : ""]));
}

function everyone(): Promise<Photos> {
  photos ??= get<PeoplePhotosDto>("People/Photos").then(remember, () => new Map<string, string>());
  return photos;
}

/** The person's picture's link, when they have one. */
export async function photoOf(userId: string): Promise<string | undefined> {
  return (await everyone()).get(userId);
}

/** Puts the person's picture on an avatar made by dom.ts → avatar() (its data-user); none: its initials stay. */
export async function paintPhoto(badge: HTMLElement): Promise<void> {
  const url = (await everyone()).get(badge.dataset["user"] ?? "");
  if (url) {
    badge.style.backgroundImage = `url(${JSON.stringify(url)})`;
    badge.classList.add("has-photo");
  } else {
    badge.style.removeProperty("background-image");
    badge.classList.remove("has-photo");
  }
}

// The list changed: every avatar on the page draws again.
function repaint(answer?: PeoplePhotosDto): void {
  photos = answer ? Promise.resolve(remember(answer)) : null;
  for (const badge of document.querySelectorAll<HTMLElement>(".avatar[data-user]")) void paintPhoto(badge);
}

/** Someone's picture changed (on another page, another device): the page's avatars follow. */
export function watchPhotos(): void {
  onNews("person.photo", () => repaint());
}

/** The caller's own picture: a file they uploaded (api/files.ts → uploadFile). */
export async function setMyPhoto(fileId: string): Promise<void> {
  repaint(await put<PeoplePhotosDto>("Me/Photo", { fileId }));
}

export async function removeMyPhoto(): Promise<void> {
  repaint(await del<PeoplePhotosDto>("Me/Photo"));
}
