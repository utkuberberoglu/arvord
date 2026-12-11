---
name: BPM Mobile — Experience spine
status: draft (M0, waiting for the user's approval)
updated: 2026-10-28
companion: DESIGN.md (tokens, components), mockup.html (the main screens)
words: a run is a "process" (never "request"); the starter is the "Initiator" / "Started by"; "Process No."; ticket (not issue)
---

# BPM Mobile — Experience spine

How the phone app behaves: every screen, its states and the flows between them. Visuals and component names are in
`DESIGN.md`. All visible text is English and lives in `Mobile/lib/l10n/` from day one; dates and times follow the
device's locale. Texts that come from the backend (validation, lockout, "waits for", "nobody can act") are shown as
they come — the app never rewrites them.

## 1. Navigation model

- **Shell:** bottom tabs **Home · Processes · Projects · Chat** (user decisions 2026-10-29: Notifications is not a tab;
  2026-10-30: work tracking gets the Projects tab, its icon violet as the web menu's).
  Each tab keeps its own stack; tapping the selected tab scrolls to top, a second tap pops to the tab's root. The only
  number on a tab is **Chat's**: the unread messages that came since the person last opened Chat — opening the tab takes
  it away, the next message brings it back (counted from there).
- **Me** is not a tab: the avatar top right opens it as a 90% sheet with its own inner navigation (sub-pages slide
  inside the sheet). Closing it returns exactly where the person was. **The avatar carries the notifications' number**
  in red on its corner: the tasks waiting for the person and the ticket notifications they have not read; Me's first row
  is **Notifications** (§10).
- **Search** in the top bar is contextual: Home and Processes → process search; Chat → Jump to; Notifications → none.
- **Native vs WebView:** only process pages are web (forms, reports, process data lists), always inside a native screen
  with a native top bar and native action bar. Everything else is native.
- **≥ 600 dp:** navigation rail + two panes. Home: list | the opened task; Processes: groups | process page, process
  page | flow; Chat: conversations | conversation (a thread replaces the right pane with a back button);
  Notifications: list | ticket. Me opens as a centred 480 dp dialog.
- **Orientation:** phones stay portrait except the meeting stage, the image viewer and WebView screens (reports with wide
  tables), which rotate. Tablets rotate everywhere.
- **Android back** = native back everywhere (inside a WebView it goes back in the page's own history first, then closes
  the screen). Edge-swipe back on iOS everywhere except the meeting stage.
- **Pull to refresh** on every list screen. Live news (`task.*`, `message.*`, `notify`, `notice*`, `presence`,
  `meeting.*`) update screens in place without moving what the person is reading.

## 2. App start

| Situation | What happens |
|---|---|
| Very first launch | Splash (company `splash.png` on white) → `GET api/Info` → Sign in. |
| Later launch with a session | Splash → refresh token from the secure store → (biometric lock if on) → Home. Splash shows at most ~1 s; Home draws its skeleton while loading. |
| App older than the server allows (`api/Info` minimum app version) | Blocking screen **"Update required"** — "This version of the app no longer works with {Company}'s server. Install the latest version." Button **Open store** (hidden when the build has no store link). |
| Server older than the app needs | Blocking screen **"The server needs an update"** — "This app needs a newer server. Ask your administrator to update it." Button **Try again**. |
| Server unreachable at start | Splash stays with **"Cannot reach {Company}'s server. Check your connection."** + **Try again**. |
| Session ended (refresh refused, password changed elsewhere, "Sign out everywhere") | Sign in screen with the strip "Your session ended. Sign in again." |
| Biometric lock on | On every cold start and when the app returns after **more than 1 minute** in the background: lock screen (company logo, "{Company} is locked", **Unlock** — Face ID / fingerprint prompt opens by itself once). Fallback: the device passcode via the system prompt; **Sign out** link below. Content is never drawn behind it. |
| App goes to the background | The app switcher shows a white cover with the company logo (content hidden); screenshots stay allowed. |

## 3. Sign in

One screen, two steps. Top: company logo (56, rounded square), company name (`displaySmall`), "Sign in with your work
e-mail." Fields: **Work e-mail** (e-mail keyboard, autofill username), **Password** (show / hide, autofill password).
**Sign in** primary, full width. Below: "Forgot your password? Ask your administrator for a sign-in link." (no reset by
e-mail, by design). No "Keep me signed in" — the app always keeps the session (`app: true`).

| State | Behaviour |
|---|---|
| Empty fields | Sign in stays enabled; tapping shows the backend's "Enter your e-mail and password." |
| Signing in | Button spinner; fields locked. |
| Wrong | Error banner above the button (error-bg, alert icon): "The e-mail or password is not right." Password field cleared, focus there, warning haptic. |
| Locked (temporary) | Banner: "Too many wrong attempts. Try again in 12 minute(s)." (backend text). |
| Stopped | Banner: "Signing in is stopped for this account after too many wrong attempts. Ask an administrator to unlock it." |
| No password yet | Banner: "You have no password yet. Ask an administrator for a sign-in link." The invitation link opens in the phone's browser (`password.html`), the person sets a password there and comes back to sign in. |
| Server key missing | Banner with the backend's text; Sign in stays usable for a retry. |
| **Two-step** | The screen slides to **"Two-step sign-in"**: "Type the 6-digit code from your authenticator app." One code field (numeric, one-time-code autofill, large tabular digits); it submits by itself at 6 digits. Link **Use a recovery code instead** → the field becomes a text field "Recovery code". Back arrow returns to the e-mail step. |
| Code wrong / too slow | "The code is not right." under the field (clears it) / "That took too long. Sign in again." → back to step 1. |
| Success | Device registration (`PUT api/Me/Devices`) runs quietly; then the notification ask (§4) the first time, then Home. |

## 4. Notification permission ask

Shown **once**, right after the first successful sign-in, and only if `api/Info` says the server sends push. A full
screen (not the OS prompt first): bell icon in a brandTint10 circle, title **"Get notified when work needs you"**, three
lines — "Tasks waiting for you", "Direct messages and mentions", "Ticket updates" (the last only with projects).
Buttons: **Turn on notifications** (primary → the OS prompt) and **Not now** (text). Whatever the answer, Home opens. It is
never asked again by itself; Me → Notifications is the way back (§13). On Android 12 and lower (no runtime prompt) this
screen is skipped.

## 5. Home

Top bar: company / **Home**, search (process search), avatar. Pull to refresh; live with `task.opened` / `task.closed`.

1. **Greeting** — "Good morning, Gul" (`headlineMedium`) + the date (`bodySmall`).
2. **Three numbers** (one row of three L1 tiles, number `headlineLarge` + label): **Waiting for me** (attention dot),
   **Running** (my running processes, info dot), **Completed this month** (success dot). Tapping one scrolls to its
   section.
3. **Delegation note** (only when one runs, `DashboardDto.Delegations`): "Ayse Kaya covers your tasks until 31 Oct." /
   "You cover Mehmet Demir's tasks until 31 Oct." → My delegations.
4. **Waiting for me (N)** — task cards (process · No., timer chip, step name, initiator, waiting time). Tap → the form
   (§8). Long press → sheet: View flow, Copy process number.
5. **You can watch (N)** — process rows (step, initiator, timer). Tap → flow.
6. **My processes** — 10 process rows with status pills: the ones waiting for me first, then the running ones, then the
   ended ones, the newest first within each (the server's order); "See all" → Processes → search filtered to me.
7. **Start new process** — extended FAB (only if `MeDto.Processes` has any); shrinks to an icon while scrolling down.

States: skeleton (cards with blocks); empty per section — "Nothing is waiting for you." / "Nothing to watch right now." /
"You have not started a process yet."; a task that disappears live (someone else acted) leaves with a fade, no jump.

### Start new process (sheet)

90% sheet, title **Start new process**, a search field on top ("Search processes", filters as you type), the processes
grouped by their menu group (eyebrow headers), each row: process entity avatar + name. Only processes the person can
start; reports and data lists are not here (they are in Processes). Tap → the start form (§8). Empty search: "No
process matches “{text}”."

## 6. Processes

The tab is **Processes** (it was Records 2026-10-29, Processes again by user decision 2026-10-30): starting is Home's **Start new process**; this is where one looks at
what happened — a process's records, the reports, the data lists. ("Processes" read as a second Start.)

- **Root:** the menu groups (eyebrow headers) with their items as rows — processes (flow avatar), reports (chart),
  data lists (table). Under a process's name what its records hold — "1 running · 11 completed", "4 completed", "No
  records yet" (the ones the person sees on its page: theirs and their team's, all for an administrator;
  `GET api/Processes/Overview`); under a report "Report", under a data list "Data list". Tap: process → its page
  (records); report → report screen (§8); data list → data list screen (§8).
- **Process page:** pushed bar "Leave request" / subtitle the group. Under it a **Start** primary button (only if the
  person can start it) and the view chips **All · Running · Stuck · Completed · Cancelled**, each with its count, then a
  **Person** chip ("Person ▾" → people picker sheet; meaning: started by or waiting for that person; chip becomes
  "Ayse Kaya ×"). Rows: "No. 1042 · Ayse Kaya" / current step · started date + status pill. Newest first, **first 100**;
  at the end: "Showing 100 of 342. The web app shows the rest." Tap → flow.
- **Search** (top bar icon): a full screen with a field "Process number or a field value"; results as process rows with
  the matching field under them ("Employee: Ayse Kaya"); a number opens straight on Enter. Empty: "No process matches
  “{text}”."; full-text missing on the server: "Search is not set up on the server."

Empty states: "There is nothing you can start or open here." (root); "No processes here yet." (page); "No processes
match this filter." (with chips/person).

## 7. Process flow (the drawn flow)

Opened from Home, a process row, a link inside a form (`instance.html` → this screen), the family card or a push.
Pushed bar: process name / "No. 1031", trailing ⋯ (Copy process number).

**One picture, one place** (user decisions 2026-10-29): the drawn flow is the only view of the steps — there is no
separate timeline, nothing is written twice; it sits in the same place on a running, a completed and a cancelled process:
the header, the drawn flow, the family. The drawing is right under the header, above the family card — only some
processes have a family, so the drawing never moves.

1. **Header card:** name (wraps), status pill, Process No., version, **Started by** (avatar + name), Started, Completed
   (when done).
2. **Flow** (the web's `<bpm-flow>` on a phone) — *where is it, what was done when and by whom, what is still ahead,
   who it waits for*, at a glance:
   - Head: **Flow** + a legend (dot + word: Done · Waiting · Not reached) + a full-screen button (⤢, "Full screen").
   - The whole process as designed, **top to bottom**: Start on top, every step one box one row below the farthest
     step leading to it (a path going back never pushes a step down). At its natural size, the boxes as wide as the
     screen lets them be; a flow wider than the screen (parallel branches) scrolls sideways, opened on the waiting step.
   - **A box:** the state mark, the step name (2 lines), then its lines:
     - done — who and when: "Gul Mudur · 21 Oct, 10:22" ("Timer · …" when the Timer took it); the start reached once
       says nothing (the header has who started it and when), reached again its latest time;
     - waiting — "Waiting for Mehmet Demir" (+ "and 2 others"), "Opened 21 Oct, 10:22 · waiting 1d", the timer
       "Escalate at 29 Oct, 09:00";
     - stuck — "Nobody can act" (or "Timer could not act") + the opened line;
     - closed (the process was cancelled while it waited) — "Closed"; not reached — nothing.
     **Open task** (primary, the box's width) when I can act on it now. At the box's bottom **every action of the step**
     in a row: the one taken filled in the brand colour with a check, the others outlined — in body ink while the step
     waits (they are its choices), muted once it was done or not reached. "×2" on the box's corner when the process was
     there more than once. A Condition step is a smaller rounded box with a branch icon (it only decides the path).
   - **Paths leave from their action** (the web's "labelled handle"): an arrow from under the action to the next box's
     top; an action without a path ends the branch (no arrow); an automatic path leaves from the box's bottom. The path
     taken: a solid brand line; one not taken (yet): a dashed muted line. A path going **back** ("Send back" → Start)
     runs up along the right side; one that **skips** rows runs down along the left side.
   - **Full screen** (pushed: process name / "No. 1031"): the same drawing on the page background, pinch to zoom
     (40–250 %), drag to move; it opens fitted to the width and moved so the waiting step — or, when nothing waits, the
     last step done — is in view; a **Fit** button shows all of it.
   - **Tap a box → the step sheet:** the step name + its pill (Done · Waiting / Stuck · Closed · Not reached), then every
     time the process was there, the latest first, each with its mark: "Gul Mudur took **Approve**" + the time (tap →
     that step's page, read-only); the waiting one: "Waiting for …" ("delegated", "covering for …"), the reason nobody can
     act, the timer, "Waits for its sub-processes: …", "Opened … · waiting …"; one the process ended first: "Closed";
     a later time "↩ via Send back on HR review". Not reached: "Not reached yet." + **Assigned to** (the step's targets
     as the design names them: "Position: HR Manager") and its watchers. On a waiting step **Open task** (primary, when I
     can act) + **Who can act**. The sheet is the detail of one box — it adds the earlier times and the people, it does
     not repeat the screen.
   - Live (task news redraw it). Screen reader: every box is one node — state, name, "reached 2 times", its lines, "took
     Approve", its actions; Open task is its own button.
3. **Process family** (only if it has one): an indented list read top to bottom — **Parent** rows, **This process**
   (toned), **Sub-process** rows ("Laptop request No. 1050 · from IT setup" + pill). A row opens that process when the
   person may see it (`CanOpen`); otherwise it is plain text. (The sub-processes are listed here only, not in the step
   sheet.)
4. **Who can act (sheet):** "From the design" (the resolved people, with the target they came from: "HR Manager
   (position)"), "Delegated on this step" (people / positions / departments added — each with × when I may change it),
   "Covering" (dated delegates). If I can act on the step or I am an admin, and the step still waits: **Add people** →
   picker (search; results grouped Person / Position / Department with kind badges; a chosen row can be **Deny**-ed —
   red, struck through, "Denied"; × removes). Saving = one request; the sheet redraws from the answer. Read-only for
   everyone else (no buttons).

States: skeleton (header + 4 items); a cancelled process shows CANCELLED and its open steps as closed (neutral dash
mark); 403 → "You cannot see this process." with Back; 404 → "This process no longer exists."; live: a step done by
someone else is drawn done.

## 8. Process pages in a WebView

### Form (task or start)

- **Top bar (native):** back, title = step name ("Manager approval") or process name for a start, subtitle "Leave
  request · No. 1042" / "New process"; trailing **flow** icon (opens §7; hidden on a start).
- **Body:** the web page `task.html?step=` / `?template=` in embedded mode (font and brand colour from the bridge). Links
  to `instance.html` open the native flow; other same-origin pages open in a new native screen; outside links open the
  system browser; `api/Files/content` links open the native file / image viewer. JS `alert` / `confirm` become native
  dialogs. File inputs: Android picker + camera; iOS camera / photos with permission texts.
- **Action bar (native):** the actions from `TaskDto.actions` / `StartFormDto.actions`, in their order; the **first is
  primary** (as on the web), the others secondary; an action the backend marks as rejecting gets the **Reject** style.
  The app never guesses from the action's name (customers name actions freely).

| State | What the person sees |
|---|---|
| Loading | Native skeleton over the page (section blocks) until the bridge says "ready"; action bar buttons as disabled skeletons. |
| Page failed to load | "This page could not be opened." + **Try again** (centred); action bar hidden. |
| Ready | Buttons enabled. |
| Acting | Tapped button spins, others disabled; the page is told to take the action through the bridge (its own validation shows in the page; on a validation error the bar re-enables + warning haptic). |
| **Done** | A native result screen: success check (teal circle), "**Approve** sent." (`headlineMedium`), "The process is running." or "The process is completed." (from `TaskActedDto.Status`); start: "Leave request No. 1043 started."; buttons **View flow** (secondary) + **Back to Home** (primary). Success haptic. Home's list already lost the task (live). |
| **409 — someone else acted** | Sheet: "Someone else acted on this step first." + who and what if known ("Ayse Kaya took Approve at 10:42"); **View flow** (primary), **Close**. Warning haptic. Typed values are not kept (the step is closed). |
| **Waits for sub-processes** | No buttons; the bar holds the note (attention-ink, clock icon) with the backend's `WaitsFor` text and a **View flow** compact button. |
| View only (watcher, admin, already done) | No action bar; a top note in the page area: "You can view this step." / "Done: Gul Mudur took Approve on 27 Oct." |
| Session ended inside the page | The bridge reports it; the app refreshes once; if that fails → Sign in with "Your session ended. Sign in again." (draft values are lost — said in that message: "Unsaved changes on the open page were lost."). |
| Keyboard open | Action bar hides; returns when the keyboard closes. |
| Bridge version too old / too new | "This page needs a newer version of the app." + **Open in browser** (the same page in the system browser). |

### Report
Same screen; bar **Refresh** (secondary, re-runs the page's lists) + **Download** (primary) → sheet of the formats the
report offers → progress in a snackbar ("Preparing the file…") → the system share / open sheet. Failure: "The file could
not be made. Try again."

### Data list
`data.html?list=` in the same native frame; top bar trailing **Refresh** icon; no action bar (row buttons are part of the
page).

## 9. Chat

### Conversation list (tab root)
Top bar: company / **Chat**, avatar. (Sally, 2026-10-31, as on the web: one search, no FAB.)
- A tappable field **"Search"** (opens the full-screen search: while it has text, it lists AIAsistan, my channels and
  conversations by name, then anyone in the company, max 20, and last **Search messages for "…"**; Enter takes the first row),
  with **@** beside it, its unread count (red) on the corner.
- **AIAsistan**, always the first row while it is on: its picture, the last message, the unread count; long press: Mute, Mark as read.
- Collapsible sections (folding remembered on the device):
  **Channels** (header "+": Create a channel / Browse channels) — `#` rows, unread bold + count, @N red, muted faded;
  **Direct messages** (header "+": a conversation with several people) — newest first, two lines: name + presence dot + time / "You: …" or the message start ("Sent a
  file" for a file only), Busy / Away word after the name;
  **People** — everyone else in the company by name with position, online ones first; tap opens a conversation.
- Long press a row → sheet: Mute / Unmute, Mark as read, Leave (channels).

Empty: a section's heading alone, no hint; skeleton rows while loading.

### Conversation
Pushed bar: channel entity avatar + "#hr-team" / "14 members · Topic…", or person avatar with presence + name /
"Away · HR Specialist"; trailing **Meeting** (video icon, only if `CanMeet`) and **Info** (i). 12 px edges.

- Opens at the first unread message with the **New** line; if more unread are below the fold, a floating pill
  "↓ 12 new messages"; when scrolled up away from the end, "↓ Jump to latest". Older messages load at the top as the
  person scrolls (small spinner; "This is the start of #hr-team." at the very top).
- Messages: day separators, author grouping (5 min), "(edited)", deleted placeholder, tappable links (internal links
  open native screens), mention chips (tap → person card sheet: name, position · department, status, **Message**),
  reactions, "N replies" (→ thread), attachments, meeting cards, the typing line.
- **Attachments:** image tap → **image viewer** (white background, pinch / double-tap zoom, swipe down to close, top
  bar: close, sender + time, share, save); file tap → download with a progress ring on the row → system open / share.
- **Meeting card:** **Join** → prejoin (§12); ended cards are plain.
- **Composer:** `+` → attachment sheet (**Camera · Photos · File**); text field; send. `@` opens the person picker above
  the composer (filters as you type; the pick becomes a chip in the text, stored as `<@Id>`). Draft kept per
  conversation on the device until sent (cleared on sign out). Sending: the message appears at once with a small clock;
  on failure "Not sent · Retry" (error-ink) under it — **never retried automatically**; tap Retry or long press → Delete
  draft. Uploads: each file a tile with progress and ×; send waits for uploads; a failed upload shows "Failed · Retry"
  and send is disabled with "Remove or retry the failed file." Images are converted to JPEG, shrunk and stripped of
  location before upload; > 10 MB: "This file is larger than 10 MB."; executables: "This file type cannot be sent."
- **Long press a message** (selection haptic) → sheet: the **8 reactions** in one row (tap = add / remove), then
  **Reply in thread · Copy text · Pin / Unpin · Edit** (mine) **· Delete** (mine, red → dialog "Delete this message? It
  cannot be undone."). Edit puts the text into the composer with an "Editing message · Cancel" bar. In an archived
  channel only Copy text.
- Archived channel: the composer is replaced by "This channel is archived." A channel I can see but have not joined
  (public): the composer works — writing joins.

### Thread
Pushed bar "Thread" / "#hr-team". The root message on top, a hairline with "2 replies", the replies, composer
"Reply…". Same message behaviour; replies don't move the channel's unread marker.

### Mentions, Search, Pinned
- **Mentions:** messages that mention me, newest first, each with its conversation name; tap → the conversation at that
  message (highlighted). Empty: "Nobody has mentioned you yet."
- **Search messages:** a field; results grouped by conversation (name, author, time, the hit with the word in bold);
  tap → opens at the message (a reply opens its thread). Empty: "No message matches “{text}”."; missing full-text:
  "Message search is not set up on the server."
- **Pinned messages** (from Info): list of message cells; tap jumps to the message. Empty: "No pinned messages."

### Info and management
- **Channel info:** name, topic, Public / Private, members count → members list (presence, position); **Mute** switch;
  **Pinned messages**; **Leave channel** (red). For someone who manages it: **Edit name**, **Edit topic**, **Who can see
  it** (private: the person / position / department picker with Deny), **Archive channel** (red → dialog "Archive
  #it-help? Nobody can write in it after this.").
- **Direct message info:** the person card (name, e-mail, position · department, status), Mute, Pinned messages. Group
  conversation: the people list.

### New message, New channel, Browse
- **New message:** a "To" field (chips, several people), suggestions with presence; first row **Note to self** ("Gul
  Mudur (you)"). **Next** opens the conversation (an existing one if there is one); it is created with the first message.
- **New channel:** Name ("#" prefix shown, lower-case hint), Topic (optional), **Public / Private** segmented. Private
  shows **Who can see it** (picker). **Create** (primary) → opens the channel. Name taken: the backend's message under the
  field.
- **Browse channels:** search + list (name, topic one line, member count, "Joined" mark or **Join**). Tap opens it.

### Presence
Live `presence` news change dots in place. The person's own status is set in Me. Typing: "Ayse Kaya is typing…",
"Ayse and Selin are typing…", "Several people are typing…".

## 10. Notifications (from Me)

User decision 2026-10-29: everything that waits for the person, in one list under the avatar — not a tab; chat keeps its
own tab. Me's first row: bell, **Notifications**, "3 tasks waiting · 1 new update" (or "You are all caught up."), the red
number, chevron → Me closes and Notifications opens full screen on the tab in front (pushed bar "Notifications"). One
answer, `GET api/Notifications/Inbox`.
- **Waiting for you (N):** the task cards as on Home (process · No., step, initiator, waiting time, timer); tap → the
  form, long press → the flow.
- **New updates / Earlier updates:** the ticket notifications. Rows: actor avatar, the sentence with the ticket in bold ("**Ayse Kaya** assigned you **ERP-142** · Fix leave
  balance rounding", "**Mehmet Demir** mentioned you in **ERP-139**: “@Gul Mudur can you confirm…”", "**Selin Arslan**
  commented on **ERP-131**"), time right (one line).
- Opening the screen marks the ticket notifications read (`PUT Read`) and the avatar's number drops; the rows that were
  new **stay tinted** (brand 6% + left edge) while the screen is open, so the person still sees what was new.
- **Show older** at the end (secondary, loads the next page). Tap a row → ticket (§11), scrolled to the comment.
- Empty: "You are all caught up."; live: a new one slides in at the top, tinted; a task done elsewhere goes.

## 11. Ticket (native)

Pushed bar: "ERP-142" / "ERP · Sprint 14"; trailing **Watch** (eye; filled when watching — snackbar "You are watching
this ticket." / "You stopped watching."; anyone who can see the ticket) and ⋯ (Copy key; **Make a copy** for someone who
may work — the copy opens, "Copied as ERP-143.").

- **Header:** type icon + key, title (`headlineMedium`, wraps; tap → edit sheet if I can work), status pill (category
  tone, the customer's status name), priority (icon + name).
- **Fields** (rows with label / value / chevron when editable): **Assignee** (people picker of the project's people),
  **Reporter** (read only), **Priority** (radio sheet), **Due date** (date sheet + Clear), **Points** (number sheet,
  standard tickets only), **Project · Sprint** (read only), **Type** first when another of the same kind can be chosen,
  **Labels** (a sheet of ticks; typing a new name adds it), **Watchers** (a sheet of ticks of the people who can see the
  project), then the type's **custom fields** (a required one "Customer *"; by its kind: text, number, a day, Yes / No,
  a choice, a person). Every edit is one request; the screen redraws from the answer.
- **Description:** text with mention chips and links; **Edit** → full-screen editor with the @ picker.
- **Sub-tickets:** rows (type icon, key, title, status pill) → that ticket.
- **Linked tickets** (header action **Add**: a sheet — "This ticket" blocks / is blocked by / … and the other key):
  rows "blocks" over "ERP-15 · title", status pill → that ticket; long press → Remove the link.
- **Processes** started from it (header action **Start a process** — the processes the person may start from it — →
  the start form in the web view with the ticket; back on the ticket, the list is fetched): rows name, "No. 100023",
  status pill → the flow. The flow's header says "Started from ERP-12 · title" → the ticket.
- **Time tracking** (header action **Log work**: a sheet — time spent "2h", the day, a note): a bar of logged against
  the estimate (red past it), **Estimate** (editable, "4h"), **Logged**, **Remaining**; under it **Work log** rows (who
  logged how long, the day, the note; long press → Remove for whoever logged it or an administrator).
- **Attachments:** image thumbnails (96 px, radius 8) → image viewer; an **Add** tile (camera / photos).
- **Comments:** author, time, text with mentions, "(edited)"; mine: long press → Edit / Delete (dialog). At the end an
  **Add a comment** field that becomes the composer (with @) on focus.
- **History** (collapsed, "History (12)"): "Gul Mudur changed Status · was To do · 3 Oct" (history keeps only the old
  value, so the line says "was").
- **Action bar = transitions** allowed from the current status. ≤ 2 → buttons; more → **Move to…** (sheet with all)
  plus one button. The transition into a **Done-category** status is primary; others secondary. Moving: spinner →
  redraw + snackbar "Moved to Done." Not allowed / someone changed it: the backend's message + redraw.
- Read-only person (browse only): no chevrons, no action bar, no Add tiles; comments still readable.

Empty sections are hidden (no sub-tickets → no section). 403: "You cannot see this project." 404: "This ticket no longer
exists."

### Projects (tab), a project's tickets, its board, New ticket (2026-10-30)

- **Projects** (tab root, search in the bar): the projects open to the person — name, "ERP · Led by Gul Mudur", "12 open ·
  3 yours" → the project's tickets. Making a project, its settings, the backlog and sprints stay on the web.
- **A project's tickets** (pushed bar: name / code; trailing **Board**): a search field (a key or words in the title),
  then pills **Mine**, **Hide done** (on at first), **Status ▾**, **Type ▾**, **Labels ▾**; rows key · title, status pill,
  "assignee · priority · due day" → the ticket; "Showing 100 of 240" and **Show more**. **New ticket** is the floating
  button for someone who may work in the project. The server filters, sorts and counts.
- **Board** (user decision: simple, no dragging): the running sprint's name, goal and end day above; the columns side by
  side, scrolled sideways, each toned by its first status's category with its name and count; cards key · type, title,
  parent, priority · points, the assignee's picture. A tap opens the ticket; for someone who may work "Hold a card to move
  it." — holding offers the card's moves (the server's), the answer is the board as it is now, "Moved to Done."
- **New ticket** (pushed, full screen; **Create** in the bar once a title is written): Title, Description, then Type,
  Priority, Assignee, a sub-task's **Its ticket *** / a standard ticket's **Epic**, a standard ticket's **Sprint** ("None
  (the backlog)", "Sprint 14 (running)"), and the type's required custom fields. Created: "ERP-143 created." and the
  ticket opens; refused: the server's words, the form stays; leaving with something written asks "Discard your changes?".

## 12. Meetings (native)

### Prejoin
Full screen, light. "Meeting in #hr-team" (`headlineMedium`), "Started by Ayse Kaya · 4 people inside" with their
avatars. A 16:9 preview (radius 8): my camera, or my initials on brandTint10 when off. Under it: **Mic** and
**Camera** toggles (their labels say what they do: "Mute" / "Unmute", "Stop camera" / "Start camera"), **Flip camera**,
**Audio** (Speaker / Phone / Bluetooth / Headphones sheet). The camera state is honest: Starting… / On / Off / Could not
start / No camera / Blocked — "Allow camera access in Settings" + Open Settings. **Join** primary (waits while the camera
starts). My choices are remembered for next time.

### At the door (locked meeting)
"Waiting for a host to let you in." + spinner + **Cancel**. Let in → stage. Turned away → "A host did not let you in."
+ **Close**. Meeting ended meanwhile → "This meeting has ended."

### Stage — portrait
- **Top (L2):** minimise chevron (→ picture-in-picture / back to the app with a "Return to meeting" bar on top of every
  screen), title, the running time (tabular), my connection bars, **Chat** (dot when unread) and **People N** buttons.
- **Large tile:** the person speaking or a shared screen (the last large one stays until someone else speaks). On a
  phone in portrait it fills the stage (camera video cropped to fill; a shared screen always shown whole).
  Speaking = 2 px teal ring. Shared screen: pinch to zoom, pan, double tap fit / 100%.
- **Small tiles:** a horizontal strip (16:9, min 140 wide), swipe for more; video is received only for visible tiles.
  Each tile: name label, muted mic icon, raised hand badge (attention), connection bars when poor.
- **Reactions:** an emoji rises from the sender's tile (static badge for 2 s with reduce motion).
- **Controls (L2, bottom, six 48 px buttons with a label under each):** **Mic**, **Camera**, **Raise hand**, **React**
  (the 8 emojis in a popover), **More** (Flip camera, Audio output, Share screen — Android, Lock meeting — host,
  Attendance — host), **Leave** (error fill, white icon). Labels say what the button does ("Mute" / "Unmute", "Stop
  video" / "Start video", "Raise" / "Lower"). Off states: error-bg circle + error-ink slashed icon. Leave does not ask;
  a snackbar "You left the meeting." with **Rejoin** (7 s).

### Stage — landscape
The large tile fills; small tiles move to a right column; controls hide after 4 s without touch (tap to show).

### Chat and People
- **Chat** = the card's thread, a sheet over the stage (half height, can expand): messages + compact composer (no pin,
  no reply-in-thread). Opening the meeting does not open it by itself on phones (no room); the Chat button shows a dot.
- **People N** sheet: in-meeting list (host badge, mic state, hand first). Host extras: **Mute everyone**, per person
  **Mute · Lower hand · Remove** (Remove asks), **At the door (2)** section with **Let in / Turn away** and **Let
  everyone in**, **Lock meeting** switch ("New people knock and wait"), **Attendance** (list + **Download CSV**).

### Connection and interruptions
- Poor own connection > 5 s: strip "Your connection is weak." (attention). Lost: "Reconnecting…" strip with spinner;
  after 30 s: "Could not reconnect." + **Rejoin** / **Leave**.
- In the background: audio continues (Android foreground service with an ongoing notification "Meeting in #hr-team ·
  Mute · Leave"; iOS background audio + CallKit, so it appears as a call); video goes to **picture-in-picture** (the large
  tile). A phone call arriving: my mic is muted, then "You were muted because of a phone call." on return. The screen does
  not sleep on the stage.
- Screen sharing: Android **Share screen** in More (system prompt); iOS only watches (sharing later).
- Meeting ended by everyone leaving: "The meeting has ended." + **Close**.

## 13. Me (sheet)

Header: 56 px avatar (their picture) with presence, name (`headlineSmall`), e-mail, "Position · Department",
**Administrator** badge (neutral pill) when admin, then "Profile settings" in the brand colour and a chevron - the whole
header opens the **Profile** (user decision 2026-10-29; the web's menu at the top right does the same):
- **Picture:** the 96 px avatar, "Your picture is shown wherever you are…", **Choose a picture** (primary; the gallery),
  **Take a picture** (the camera), **Remove** (when there is one). The picture is turned upright, cut to a square from its
  middle, made 512 px at most and sent as a JPEG without what a camera writes in a file; the server's refusal (type, size)
  shown as given. Everyone's avatars change at once ("person.photo").
- **About you:** Name, E-mail, Position · Department, read only — "Your administrator keeps these up to date." (never the
  e-mail to change here).
- **Sign-in:** Change password, Two-step sign-in (On / Off) — moved here from Me's list.
- **Status:** segmented **Available · Busy · Away** (each with its dot). "Busy still gets notifications." as helper.
- **My delegations** (only the person's own; the admin "all" view stays on the web): rows with status pill (Upcoming /
  Running / Ended), dates, delegates. **New delegation** → From day, To day (local days; the end day is included —
  shown as "until the end of 31 Oct"), **Delegates** picker (person / position / department, Deny), **Save**. A running
  one: **End now** (dialog "End this delegation now?"); an upcoming one: **Remove**. Backend refusals (overlap, only
  myself on the list) shown as given. Empty: "You have no delegations."
- **Change password:** Current, New, Repeat; **Save**. Success: snackbar "Password changed. Your other devices and
  browsers are signed out." (the app keeps its new session and re-registers the device).
- **Two-step sign-in** (Off / On):
  - Turning on: 1) "Use an authenticator app" + **Open in authenticator** (primary, the `otpauth://` link — the app on
    this phone adds the account), the **QR** (for another device) and the **key** (grouped by 4, Copy). 2) "Type the
    6-digit code it shows" + **Turn on**. 3) **Recovery codes — shown once**: the 10 codes in a grid (tabular), **Copy
    all**, **Share**; **Done** is enabled after ticking "I saved these codes". Leaving before that asks "Leave without
    saving the codes? You will not see them again."
  - When on: **New recovery codes** (same once-only screen) and **Turn off** (asks for a code; red).
- **Notifications:** the OS state — On / Off ("Notifications are off for this app. Turn them on in Settings." + **Open
  Settings**) / Not sent by the server ("Your company's server does not send notifications."). **Send me a test
  notification** → snackbar "Sent. It should arrive in a few seconds."
- **Unlock with Face ID / fingerprint** switch (only if the device has it; turning on asks for it once).
- **About:** company, server address, app version + build, server version, **Open-source licences** (list of packages
  and the font with their licence texts), **Privacy policy** (the company's link from `company.json`, system browser).
- **Sign out** (red text) → dialog "Sign out of this phone?" → clears the device row, push token, secure store, WebView
  cookies / cache / storage, image / file cache, delivered notifications, badge 0 → Sign in.
- **Sign out everywhere** (red text) → dialog "Sign out everywhere? This signs you out on this phone, your other phones
  and every browser." → Sign in.

## 14. Push notifications

Apple / Google carry **no content** — only `{type, ids}`. The phone fetches the text from the company's server (iOS
Notification Service Extension, Android data message). If it cannot (no network, signed out, server down, timeout), it
shows the generic text. Title on the lock screen is the app's name by OS default where not given.

| Kind | Title | Body (fetched) | Generic fallback | Channel (Android) | Group / thread id | Tap opens |
|---|---|---|---|---|---|---|
| Direct message | Ayse Kaya | {message, 200 chars} · "Sent a file" | You have a new message | Messages | `chat:{channelId}` | conversation at the message |
| Group direct message | Ayse Kaya, Selin Arslan | Ayse Kaya: {message} | You have a new message | Messages | `chat:{channelId}` | conversation at the message |
| Mention in a channel | #hr-team | Mehmet Demir: {message} | You have a new message | Messages | `chat:{channelId}` | conversation at the message |
| Thread reply | Reply in #hr-team | Selin Arslan: {message} | You have a new message | Messages | `chat:{channelId}` | thread, reply highlighted |
| Meeting started (card) | #hr-team | Ayse Kaya started a meeting. | You have a new message | Messages | `chat:{channelId}` | conversation at the card; the **Join** action → prejoin |
| Task waiting for me | Leave request · No. 1042 | Manager approval is waiting for you. Started by Ayse Kaya. | A task is waiting for you | Tasks | `process:{instanceId}` | the form (§8) |
| Added to a step (step delegation) | Leave request · No. 1042 | Gul Mudur added you to Manager approval. | A task is waiting for you | Tasks | `process:{instanceId}` | the form |
| Delegation started | You are covering for Mehmet Demir | Until 31 Oct. 3 tasks are waiting. | A task is waiting for you | Tasks | `delegation:{id}` | Home |
| Ticket assigned | ERP-142 · Fix leave balance rounding | Ayse Kaya assigned this ticket to you. | You have a new ticket notification | Tickets | `ticket:{ticketId}` | ticket |
| Ticket mention | ERP-139 · {title} | Mehmet Demir mentioned you: {text} | You have a new ticket notification | Tickets | `ticket:{ticketId}` | ticket at the comment |
| Ticket comment | ERP-131 · {title} | Selin Arslan commented: {text} | You have a new ticket notification | Tickets | `ticket:{ticketId}` | ticket at the comment |
| Test | Test notification | Notifications work on this phone. | (same) | Tasks | — | Me → Notifications |

- **Grouping:** iOS `threadIdentifier` and Android group key = the group id above. Android summary per group: "3 new
  messages", "2 tasks waiting", "3 ticket notifications"; per message an Android tag = the message / notice / step id so
  read-sync can remove exactly it.
- **Android channels:** **Messages** (high: sound + heads-up), **Tasks** (high), **Tickets** (default: sound, no
  heads-up). A fourth, **Ongoing meeting** (low, silent), exists only for the meeting's foreground-service notification —
  it never carries push.
- **Read sync:** when the person reads on the web or another device, a silent push removes the delivered notifications
  of that group / id and fixes the badge. Opening a conversation, the Notifications tab or a task does the same locally.
- **iOS badge** = chat badge + unread ticket notifications + tasks waiting for me.
- **While the app is open:** no system banner for the conversation / ticket / form on screen; anything else shows the
  in-app **banner** (L3, 4 s, tap opens). Task news update Home silently (banner only when Home is not visible).
- **Tapping something gone:** a task already done → its flow with snackbar "Already done: Ayse Kaya took Approve.";
  deleted / no access → Home with snackbar "That item is no longer available."
- No push to the person while they are active on the web (decided in the backend); watchers get no task push.

## 15. System states (one sentence each)

| State | Text (and control) |
|---|---|
| Offline | "You are offline. What you see may be out of date." + Try again (strip; sending is disabled with "You are offline."). |
| Server unreachable | "Cannot reach the server." + Try again (strip). |
| Server error (5xx) | "Something went wrong on the server. Try again." (snackbar or in place). |
| Version mismatch | See §2 — "Update required" / "The server needs an update". |
| Session ended | "Your session ended. Sign in again." |
| No access (403) | "You cannot open this." (+ the backend's reason when it gives one). |
| Not found (404) | "This is no longer available." |
| Camera denied | "Camera access is off. Allow it in Settings to take a photo or join with video." + Open Settings. |
| Microphone denied | "Microphone access is off. Allow it in Settings to speak in meetings." + Open Settings. |
| Photos denied | "Photo access is off. Allow it in Settings to attach pictures." + Open Settings. |
| Notifications denied | "Notifications are off for this app. Turn them on in Settings." + Open Settings. |
| Biometrics unavailable | "Face ID / fingerprint is not set up on this phone." (switch disabled). |
| Empty lists | One sentence per list, given in each section above. |

## 16. Accessibility

- **Text scaling** up to 200%: rows grow, titles wrap (two lines, then ellipsis only where a full view exists one tap
  away), the tab bar keeps icons and lets labels wrap to nothing smaller than 12 px; the action bar stacks its buttons
  vertically above 150% when side-by-side labels would truncate. Nothing has a fixed text height.
- **Contrast:** all text ≥ 4.5:1 (checked in DESIGN.md); controls' boundaries use contour `#CBD5E1` plus a text label;
  amber is never text.
- **Status in words:** every pill has its word; presence has the dot + "Busy" / "Away" words; unread has a count, not
  only bold; the "New" line has its word.
- **Screen readers** (`Semantics`): a task card reads as one node — "Leave request, number 1042, Manager approval,
  started by Ayse Kaya, waiting 3 hours, timer: Approve at 9:00." A status pill: "Status: Running". A presence dot:
  "Ayse Kaya, Away". A tab: "Chat, 3 unread". A reaction: "Thumbs up, 3, including you. Double tap to remove." Long-press
  actions are also exposed as custom accessibility actions (Reply in thread, React, Edit, Delete). A flow's steps read
  in visual order with their state first ("Waiting, Manager welcome, …").
- **Focus order** follows the visual order; the action bar is last; sheets trap focus and return it on close.
- **Motion:** respects the OS "reduce motion" (no shimmer, no rising emojis, cross-fades instead of slides).
- **Targets:** 48 px everywhere; no gesture-only actions (swipe actions always have a long-press / menu equivalent).

## 17. Motion and haptics

- Platform default page transitions (iOS slide, Android fade-through). Sheets: 250 ms decelerate up, 200 ms down.
  Lists: new rows fade + slide 8 px (150 ms); removed rows fade (150 ms). FAB shrink / grow 200 ms.
- No looping animation except the skeleton shimmer (1.2 s) and the typing dots.
- **Haptics (light, never on scroll):** send a message — light impact; an action done / process started — success;
  409 / validation error / sign-in failure — warning; long press on a message and picking a reaction — selection.

## 18. Decisions taken here (the plan did not settle them)

1. Status colours never follow the company's brand colour; only actions / selection / tints do. The build refuses a
   brand colour below 4.5:1 against white.
2. Chat messages are flat full-width cells (like the web), not bubbles; the 8 px radius applies to attachments and cards.
3. A process is one drawing: its steps with their dates and actions, the taken one apart.
4. Action bar: the first action is primary (web parity); the **Reject** style needs a flag from the backend on
   `PageActionDto` (today it carries only Id and Name) — until then no action is red. Ticket transitions: the one into a
   Done-category status is primary.
5. Snackbars, tooltips, the image viewer and the meeting stage are light (no dark blocks).
6. ≥ 600 dp uses a navigation rail on the left instead of bottom tabs.
7. Search in the top bar is contextual per tab (none on Notifications).
8. Biometric lock: on cold start and after more than 1 minute in the background.
9. Leaving a meeting does not ask; a snackbar offers Rejoin.
10. A fourth Android channel, **Ongoing meeting**, exists only for the meeting's foreground-service notification.
11. Me shows only the person's own delegations (the admin "all" view stays on the web).
12. `company.json` needs two more keys: `privacyPolicyUrl` and (optional) `storeUrl` for "Update required".
13. Icons: Material Symbols Rounded, bundled (Apache-2.0).
14. Phones are portrait except the meeting stage, the image viewer and WebView screens.

**Needs the backend (noted for M1b, not designed around a guess):** a reject marker on actions (4); the ticket watch
endpoint (watchers are in ticket phase 5); the push texts for tasks, ticket notices and delegations (§14); the meeting
card push kind.
