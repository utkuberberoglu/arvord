import { uploadAttachment } from "../api/files.js";
import { apiUrl } from "../api/http.js";
import { hasFeature, may } from "../api/projects.js";
import type { TicketPermission } from "../api/projectPermissions.js";
import {
  addComment, addTicketFiles, addTicketLink, addWebLink, copyTicket, deleteComment, deleteTicket, editComment, getTicket, getTicketMoveForm,
  logWork, moveTicket, moveTicketToProject, reactToComment, removeTicketFile, removeTicketLink, removeWebLink, removeWorklog,
  setTicketComponents, setTicketField, setTicketLabels, setTicketVersions, setTicketWatchers, voteTicket,
} from "../api/tickets.js";
import type {
  CodeItemDto, TicketChildDto, TicketCommentDto, TicketDto, TicketFieldDto, TicketFileDto, TicketHistoryDto, TicketLinkDto, TicketMoveFormDto,
  TicketProcessDto, TicketWorklogDto,
} from "../api/types.js";
import "../components/status-badge.js";
import "../components/rich-editor.js";
import type { MentionPerson } from "../components/composer.js";
import type { RichEditor } from "../components/rich-editor.js";
import type { TicketCreate } from "../components/ticket-create.js";
import {
  avatar, element, errorText, fileMark, formatDate, formatDay, fromLocalInput, hideError, pageLink, requestNo, showError, showMenu, sizeText,
  textElement, toLocalInput,
} from "../dom.js";
import { parse, plainOf, render as renderText, safeLink } from "../rich-text.js";
import type { RichPicture } from "../rich-text.js";
import { t, tParts } from "../i18n.js";
import { getCurrentUserId } from "../session.js";
import { followProject } from "../live.js";

// A ticket's page (the work tracker). Everything shown, and everything the caller may choose, is the backend's
// answer; each change is one request and the answer is the ticket as it is afterwards - the screen redraws from it.
// What the caller may change follows the project's permissions (ProjectHeaderDto.allowed, projects.ts → may): the title by
// clicking it, the description with Edit, the fields in Details by changing them. The status changes by a transition of
// the ticket's workflow (the button lists the ones allowed from where it is). The history's "from → to" is worked out by
// the backend. The description and the comments are rich text (rich-text.ts draws them, <bpm-rich-editor> writes them):
// "@" mentions someone who can see the project (the backend tells them), a picture pasted or dropped is attached to the
// ticket and shown in the text. A notification opens the page at its comment (#comment-<id>). Labels, links, watchers,
// time and custom fields are the ticket's too (each change one request); a process started from here keeps the ticket
// (task.html?template=&ticket=), and the processes it started are listed with their state. Sprint and Points show only
// when the project has Sprints and Estimation on; an archived project's ticket says it is read only. Its resolution shows
// while it is done; its versions and components are the project's (releases.html); votes, web links and comment reactions
// are one request each. "Move…" takes it to another project (the backend says where it may go, or why not); an old key
// still opens it, and the address gets the current one.

let key = new URLSearchParams(location.search).get("key") ?? "";
let shown: TicketDto = {};
let saving = false;
type Tab = "comments" | "worklog" | "history";
let tab: Tab = "comments";
let editingComment = "";    // the comment being edited
let confirmingComment = ""; // the comment asked to be deleted, waiting for a yes
let jumped = false;         // the comment the address names was scrolled to
let confirmingLog = "";     // the work log asked to be removed, waiting for a yes

// Who may be mentioned (the backend: who can see the project).
const mentionable = (): readonly MentionPerson[] => (shown.mentionable ?? []).map((p) => ({ id: p.id ?? "", name: p.name ?? "" }));
// What the caller may do here.
const can = (permission: TicketPermission): boolean => may(shown.project, permission);
// The ticket's pictures: the ones its text may show.
const pictures = (): RichPicture[] => (shown.files ?? []).filter((f) => f.isImage && f.id)
  .map((f) => ({ id: f.id ?? "", url: f.url ?? "", name: f.name ?? "" }));
// A stored text (a document or plain text) as it is shown: its blocks, mentions as "@Name", its pictures.
const shownText = (stored: string): Node[] => renderText(parse(stored), {
  names: shown.mentions ?? [],
  me: getCurrentUserId() ?? "",
  file: (id) => pictures().find((p) => p.id.toLowerCase() === id) ?? null,
});
// A stored text in words, on one line (the history), never its stored form.
const readable = (stored: string | null | undefined): string => plainOf(parse(stored), shown.mentions ?? []).replace(/\s+/g, " ");

// An editor gets who may be mentioned, the ticket's pictures, and - with "Add attachments" - a way to attach new ones.
function prepare(editor: RichEditor): void {
  editor.people = mentionable();
  editor.names = shown.mentions ?? [];
  editor.me = getCurrentUserId() ?? "";
  editor.pictures = pictures();
  editor.attach = can("file.add") ? attachPicture : null;
  editor.pictureNote = t("ticketPage.noAttachments");
}

// A picture pasted, dropped or chosen in a text: uploaded, attached to the ticket (one of its attachments), then shown.
// Only the attachments are drawn again - an editor open elsewhere on the page keeps what is typed in it.
async function attachPicture(file: File): Promise<RichPicture | null> {
  const uploaded = await uploadAttachment(file);
  shown = await addTicketFiles(key, [uploaded.id ?? ""]);
  drawFiles();
  const attached = (shown.files ?? []).find((f) => f.id === uploaded.id);
  return attached?.isImage ? { id: attached.id ?? "", url: attached.url ?? "", name: attached.name ?? "" } : null;
}

const ticketPage = (ticketKey: string): string => `ticket.html?key=${encodeURIComponent(ticketKey)}`;
const boardPage = (code: string): string => `board.html?project=${encodeURIComponent(code)}`;

export async function renderTicket(): Promise<void> {
  // The page's editors were made before the screens' language was loaded: their words now.
  for (const id of ["description-input", "environment-input", "comment-input"]) element<RichEditor>(id).relabel();
  wireTitle();
  wireText("description");
  wireText("environment");
  wireFiles();
  wireComments();
  wireDelete();
  wireWatch();
  wireCopy();
  wireLinks();
  wireProcesses();
  wireTime();
  wireMove();
  element("vote").addEventListener("click", () => change(() => voteTicket(key, shown.voted !== true)));
  element("activity-tabs").addEventListener("click", (event) => {
    const chosen = event.target instanceof Element ? event.target.closest<HTMLElement>("[data-tab]") : null;
    if (chosen === null) return;
    event.preventDefault();
    const wanted = chosen.dataset["tab"];
    tab = wanted === "history" ? "history" : wanted === "worklog" ? "worklog" : "comments";
    drawActivity();
  });
  const create = element<TicketCreate>("ticket-create");
  element("add-child").addEventListener("click", () => {
    const kind = shown.childTypes?.[0]?.kind;
    void create.open(shown.project?.code ?? "", {
      ...(shown.id ? { parentId: shown.id, parentLabel: `${shown.key ?? ""} ${shown.title ?? ""}` } : {}),
      ...(kind ? { kind } : {}),
    });
  });
  create.addEventListener("ticket-created", () => void run(() => getTicket(key)));
  await run(() => getTicket(key));
  // Someone else's change on the project is drawn too - not while the title, a text or a comment is edited, or a change is
  // on its way.
  followProject(() => shown.project?.id, () => run(() => getTicket(key)), () => saving || element("title").hidden
    || !element("description-editor").hidden || !element("environment-editor").hidden || editingComment !== "");
}

// Asks the backend (to load or to change) and draws its answer; while a change is on its way the page says so.
async function run(send: () => Promise<TicketDto>, changing = false): Promise<void> {
  if (changing && saving) return;
  saving = changing;
  if (changing) element("saving").textContent = t("common.saving");
  hideError();
  try {
    shown = await send();
  } catch (error) {
    showError(error);
  } finally {
    saving = false;
    element("saving").textContent = "";
    if (shown.id) render(); // also after a refused change: the controls go back to what is saved
  }
}

const change = (send: () => Promise<TicketDto>): void => void run(send, true);

// ---- Drawing --------------------------------------------------------------------------------

function render(): void {
  const ticket = shown;
  const code = ticket.project?.code ?? "";
  document.title = `Arvord · ${ticket.key ?? ""} ${ticket.title ?? ""}`;
  // Opened with a former key (the project's former code, the ticket's key before it moved) or just moved: the address and
  // the requests take the current key (an old one keeps working); a comment the address names stays named.
  if (ticket.key && ticket.key !== key) {
    key = ticket.key;
    history.replaceState(null, "", ticketPage(ticket.key) + location.hash);
  }
  element("ticket").hidden = false;
  element("archived-note").hidden = ticket.project?.isArchived !== true;

  const crumbs: (HTMLElement | string)[] = [pageLink(boardPage(code), ticket.project?.name)];
  if (ticket.parentKey) crumbs.push("/", pageLink(ticketPage(ticket.parentKey), `${ticket.parentKey} ${ticket.parentTitle ?? ""}`));
  crumbs.push("/", textElement("span", ticket.key ?? ""));
  element("crumbs").replaceChildren(...crumbs);

  const type = element("type");
  type.textContent = ticket.type ?? "";
  type.dataset["kind"] = ticket.kind ?? "";
  element("key").textContent = ticket.key ?? "";
  element("flag").hidden = ticket.isFlagged !== true;

  const title = element("title");
  title.textContent = ticket.title ?? "";
  if (can("ticket.edit")) {
    title.dataset["editable"] = "";
    title.tabIndex = 0;
    title.title = t("ticketPage.clickTitle");
  } else {
    delete title.dataset["editable"];
    title.removeAttribute("tabindex");
    title.removeAttribute("title");
  }

  drawWatch();
  const vote = element("vote");
  vote.hidden = ticket.project?.isArchived === true;
  vote.textContent = t(ticket.voted ? "ticketPage.voted" : "ticketPage.vote", { count: ticket.votes ?? 0 });
  vote.setAttribute("aria-pressed", String(ticket.voted === true));
  vote.title = ticket.voted ? t("ticketPage.unvoteHint") : t("ticketPage.voteHint");
  element("attach").hidden = !can("file.add");
  element("copy-ticket").hidden = !can("ticket.create");
  element("move-ticket").hidden = !can("ticket.edit");
  element("add-child").hidden = !can("ticket.create") || (ticket.childTypes ?? []).length === 0;
  element("delete-ticket").hidden = !can("ticket.delete");
  // A menu that offers nothing is not shown; one that was open closes when the page is drawn again.
  for (const menu of document.querySelectorAll<HTMLDetailsElement>(".ticket-menu-group")) {
    menu.hidden = [...menu.querySelectorAll<HTMLButtonElement>(".ticket-menu-body button")].every((b) => b.hidden);
    menu.open = false;
  }

  drawText("description", t("ticketPage.noDescription"));
  drawText("environment", t("ticketPage.notGiven"));
  element("environment-section").hidden = !ticket.environment && !can("ticket.edit");

  drawLinks();
  drawProcesses();
  drawDevelopment();
  drawFiles();
  drawChildren();
  drawActivity();
  drawDetails();
  drawTime();
  jumpToComment();
}

// Opened at a comment (a notification's link): its tab, and the comment in view, once.
function jumpToComment(): void {
  const wanted = location.hash.startsWith("#comment-") ? location.hash.slice(1) : "";
  if (jumped || wanted === "") return;
  jumped = true;
  if (tab !== "comments") {
    tab = "comments";
    drawActivity();
  }
  const comment = document.getElementById(wanted);
  if (comment === null) return;
  comment.scrollIntoView({ block: "center" });
  comment.classList.add("is-highlighted");
}

function drawFiles(): void {
  const files = shown.files ?? [];
  element("files-section").hidden = files.length === 0;
  element("files-count").textContent = files.length === 0 ? "" : String(files.length);
  element("files").replaceChildren(...files.map((f: TicketFileDto) => {
    const item = document.createElement("li");
    item.className = "ticket-file";
    // An image is shown and opens in a tab; any other file is a card that downloads it.
    const link = document.createElement("a");
    link.href = f.url ? apiUrl(f.url) : "#";
    if (f.isImage) {
      link.target = "_blank";
      link.rel = "noopener";
      const picture = document.createElement("img");
      picture.src = apiUrl(f.url ?? "");
      picture.alt = f.name ?? "";
      picture.loading = "lazy";
      link.append(picture);
    } else {
      item.classList.add("is-document");
      link.className = "ticket-file-card";
      link.download = f.name ?? "";
      link.append(textElement("span", fileMark(f.name), "ticket-file-mark"), textElement("span", sizeText(f.size ?? 0), "ticket-file-size"));
    }
    const name = textElement("span", f.name ?? "", "ticket-file-name");
    name.title = f.name ?? "";
    item.append(link, name);
    if (f.canRemove) {
      const remove = textElement("button", "×");
      remove.type = "button";
      remove.title = t("ticketPage.removeAttachment");
      remove.setAttribute("aria-label", t("ticketPage.removeNamed", { name: f.name ?? t("ticketPage.theAttachment") }));
      remove.addEventListener("click", () => change(() => removeTicketFile(key, f.id ?? "")));
      item.append(remove);
    }
    return item;
  }));
}

// A file's kind on its card: its extension ("PDF", "XLSX"), or "FILE" without one.
function statusChip(name: string | null | undefined, category: string | null | undefined): HTMLElement {
  const chip = textElement("span", name ?? "", "ticket-status");
  chip.dataset["category"] = category ?? "";
  return chip;
}

function drawChildren(): void {
  const children = shown.children ?? [];
  element("children-section").hidden = children.length === 0;
  element("children-count").textContent = children.length === 0 ? "" : t("ticketPage.childrenDone", { done: shown.doneChildren ?? 0, count: children.length });
  element("children").replaceChildren(...children.map((c: TicketChildDto) => {
    const item = document.createElement("li");
    item.className = "ticket-child";
    item.append(
      textElement("span", c.type ?? "", "ticket-type"),
      textElement("span", c.key ?? "", "ticket-key"),
      pageLink(ticketPage(c.key ?? ""), c.title),
      statusChip(c.status, c.category),
      avatar(c.ownerName, c.ownerId),
    );
    return item;
  }));
}

function drawActivity(): void {
  for (const link of element("activity-tabs").querySelectorAll<HTMLElement>("[data-tab]")) {
    const on = link.dataset["tab"] === tab;
    link.classList.toggle("is-active", on);
    if (on) link.setAttribute("aria-current", "true");
    else link.removeAttribute("aria-current");
  }
  element("comments-panel").hidden = tab !== "comments";
  element("worklog-panel").hidden = tab !== "worklog";
  element("history-panel").hidden = tab !== "history";
  const logs = shown.worklogs ?? [];
  element("worklogs").replaceChildren(...logs.map(drawWorklog));
  element("worklogs-empty").hidden = logs.length > 0;

  const comments = shown.comments ?? [];
  element("comments").replaceChildren(...comments.map(drawComment));
  element("comments-empty").hidden = comments.length > 0;
  element("comment-form").hidden = !can("comment.add");
  prepare(element<RichEditor>("comment-input")); // its lists only: what is typed in it stays
  element("history").replaceChildren(...(shown.history ?? []).map(drawHistory));
}

function linkButton(label: string, action: () => void): HTMLButtonElement {
  const button = textElement("button", label, "btn-link");
  button.type = "button";
  button.addEventListener("click", action);
  return button;
}

function drawComment(c: TicketCommentDto): HTMLLIElement {
  const id = c.id ?? "";
  const item = document.createElement("li");
  item.className = "ticket-comment";
  item.id = `comment-${id}`;
  const body = document.createElement("div");
  const head = document.createElement("div");
  head.className = "ticket-comment-head";
  head.append(textElement("strong", c.authorName ?? ""), textElement("span", formatDate(c.createdAt)));
  if (c.updatedAt) head.append(textElement("span", t("ticketPage.edited")));
  body.append(head);

  if (editingComment === id) {
    const editor = document.createElement("div");
    editor.className = "ticket-editor";
    const text = document.createElement("bpm-rich-editor");
    text.id = "comment-edit";
    text.setAttribute("label", t("ticketPage.comment"));
    prepare(text);
    text.value = c.body ?? "";
    const buttons = document.createElement("div");
    buttons.className = "confirm-actions";
    const cancel = textElement("button", t("common.cancel"), "btn-secondary");
    cancel.type = "button";
    cancel.addEventListener("click", () => {
      editingComment = "";
      drawActivity();
    });
    const saveButton = textElement("button", t("common.save"), "btn-primary");
    saveButton.type = "button";
    const save = (): void => {
      const value = text.value;
      editingComment = "";
      change(() => editComment(id, value));
    };
    saveButton.addEventListener("click", save);
    text.addEventListener("save", save);
    buttons.append(cancel, saveButton);
    editor.append(text, buttons);
    body.append(editor);
  } else {
    if (confirmingComment === id) {
      head.append(
        textElement("span", t("ticketPage.deleteComment")),
        linkButton(t("backlogPage.keepIt"), () => {
          confirmingComment = "";
          drawActivity();
        }),
        linkButton(t("common.delete"), () => {
          confirmingComment = "";
          change(() => deleteComment(id));
        }),
      );
    } else {
      if (c.canEdit) {
        head.append(linkButton(t("common.edit"), () => {
          editingComment = id;
          drawActivity();
          document.getElementById("comment-edit")?.focus();
        }));
      }
      if (c.canDelete) {
        head.append(linkButton(t("common.delete"), () => {
          confirmingComment = id;
          drawActivity();
        }));
      }
    }
    const text = document.createElement("div");
    text.className = "ticket-comment-body rich-text";
    text.append(...shownText(c.body ?? ""));
    body.append(text, reactions(c));
  }
  item.append(avatar(c.authorName, c.authorId), body);
  return item;
}

// A comment's reactions: a chip per emoji (the caller's own lit, who reacted in its title); with "Add comments" a chip takes
// the caller's back or adds it, and "+ React" offers the backend's choices.
function reactions(c: TicketCommentDto): HTMLElement {
  const row = document.createElement("div");
  row.className = "ticket-reactions";
  const react = (emoji: string): void => change(() => reactToComment(c.id ?? "", emoji));
  for (const r of c.reactions ?? []) {
    const chip = textElement("button", `${r.emoji ?? ""} ${r.count ?? 0}`, "ticket-reaction");
    chip.type = "button";
    chip.classList.toggle("is-mine", r.mine === true);
    chip.setAttribute("aria-pressed", String(r.mine === true));
    chip.title = (r.names ?? []).join(", ");
    chip.disabled = !can("comment.add");
    chip.addEventListener("click", () => react(r.emoji ?? ""));
    row.append(chip);
  }
  if (can("comment.add")) {
    const add = linkButton(t("ticketPage.react"), () => {
      const box = add.getBoundingClientRect();
      const choices = (shown.reactionChoices ?? []).map((emoji) => ({ label: emoji, run: () => react(emoji) }));
      showMenu(element("ticket-menu"), box.left, box.bottom + 4, choices);
    });
    row.append(add);
  }
  return row;
}

function drawHistory(h: TicketHistoryDto): HTMLLIElement {
  const item = document.createElement("li");
  const items = h.items ?? [];
  const lines = h.opened ? [null] : items.length === 0 ? [] : items;
  for (const line of lines) {
    const row = document.createElement("div");
    row.className = "ticket-history-line";
    const who = textElement("strong", h.who ?? "");
    if (line === null) {
      row.append(...tParts("ticketPage.historyOpened", { who }));
    } else if (line.textOnly) {
      // A long text (the description): that it changed - and, when the backend gives it, what it said before, in words.
      row.append(...tParts("ticketPage.historyChangedText", { who, field: textElement("strong", line.field ?? "") }));
      const was = readable(line.from);
      if (was !== "") row.append(textElement("span", t("ticketPage.historySaid", { text: was.length > 140 ? `${was.slice(0, 140)}…` : was }), "ticket-history-was"));
    } else {
      row.append(...tParts("ticketPage.historyChanged", {
        who, field: textElement("strong", line.field ?? ""), from: line.from ?? "—", to: line.to ?? "—",
      }));
    }
    item.append(row);
  }
  item.append(textElement("div", formatDate(h.at), "ticket-history-when"));
  return item;
}

// ---- Details: a field per row; for someone who may work, a control that saves when it changes ----

function drawDetails(): void {
  const ticket = shown;
  const edit = can("ticket.edit");
  const rows: [string, (HTMLElement | string)[]][] = [];

  const moves = can("ticket.transition") ? ticket.moves ?? [] : [];
  const status = textElement("button", `${ticket.status ?? ""}${moves.length > 0 ? " ▾" : ""}`, "ticket-status");
  status.type = "button";
  status.dataset["category"] = ticket.category ?? "";
  status.disabled = moves.length === 0;
  status.title = moves.length > 0 ? t("ticketsPage.changeTheStatus") : "";
  status.setAttribute("aria-haspopup", "menu");
  status.addEventListener("click", () => {
    const box = status.getBoundingClientRect();
    showMenu(element("ticket-menu"), box.left, box.bottom + 4, moves.map((m) => ({
      label: `${m.name ?? ""} → ${m.toStatus ?? ""}`,
      run: () => change(() => moveTicket(key, m.transitionId ?? "")),
    })));
  });
  rows.push([t("common.status"), [status]]);

  // How it ended, while it is done (the backend gives the first resolution when nobody chose one).
  if (ticket.category === "Done") {
    const resolutions = (ticket.resolutions ?? []).map((r): [string, string] => [r.id ?? "", r.name ?? ""]);
    if (resolutions.length > 0) {
      if (ticket.resolutionId && !resolutions.some(([id]) => id === ticket.resolutionId)) resolutions.unshift([ticket.resolutionId, ticket.resolution ?? ""]);
      if (!ticket.resolutionId) resolutions.unshift(["", t("ticketCreate.none")]);
      rows.push([t("ticketPage.resolution"), [select("resolution", resolutions, ticket.resolutionId ?? "", t("ticketPage.resolution"))]]);
    } else {
      rows.push([t("ticketPage.resolution"), [ticket.resolution ?? "—"]]);
    }
  }

  // Its type: another of the same kind the project uses (the backend refuses one whose workflow lacks the status).
  const types = ticket.typeOptions ?? [];
  if (edit && types.length > 1) {
    rows.push([t("common.type"), [select("type", types.map((o): [string, string] => [o.id ?? "", o.name ?? ""]), ticket.typeId ?? "", t("common.type"))]]);
  }

  if (can("ticket.assign")) {
    const people = (ticket.people ?? []).map((p): [string, string] => [p.id ?? "", p.name ?? ""]);
    // Someone who has it but can no longer work in the project stays shown until it is given to another.
    if (ticket.ownerId && !people.some(([id]) => id === ticket.ownerId)) people.unshift([ticket.ownerId, ticket.ownerName ?? ""]);
    const cells: (HTMLElement | string)[] = [avatar(ticket.ownerName, ticket.ownerId), select("owner", [["", t("ticketCreate.nobody")], ...people], ticket.ownerId ?? "", t("boardPage.assignee"))];
    // A shortcut to take it oneself, when one may be given it and has not got it yet.
    const me = getCurrentUserId() ?? "";
    if (me && ticket.ownerId !== me && people.some(([id]) => id === me)) {
      const take = document.createElement("button");
      take.type = "button";
      take.className = "btn-link ticket-take"; // on its own line under the choice
      take.textContent = t("ticketPage.assignToMe");
      take.addEventListener("click", () => change(() => setTicketField(key, "owner", me)));
      cells.push(take);
    }
    rows.push([t("boardPage.assignee"), cells]);
  } else {
    rows.push([t("boardPage.assignee"), [avatar(ticket.ownerName, ticket.ownerId), ticket.ownerName ?? t("ticketPage.nobody")]]);
  }
  rows.push([t("ticketsPage.reporter"), [avatar(ticket.reporterName, ticket.reporterId), ticket.reporterName ?? ""]]);

  rows.push([t("boardPage.priority"), edit
    ? [select("priority", [["", t("ticketCreate.none")], ...(ticket.priorities ?? []).map((p): [string, string] => [p.id ?? "", p.name ?? ""])], ticket.priorityId ?? "", t("boardPage.priority"))]
    : [ticket.priority ?? "—"]]);

  if (ticket.canHaveParent) {
    if (edit) {
      const parents = (ticket.parents ?? []).map((p): [string, string] => [p.id ?? "", `${p.key ?? ""} ${p.title ?? ""}`]);
      const none: [string, string][] = ticket.needsParent ? [] : [["", t("ticketCreate.none")]];
      rows.push([t("boardPage.parent"), [select("parent", [...none, ...parents], ticket.parentId ?? "", t("boardPage.parent"))]]);
    } else {
      rows.push([t("boardPage.parent"), [ticket.parentKey ? pageLink(ticketPage(ticket.parentKey), `${ticket.parentKey} ${ticket.parentTitle ?? ""}`) : "—"]]);
    }
  }

  // What is planned is a standard ticket: it has a sprint (Sprints on) and story points (Estimation on). A sub-task
  // shows its parent's sprint.
  const sprintsOn = hasFeature(ticket.project, "Sprints");
  if (ticket.isPlanned && edit) {
    if (sprintsOn) {
      const sprints = ticket.sprints ?? [];
      const label = (name: string, state: string): string =>
        state === "Active" ? t("ticketCreate.running", { name }) : state === "Closed" ? t("ticketPage.closedSprint", { name }) : name;
      const sprint = select("sprint", [
        ["", t("projectTabs.backlog")],
        ...sprints.map((s): [string, string] => [s.id ?? "", label(s.name ?? "", s.state ?? "")]),
      ], ticket.sprintId ?? "", t("ticketsPage.sprint"));
      // The closed sprint it is in is listed to show it; a ticket is not put back in a closed sprint.
      for (const option of sprint.options) {
        option.disabled = sprints.some((s) => s.id === option.value && s.state === "Closed");
      }
      rows.push([t("ticketsPage.sprint"), [sprint]]);
    }
    if (hasFeature(ticket.project, "Estimation")) {
      const points = document.createElement("input");
      points.type = "number";
      points.min = "0";
      points.max = "9999.9";
      points.step = "0.5";
      points.value = ticket.storyPoints === null || ticket.storyPoints === undefined ? "" : String(ticket.storyPoints);
      points.setAttribute("aria-label", t("boardPage.storyPoints"));
      points.addEventListener("change", () => change(() => setTicketField(key, "points", points.value.trim() || null)));
      rows.push([t("ticketsPage.points"), [points]]);
    }
  } else if (ticket.isPlanned) {
    if (sprintsOn) rows.push([t("ticketsPage.sprint"), [ticket.sprint ?? "—"]]);
    if (hasFeature(ticket.project, "Estimation")) {
      rows.push([t("ticketsPage.points"), [ticket.storyPoints === null || ticket.storyPoints === undefined ? "—" : String(ticket.storyPoints)]]);
    }
  } else if (ticket.kind === "SubTask" && sprintsOn) {
    rows.push([t("ticketsPage.sprint"), [ticket.sprint ?? "—"]]);
  }

  rows.push([t("ticketPage.startDate"), [dayBox("startdate", ticket.startDate, t("ticketPage.startDate"))]], [t("ticketPage.dueDate"), [dayBox("dueDate", ticket.dueDate, t("ticketPage.dueDate"))]]);

  if (edit) {
    const flag = document.createElement("input");
    flag.type = "checkbox";
    flag.checked = ticket.isFlagged === true;
    flag.setAttribute("aria-label", t("ticketPage.flagged"));
    flag.addEventListener("change", () => change(() => setTicketField(key, "flagged", String(flag.checked))));
    rows.push([t("ticketPage.flagged"), [flag]]);
  } else {
    rows.push([t("ticketPage.flagged"), [ticket.isFlagged ? t("common.yes") : t("common.no")]]);
  }

  // The project's versions and components: shown when the ticket has some, or the caller may give it some.
  const parts: [string, PartWords, readonly Part[], readonly Part[], (ids: string[]) => Promise<TicketDto>][] = [
    [t("ticketPage.fixVersions"), { remove: (name) => t("ticketPage.removeFixVersion", { name }), add: t("ticketPage.addFixVersion") },
      ticket.fixVersions ?? [], ticket.versionOptions ?? [], (ids) => setTicketVersions(key, "Fix", ids)],
    [t("ticketPage.affectsVersions"), { remove: (name) => t("ticketPage.removeAffectsVersion", { name }), add: t("ticketPage.addAffectsVersion") },
      ticket.affectsVersions ?? [], ticket.versionOptions ?? [], (ids) => setTicketVersions(key, "Affects", ids)],
    [t("ticketPage.components"), { remove: (name) => t("ticketPage.removeComponent", { name }), add: t("ticketPage.addComponent") },
      ticket.components ?? [], ticket.componentOptions ?? [], (ids) => setTicketComponents(key, ids)],
  ];
  for (const [label, words, chosen, options, save] of parts) {
    if (chosen.length > 0 || (edit && options.length > 0)) rows.push([label, [partsBox(chosen, options, words, save)]]);
  }

  rows.push([t("ticketPage.labels"), [labelsBox()]]);
  rows.push([t("ticketPage.watchers"), [watchersBox()]]);
  for (const field of ticket.fields ?? []) rows.push([field.required ? `${field.name ?? ""} *` : field.name ?? "", [fieldControl(field, edit)]]);

  element("details").replaceChildren(...rows.flatMap(pair));
  element("times").replaceChildren(
    ...pair([t("ticketPage.created"), [formatDate(ticket.createdAt)]]),
    ...pair([t("ticketsPage.updated"), [formatDate(ticket.updatedAt)]]),
    ...(ticket.resolvedAt ? pair([t("ticketPage.resolved"), [formatDate(ticket.resolvedAt)]]) : []),
  );
}

// A day the caller may plan (yyyy-MM-dd; emptied clears it), or the day in words.
function dayBox(field: string, value: string | null | undefined, label: string): HTMLElement | string {
  if (!can("ticket.schedule")) return formatDay(value);
  const input = document.createElement("input");
  input.type = "date";
  input.value = value ?? "";
  input.setAttribute("aria-label", label);
  input.addEventListener("change", () => change(() => setTicketField(key, field, input.value || null)));
  return input;
}

/** A version or a component of the project. */
type Part = { id?: string; name?: string | null };
/** What a row of versions or components says on its × and its "+ Add". */
type PartWords = { remove: (name: string) => string; add: string };

// The ticket's versions or components as chips; someone who may edit takes one off with × and adds one of the project's
// with "+ Add" (the row's name says what; each change sends the whole list).
function partsBox(chosen: readonly Part[], options: readonly Part[], words: PartWords, save: (ids: string[]) => Promise<TicketDto>): HTMLElement {
  const ids = chosen.map((p) => p.id ?? "");
  const box = document.createElement("div");
  box.className = "ticket-chips";
  for (const part of chosen) {
    const chip = textElement("span", part.name ?? "", "ticket-label is-part");
    if (can("ticket.edit")) {
      const remove = textElement("button", "×");
      remove.type = "button";
      remove.setAttribute("aria-label", words.remove(part.name ?? ""));
      remove.addEventListener("click", () => change(() => save(ids.filter((id) => id !== part.id))));
      chip.append(remove);
    }
    box.append(chip);
  }
  const others = can("ticket.edit") ? options.filter((o) => !ids.includes(o.id ?? "")) : [];
  if (others.length > 0) {
    const add = document.createElement("select");
    add.setAttribute("aria-label", words.add);
    add.replaceChildren(new Option(t("ticketPage.addPart"), ""), ...others.map((o) => new Option(o.name ?? "", o.id ?? "")));
    add.addEventListener("change", () => {
      if (add.value) change(() => save([...ids, add.value]));
    });
    box.append(add);
  } else if (chosen.length === 0) {
    box.append("—");
  }
  return box;
}

function pair([label, value]: [string, (HTMLElement | string)[]]): HTMLElement[] {
  const cell = document.createElement("dd");
  cell.append(...value);
  return [textElement("dt", label), cell];
}

// A field's choices; choosing one saves it ("" clears the field).
function select(field: string, items: [string, string][], value: string, label: string): HTMLSelectElement {
  const control = document.createElement("select");
  control.setAttribute("aria-label", label);
  control.replaceChildren(...items.map(([id, name]) => new Option(name, id)));
  control.value = value;
  control.addEventListener("change", () => change(() => setTicketField(key, field, control.value || null)));
  return control;
}

// ---- Labels, watchers, custom fields --------------------------------------------------------

// The labels as chips; someone who may work removes one with × and adds one by typing (the project's labels are offered).
function labelsBox(): HTMLElement {
  const names = shown.labels ?? [];
  const box = document.createElement("div");
  box.className = "ticket-chips";
  for (const name of names) {
    const chip = textElement("span", name, "ticket-label");
    if (can("ticket.edit")) {
      const remove = textElement("button", "×");
      remove.type = "button";
      remove.setAttribute("aria-label", t("ticketPage.removeLabel", { name }));
      remove.addEventListener("click", () => change(() => setTicketLabels(key, names.filter((n) => n !== name))));
      chip.append(remove);
    }
    box.append(chip);
  }
  if (!can("ticket.edit")) {
    if (names.length === 0) box.append("—");
    return box;
  }
  const input = document.createElement("input");
  input.placeholder = t("ticketPage.addLabel");
  input.setAttribute("aria-label", t("ticketPage.addLabel"));
  input.setAttribute("list", "label-options");
  const options = document.createElement("datalist");
  options.id = "label-options";
  options.replaceChildren(...(shown.labelOptions ?? []).filter((n) => !names.includes(n)).map((n) => new Option(n)));
  input.addEventListener("keydown", (event) => {
    if (event.key !== "Enter") return;
    event.preventDefault();
    const name = input.value.trim();
    if (name !== "") change(() => setTicketLabels(key, [...names, name]));
  });
  input.addEventListener("change", () => {
    const name = input.value.trim();
    if (name !== "" && (shown.labelOptions ?? []).includes(name)) change(() => setTicketLabels(key, [...names, name]));
  });
  box.append(input, options);
  return box;
}

const watcherIds = (): string[] => (shown.watchers ?? []).map((w) => w.id ?? "");

// The watchers; someone who may work adds anyone who can see the project and removes any of them.
function watchersBox(): HTMLElement {
  const box = document.createElement("div");
  box.className = "ticket-chips";
  const watchers = shown.watchers ?? [];
  for (const w of watchers) {
    const chip = document.createElement("span");
    chip.className = "ticket-person";
    chip.append(avatar(w.name, w.id), textElement("span", w.name ?? ""));
    if (can("ticket.watchers")) {
      const remove = textElement("button", "×");
      remove.type = "button";
      remove.setAttribute("aria-label", t("ticketPage.stopWatching", { name: w.name ?? "" }));
      remove.addEventListener("click", () => change(() => setTicketWatchers(key, watcherIds().filter((id) => id !== w.id))));
      chip.append(remove);
    }
    box.append(chip);
  }
  const others = (shown.mentionable ?? []).filter((p) => !watcherIds().includes(p.id ?? ""));
  if (can("ticket.watchers") && others.length > 0) {
    const add = document.createElement("select");
    add.setAttribute("aria-label", t("ticketPage.addWatcher"));
    add.replaceChildren(new Option(t("ticketPage.addWatcherOption"), ""), ...others.map((p) => new Option(p.name ?? "", p.id ?? "")));
    add.addEventListener("change", () => {
      if (add.value) change(() => setTicketWatchers(key, [...watcherIds(), add.value]));
    });
    box.append(add);
  } else if (watchers.length === 0) {
    box.append("—");
  }
  return box;
}

// The Watch button: anyone who can see the ticket starts or stops watching it themselves.
function drawWatch(): void {
  const me = getCurrentUserId() ?? "";
  const watching = shown.watching === true;
  const count = (shown.watchers ?? []).length;
  const button = element("watch");
  button.textContent = watching
    ? count > 1 ? t("ticketPage.watchingCount", { count }) : t("ticketPage.watching")
    : count > 0 ? t("ticketPage.watchCount", { count }) : t("ticketPage.watch");
  button.setAttribute("aria-pressed", String(watching));
  button.title = watching ? t("ticketPage.unwatchHint") : t("ticketPage.watchHint");
  button.dataset["me"] = me;
}

function wireWatch(): void {
  element("watch").addEventListener("click", () => {
    const me = getCurrentUserId() ?? "";
    const now = watcherIds();
    change(() => setTicketWatchers(key, shown.watching === true ? now.filter((id) => id !== me) : [...now, me]));
  });
}

// A custom field's control (it saves when it changes) or, for someone who may only see, its value.
function fieldControl(field: TicketFieldDto, can: boolean): HTMLElement | string {
  if (!can) return field.shown ?? "—";
  const name = `field:${field.id ?? ""}`;
  const label = field.name ?? "";
  const none: [string, string][] = field.required && field.value ? [] : [["", t("ticketCreate.none")]];
  switch (field.type) {
    case "Option":
      return select(name, [...none, ...(field.options ?? []).map((o): [string, string] => [o.id ?? "", o.name ?? ""])], field.value ?? "", label);
    case "User": {
      const people = (shown.mentionable ?? []).map((p): [string, string] => [p.id ?? "", p.name ?? ""]);
      if (field.value && !people.some(([id]) => id === field.value)) people.unshift([field.value, field.shown ?? ""]);
      return select(name, [...none, ...people], field.value ?? "", label);
    }
    case "Bool":
      return select(name, [...none, ["true", t("common.yes")], ["false", t("common.no")]], field.value ?? "", label);
    default: {
      const input = document.createElement("input");
      input.type = field.type === "Number" ? "number" : field.type === "Date" ? "date" : "text";
      if (field.type === "Number") input.step = "any";
      input.value = field.value ?? "";
      input.setAttribute("aria-label", label);
      input.addEventListener("change", () => change(() => setTicketField(key, name, input.value.trim() || null)));
      return input;
    }
  }
}

// ---- Linked tickets ---------------------------------------------------------------------------

// A link's ×, for someone who may link.
function removeButton(label: string, run: () => void): HTMLButtonElement {
  const remove = textElement("button", "×", "ticket-remove");
  remove.type = "button";
  remove.title = t("ticketPage.removeLink");
  remove.setAttribute("aria-label", label);
  remove.addEventListener("click", run);
  return remove;
}

function drawLinks(): void {
  const links = shown.links ?? [];
  const webLinks = shown.webLinks ?? [];
  const types = shown.linkTypes ?? [];
  const count = links.length + webLinks.length;
  element("links-section").hidden = count === 0 && !can("ticket.link");
  element("links-count").textContent = count === 0 ? "" : String(count);
  element("links").replaceChildren(...links.map((l: TicketLinkDto) => {
    const item = document.createElement("li");
    item.className = "ticket-link";
    item.append(
      textElement("span", l.phrase ?? "", "ticket-link-phrase"),
      textElement("span", l.key ?? "", "ticket-key"),
      pageLink(ticketPage(l.key ?? ""), l.title),
      statusChip(l.status, l.category),
    );
    if (can("ticket.link")) item.append(removeButton(t("ticketPage.removeLinkTo", { name: l.key ?? "" }), () => change(() => removeTicketLink(key, l.id ?? ""))));
    return item;
  }));
  // A web page opens in a new tab, never with this page as its opener.
  element("web-links").replaceChildren(...webLinks.map((w) => {
    const item = document.createElement("li");
    item.className = "ticket-link";
    const page = textElement("a", w.title || w.url || "");
    if (safeLink(w.url ?? "")) page.href = w.url ?? "";
    page.title = w.url ?? "";
    page.target = "_blank";
    page.rel = "noopener noreferrer";
    item.append(textElement("span", t("ticketPage.webPage"), "ticket-link-phrase"), page);
    if (can("ticket.link")) {
      item.append(removeButton(t("ticketPage.removeLinkTo", { name: w.title || w.url || "" }), () => change(() => removeWebLink(key, w.id ?? ""))));
    }
    return item;
  }));
  element("web-link-form").hidden = !can("ticket.link");
  const form = element("link-form");
  form.hidden = !can("ticket.link") || types.length === 0;
  const kind = element<HTMLSelectElement>("link-type");
  const was = kind.value;
  // Each type read from this ticket's side: "blocks" (it is the source) or "is blocked by" (the other is).
  kind.replaceChildren(...types.flatMap((t) => {
    const outward = new Option(t.outward ?? "", `${t.id ?? ""}|out`);
    return t.inward === t.outward ? [outward] : [outward, new Option(t.inward ?? "", `${t.id ?? ""}|in`)];
  }));
  if (was && [...kind.options].some((o) => o.value === was)) kind.value = was;
}

function wireLinks(): void {
  const form = element<HTMLFormElement>("link-form");
  const input = element<HTMLInputElement>("link-key");
  form.addEventListener("submit", (event) => {
    event.preventDefault();
    const [typeId = "", side] = element<HTMLSelectElement>("link-type").value.split("|");
    const other = input.value.trim().toUpperCase();
    if (typeId === "" || other === "") return;
    change(async () => {
      const ticket = await addTicketLink(key, typeId, other, side !== "in");
      input.value = ""; // kept when it was refused
      return ticket;
    });
  });
  const web = element<HTMLFormElement>("web-link-form");
  web.addEventListener("submit", (event) => {
    event.preventDefault();
    const url = element<HTMLInputElement>("web-link-url").value.trim();
    const title = element<HTMLInputElement>("web-link-title").value.trim();
    change(async () => {
      const ticket = await addWebLink(key, url, title || null);
      web.reset(); // kept when it was refused
      return ticket;
    });
  });
}

// ---- Processes started from it ----------------------------------------------------------------

function drawProcesses(): void {
  const processes = shown.processes ?? [];
  const startable = shown.startable ?? [];
  element("processes-section").hidden = processes.length === 0 && startable.length === 0;
  element("processes-count").textContent = processes.length === 0 ? "" : String(processes.length);
  element("processes-empty").hidden = processes.length > 0;
  element("processes").replaceChildren(...processes.map((p: TicketProcessDto) => {
    const item = document.createElement("li");
    item.className = "ticket-process";
    const state = document.createElement("bpm-status");
    state.setAttribute("status", p.status ?? "");
    item.append(
      pageLink(`task.html?no=${p.number ?? ""}`, requestNo(p.number)),
      textElement("span", p.name ?? "", "ticket-process-name"),
      state,
    );
    return item;
  }));
  element("process-form").hidden = startable.length === 0;
  element<HTMLSelectElement>("process-template").replaceChildren(...startable.map((o) => new Option(o.name ?? "", o.id ?? "")));
}

function wireProcesses(): void {
  element("process-form").addEventListener("submit", (event) => {
    event.preventDefault();
    const template = element<HTMLSelectElement>("process-template").value;
    if (template === "") return;
    // The start form opens with the ticket; starting it keeps the ticket on the process.
    location.assign(`task.html?template=${encodeURIComponent(template)}&ticket=${encodeURIComponent(shown.key ?? key)}`);
  });
}

// ---- Development: what the code host told of it -----------------------------------------------

// Its requests (their state as a status chip: open blue, merged green, closed grey), its branches, its latest commits and how
// many there are. Every link goes to the code host, in a new tab, never with this page as its opener.
function drawDevelopment(): void {
  const development = shown.development;
  element("development-section").hidden = !development;
  if (!development) return;
  const commits = development.commits ?? [];
  const more = (development.commitCount ?? 0) - commits.length;
  element("development").replaceChildren(
    ...(development.requests ?? []).map((r) => {
      const state = textElement("span", t(r.state === "Merged" ? "ticketPage.merged" : r.state === "Closed" ? "ticketPage.closedRequest" : "ticketPage.openRequest"), "ticket-status");
      state.dataset["category"] = r.state === "Merged" ? "Done" : r.state === "Closed" ? "ToDo" : "InProgress";
      return codeRow(state, r, `#${r.ref ?? ""} ${r.title ?? ""}`, `${r.repository ?? ""} · ${r.sourceBranch ?? ""} → ${r.targetBranch ?? ""}`);
    }),
    ...(development.branches ?? []).map((b) => codeRow(textElement("span", t("ticketPage.branch"), "ticket-link-phrase"), b, b.ref ?? "", b.repository ?? "")),
    ...commits.map((c) => codeRow(textElement("span", (c.ref ?? "").slice(0, 7), "ticket-link-phrase"), c, c.title ?? c.ref ?? "",
      [c.author, formatDate(c.at)].filter(Boolean).join(" · "))),
    ...(more > 0 ? [textElement("li", t("ticketPage.moreCommits", { count: more }), "ticket-note")] : []),
  );
}

function codeRow(lead: HTMLElement, item: CodeItemDto, words: string, note: string): HTMLLIElement {
  const row = document.createElement("li");
  row.className = "ticket-link";
  const link = textElement("a", words);
  if (safeLink(item.url ?? "")) link.href = item.url ?? "";
  link.title = item.url ?? "";
  link.target = "_blank";
  link.rel = "noopener noreferrer";
  row.append(lead, link, textElement("span", note, "ticket-note"));
  return row;
}

// ---- Time tracking ----------------------------------------------------------------------------

function drawTime(): void {
  const ticket = shown;
  const estimate = ticket.estimateMinutes ?? 0;
  const spent = ticket.spentMinutes ?? 0;
  element("time").hidden = !can("worklog.add") && !can("ticket.edit") && estimate === 0 && spent === 0;
  const bar = element("time-bar");
  bar.hidden = estimate === 0 && spent === 0;
  const whole = Math.max(estimate, spent, 1);
  const done = element("time-done");
  done.style.width = `${Math.round((spent / whole) * 100)}%`;
  done.classList.toggle("is-over", estimate > 0 && spent > estimate);
  bar.setAttribute("aria-label", ticket.estimate
    ? t("ticketPage.loggedOf", { spent: ticket.spent ?? t("ticketPage.noTime"), estimate: ticket.estimate })
    : t("ticketPage.logged", { spent: ticket.spent ?? t("ticketPage.noTime") }));

  // Remaining: as someone set it, else (empty) the estimate less the time logged - the placeholder says which it is.
  const set = ticket.remainingMinutes === 0 ? "0" : ticket.remainingMinutes === null || ticket.remainingMinutes === undefined ? "" : ticket.remaining;
  const rows: [string, (HTMLElement | string)[]][] = [
    [t("ticketPage.estimate"), [durationBox("estimate", ticket.estimate, t("ticketPage.estimateHint"), t("ticketPage.estimate"), ticket.estimate)]],
    [t("ticketPage.loggedTime"), [ticket.spent ?? "—"]],
    [t("ticketPage.remaining"), [durationBox("remaining", set, ticket.remaining && !set
      ? t("ticketPage.fromEstimate", { remaining: ticket.remaining }) : t("ticketPage.remainingHint"), t("ticketPage.remaining"), ticket.remaining)]],
  ];
  element("time-numbers").replaceChildren(...rows.flatMap(pair));
  element("log-work").hidden = !can("worklog.add");
}

// A duration someone who may edit sets ("2h 30m"; emptied clears it), or its words.
function durationBox(
  field: string, value: string | null | undefined, placeholder: string, label: string, words: string | null | undefined,
): HTMLElement | string {
  if (!can("ticket.edit")) return words ?? "—";
  const input = document.createElement("input");
  input.value = value ?? "";
  input.placeholder = placeholder;
  input.setAttribute("aria-label", label);
  input.addEventListener("change", () => change(() => setTicketField(key, field, input.value.trim() || null)));
  return input;
}

// Log work in a window (2026-12-10, README "To do" 6 B): the time spent, when it was done (now, on the person's clock), the
// remaining estimate - empty leaves it as it is, for someone who may edit the ticket - and what was done. A refusal stays in
// the window with what was typed.
function wireTime(): void {
  const dialog = element<HTMLDialogElement>("log-dialog");
  const form = dialog.querySelector("form")!;
  const field = (name: string): HTMLInputElement => form.elements.namedItem(name) as HTMLInputElement;
  const [duration, when, remaining, note] = [field("duration"), field("when"), field("remaining"), field("note")];
  const error = dialog.querySelector<HTMLElement>("[data-error]")!;
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  element("log-work").addEventListener("click", () => {
    form.reset();
    when.value = toLocalInput(new Date().toISOString());
    remaining.placeholder = shown.remaining ? t("ticketPage.remainingNow", { remaining: shown.remaining }) : t("ticketPage.remainingHint");
    form.querySelector<HTMLElement>("[data-remaining]")!.hidden = !can("ticket.edit");
    error.hidden = true;
    dialog.showModal();
    duration.focus();
  });
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    error.hidden = true;
    try {
      let ticket = await logWork(key, duration.value.trim(), fromLocalInput(when.value), note.value.trim() || null);
      const left = remaining.value.trim();
      if (left !== "" && can("ticket.edit")) ticket = await setTicketField(key, "remaining", left);
      shown = ticket;
      tab = "worklog";
      dialog.close();
      render();
    } catch (failure) {
      error.textContent = errorText(failure);
      error.hidden = false;
    }
  });
}

function drawWorklog(w: TicketWorklogDto): HTMLLIElement {
  const id = w.id ?? "";
  const item = document.createElement("li");
  item.className = "ticket-comment";
  const body = document.createElement("div");
  const head = document.createElement("div");
  head.className = "ticket-comment-head";
  head.append(...tParts("ticketPage.workLogged", { who: textElement("strong", w.userName ?? ""), duration: w.duration ?? "" }), textElement("span", formatDay(w.startedAt)));
  if (w.canRemove) {
    if (confirmingLog === id) {
      head.append(
        textElement("span", t("ticketPage.removeTime")),
        linkButton(t("backlogPage.keepIt"), () => {
          confirmingLog = "";
          drawActivity();
        }),
        linkButton(t("common.remove"), () => {
          confirmingLog = "";
          change(() => removeWorklog(key, id));
        }),
      );
    } else {
      head.append(linkButton(t("common.remove"), () => {
        confirmingLog = id;
        drawActivity();
      }));
    }
  }
  body.append(head);
  if (w.note) body.append(textElement("p", w.note, "ticket-comment-body"));
  item.append(avatar(w.userName, w.userId), body);
  return item;
}

function wireCopy(): void {
  element("copy-ticket").addEventListener("click", async () => {
    hideError();
    element("saving").textContent = t("ticketPage.copying");
    try {
      const copy = await copyTicket(key);
      location.assign(ticketPage(copy.key ?? ""));
    } catch (error) {
      element("saving").textContent = "";
      showError(error);
    }
  });
}

// ---- Editing in place -----------------------------------------------------------------------

function wireTitle(): void {
  const title = element("title");
  const edit = (): void => {
    if (!can("ticket.edit") || title.dataset["editable"] === undefined) return;
    const input = document.createElement("input");
    input.className = "ticket-title-input";
    input.value = shown.title ?? "";
    input.maxLength = 255;
    input.setAttribute("aria-label", t("ticketCreate.title"));
    let done = false;
    const finish = (keep: boolean): void => {
      if (done) return;
      done = true;
      const value = input.value.trim();
      input.remove();
      title.hidden = false;
      if (keep && value !== "" && value !== (shown.title ?? "")) change(() => setTicketField(key, "title", value));
    };
    input.addEventListener("keydown", (event) => {
      if (event.key === "Enter") finish(true);
      else if (event.key === "Escape") finish(false);
    });
    input.addEventListener("blur", () => finish(true));
    // The heading stays in the page (hidden) while its text is edited beside it.
    title.hidden = true;
    title.after(input);
    input.focus();
    input.select();
  };
  title.addEventListener("click", edit);
  title.addEventListener("keydown", (event) => {
    if (event.key === "Enter") edit();
  });
}

/** The ticket's two rich texts, each a section with Edit (its elements: "<field>", "<field>-editor", "edit-<field>"…). */
type TextField = "description" | "environment";

function drawText(field: TextField, empty: string): void {
  const stored = shown[field] ?? "";
  const text = element(field);
  if (stored) text.replaceChildren(...shownText(stored));
  else text.textContent = empty;
  text.classList.toggle("is-empty", !stored);
  element(`edit-${field}`).hidden = !can("ticket.edit") || !element(`${field}-editor`).hidden;
}

function wireText(field: TextField): void {
  const text = element(field);
  const editor = element(`${field}-editor`);
  const input = element<RichEditor>(`${field}-input`);
  const edit = element(`edit-${field}`);
  const show = (editing: boolean): void => {
    editor.hidden = !editing;
    text.hidden = editing;
    edit.hidden = editing || !can("ticket.edit");
  };
  edit.addEventListener("click", () => {
    prepare(input);
    input.value = shown[field] ?? "";
    show(true);
    input.focus();
  });
  element(`${field}-cancel`).addEventListener("click", () => show(false));
  const save = (): void => {
    const value = input.value; // the document, or "" when it was emptied
    show(false);
    change(() => setTicketField(key, field, value || null));
  };
  element(`${field}-save`).addEventListener("click", save);
  input.addEventListener("save", save);
}

// Move to another project: the backend's form says where it may go (or why it cannot); choosing a project offers its
// types of the ticket's kind, a type its statuses. The answer is the ticket there - render puts its new key in the address.
function wireMove(): void {
  const dialog = element<HTMLDialogElement>("move-dialog");
  const form = dialog.querySelector("form")!;
  const pick = (name: string): HTMLSelectElement => form.elements.namedItem(name) as HTMLSelectElement;
  const [project, type, status] = [pick("project"), pick("type"), pick("status")];
  const error = dialog.querySelector<HTMLElement>("[data-error]")!;
  let moving: TicketMoveFormDto = {};
  const fill = (select: HTMLSelectElement, items: readonly { id?: string | null; name?: string | null }[]): void =>
    select.replaceChildren(...items.map((i) => new Option(i.name ?? "", i.id ?? "")));
  const types = (): readonly MoveType[] => (moving.projects ?? []).find((p) => p.code === project.value)?.types ?? [];
  const showStatuses = (): void => fill(status, types().find((t) => t.id === type.value)?.statuses ?? []);
  const showTypes = (): void => {
    fill(type, types());
    showStatuses();
  };
  project.addEventListener("change", showTypes);
  type.addEventListener("change", showStatuses);
  dialog.querySelector("[data-close]")?.addEventListener("click", () => dialog.close());
  element("move-ticket").addEventListener("click", async () => {
    hideError();
    try {
      moving = await getTicketMoveForm(key);
    } catch (failure) {
      showError(failure);
      return;
    }
    const targets = moving.projects ?? [];
    const problem = moving.problem || (targets.length === 0 ? t("ticketPage.noOtherProject") : "");
    const subTasks = moving.subTasks ?? 0;
    const text = element("move-text");
    text.textContent = problem || (subTasks > 0 ? t(subTasks === 1 ? "ticketPage.subTaskMovesOne" : "ticketPage.subTaskMovesMany", { count: subTasks }) : "");
    text.hidden = text.textContent === "";
    for (const select of [project, type, status]) select.parentElement!.hidden = problem !== "";
    element("move-submit").hidden = problem !== "";
    fill(project, targets.map((p) => ({ id: p.code, name: p.name })));
    showTypes();
    error.hidden = true;
    dialog.showModal();
  });
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    error.hidden = true;
    try {
      shown = await moveTicketToProject(key, { projectCode: project.value, typeId: type.value, statusId: status.value });
      dialog.close();
      render();
    } catch (failure) {
      error.textContent = errorText(failure);
      error.hidden = false;
    }
  });
}

/** A type the ticket may take in the project it moves to, with its statuses. */
type MoveType = NonNullable<NonNullable<TicketMoveFormDto["projects"]>[number]["types"]>[number];

function wireFiles(): void {
  const input = element<HTMLInputElement>("attach-input");
  element("attach").addEventListener("click", () => input.click());
  input.addEventListener("change", () => {
    const files = [...(input.files ?? [])];
    input.value = "";
    if (files.length === 0) return;
    // Uploaded first (each becomes a file of the caller's), then attached to the ticket in one request.
    change(async () => {
      const ids: string[] = [];
      for (const file of files) ids.push((await uploadAttachment(file)).id ?? "");
      return addTicketFiles(key, ids);
    });
  });
}

function wireComments(): void {
  const form = element<HTMLFormElement>("comment-form");
  const input = element<RichEditor>("comment-input");
  form.addEventListener("submit", (event) => {
    event.preventDefault();
    const body = input.value;
    if (body === "") return;
    change(async () => {
      const ticket = await addComment(key, body);
      input.value = ""; // kept when it was refused
      return ticket;
    });
  });
  input.addEventListener("save", () => form.requestSubmit());
}

function wireDelete(): void {
  const confirm = element("delete-confirm");
  element("delete-ticket").addEventListener("click", () => {
    confirm.hidden = false;
  });
  // The "+ Add" and "⋯" menus close when one of their items is chosen or anything outside them is clicked.
  document.addEventListener("click", (event) => {
    const target = event.target as HTMLElement;
    for (const menu of document.querySelectorAll<HTMLDetailsElement>(".ticket-menu-group[open]")) {
      if (!menu.contains(target) || target.closest(".ticket-menu-body button")) menu.open = false;
    }
  });
  element("delete-no").addEventListener("click", () => {
    confirm.hidden = true;
  });
  element("delete-yes").addEventListener("click", async () => {
    confirm.hidden = true;
    hideError();
    try {
      const gone = await deleteTicket(key);
      location.assign(boardPage(gone.projectCode ?? shown.project?.code ?? ""));
    } catch (error) {
      showError(error);
    }
  });
}
