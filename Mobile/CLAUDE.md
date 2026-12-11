# Mobile/CLAUDE.md

Continuation of the root `CLAUDE.md` for the mobile app; Claude Code loads it when a file under `Mobile/` is read. The
core rules (SSOT, SOLID, OOP, simplicity), the words (a run is a **process**, never "request"; the starter is the
**Initiator** / "Started by") and the language rules (UI English, chat with the user Turkish) are in the root.

## What it is

The product on the phone for a company's employees (user decisions 2026-10-28; plan
`velvet-brewing-diffie.md`; README "To do" #22). Flutter (BSD-3), the same API as the web — no
backend of its own. **Every company publishes its own app, privately** (Apple Business Manager Custom App, Managed Google
Play); the server's address is fixed in the build. Designers and administration are not in the app (the web has them).
**Only process pages are web** (`task.html`, `data.html` in a WebView); everything else is native.

Design: `_bmad-output/planning-artifacts/ux-designs/ux-BPM-mobile-2026-10-28/` — `DESIGN.md` (tokens, components; wins over
the mock-up), `EXPERIENCE.md` (every screen, state and flow, push texts), `mockup.html`. **Light theme only**, no dark block
anywhere.

## Paths

- Product (an update replaces them): everything in `Mobile/` except `Mobile/company/`.
- **The customer's: `Mobile/company/`** (from `company.example/`: `company.json`, `logo.png`, `icon.png`,
  `google-services.json`, `ca.pem`, `key.properties`, `ExportOptions.plist`). Never in git (`.gitignore`), never written by
  product code. `release/build-mobile.ps1` (Android) / `release/build-mobile.sh` (Mac: iPhone, `--android` too) copy `Mobile/`
  to a temporary folder, apply the company there (`assets/company.json`, icons, Firebase file, CA, signing; on iPhone
  `ios/tools/configure_company.rb`: bundle ids, team, entitlements, the notification extension target) and build — the
  product's files never change. **The server's address is written in one place** (user decision 2026-11-05, SSOT):
  `Mobile/assets/settings.json` → `serverUrl`, a Flutter asset the app reads itself, so every build has it alike
  (`flutter run`, Xcode, the scripts - which do not touch it). The customer's file: left out of the product list
  (`!Mobile/assets/settings.json`), a first install brings `release/setup/mobile-settings.json` (empty). The one reader
  and its rule: `company.dart` → `Company.serverOf` (https, a name, an optional port, nothing after it - the API's
  `ServerAddress` rule); with a problem (`ServerUrlProblem`) the app shows only what to fill in (`_Start.noServer`). At
  start it compares the address with `GET api/Info` → `Address`, the server's own `Server:Address` (`app.dart` →
  `_addressNoticeOf`: missing on the server, or another address in a release build → a notice with Continue). A plain
  `flutter run` builds the example company (`assets/company.json`) with that same `settings.json`; for the Android emulator
  against the developer's machine write `https://10.0.2.2:7288` there (a debug build accepts its development certificate
  in its own calls and in the web pages alike, `development_certificate.dart`).

## Structure (`lib/`)

- `main.dart` → `AppServices.create` → `BpmApp` (`app.dart`: the start gate — `api/Info` version check, session restore,
  the notification ask once, then `Shell` or `SignInScreen`; over every screen, a meeting's too, `MaterialApp.builder`
  draws the biometric lock and the white cover in the app switcher (`_Guard`; no cover while `inCall`, so
  picture-in-picture shows) and hears every tap for the presence).
- `app_services.dart` — **the one container** every screen reaches with `AppServices.of(context)`: `company`, `prefs`,
  `api`, `session`, `realtime`, `push`, `me` (MeStore: `GET api/Me`), `badges` (`GET api/Me/Badge`), `navigation`, `info`
  (what `api/Info` said: the largest upload, push on or off), `inCall` (a meeting runs: the live connection stays open in
  the background). Signing out clears the device row, the web views' cookies and the chat drafts.
- `api/` — `ApiClient` (the single transport, like the web's `http.ts`: Bearer, the `ServiceResult` envelope unwrapped,
  **a 401 refreshes once and repeats only a non-POST** — a POST is never sent twice by itself; `ApiException` carries the
  server's own words; `upload` reports progress and can be stopped), `file_share.dart` (`shareDownload`: a file from the
  server to the phone's share sheet — reports, chat files, pictures), `models.g.dart` (**generated, never edited by hand**: `dart run tool/generate_models.dart
  http://localhost:5264/swagger/v1/swagger.json` after the backend's DTOs change; answers are lenient — missing text '',
  lists empty — requests keep their nullability), `json.dart`.
- `auth/` — `Session` (sign-in with `app: true`, the two-step code, one refresh for everyone, sign-out hooks),
  `SecureStore` (Keychain / Keystore, "after first unlock, this device only"), `SignInScreen`. A renewed session (password,
  two-step) writes the device row again (`onRenewed`): its stamp changed, the server would stop pushing.
- `realtime/` — `Realtime` (the live connection while the app is in front; `on(type)`, `reopened`; "active" at most once a
  minute — what keeps the person Available).
- `push/` — `Push`: iPhone straight to Apple through the app's channel `bpm/push` (`ios/Runner/AppDelegate.swift` →
  `BpmPush`), Android through FCM (data only; the app shows the notification itself, channels Messages / Tasks / Tickets,
  grouped per thread). **A push carries no content**: the text is fetched with `GET api/Me/PushText?kind=&id=` (the
  server's one place for the words); on iPhone by the notification service extension (`ios/NotificationService/`, its
  session from the keychain item the app shares — `SharedSession`). Silent pushes take away what was read elsewhere.
- `shell/` — `Shell` (tabs Home · Processes · Projects · Chat — Projects since 2026-10-30, Processes again (it was Records 2026-10-29) the same day; Notifications is under the avatar, user decision 2026-10-29: the avatar
  (`MeButton`) carries the number of tasks waiting + ticket notifications not read, Me's first row opens it; each tab its
  own stack; a rail from 600 dp; only Chat has a number - `Badges.chatNew`, the unread messages since the tab was last
  opened, kept in `Prefs.chatSeen`) and `Navigation` — **the one place for where things open**: push taps (`openPush`), links from
  web pages (`openUrl`: `instance.html` → the native flow, `chat.html` → a conversation, `ticket.html`, `projects.html`,
  `tickets.html` / `board.html` → a project's tickets / board, `meeting.html`, `task.html` / `data.html` → a new web
  screen, anything else → the browser), and rows on screens (`openTask`, `openStart` — with `ticketKey` the process starts
  from that ticket —, `openDataList`, `openFlow`, `openProcess`, `openConversation`, `openTicket`, `openProject`,
  `openBoard`, `openNewTicket` — the new key back —, `openMeeting`, `openNotifications`); what opens a screen is done when
  the person leaves it (a list fetches itself again).
- `web/` — `WebPageScreen` + `bridge.dart`: the contract with `FrontEnd/ts/app-bridge.ts` (versioned: `Bridge.version` =
  `BRIDGE_VERSION` = the server's `InfoService.Bridge`). The page asks for a token (only a page on the company's server gets
  one; never the refresh token), gives its title and actions (drawn in the native `ActionBar`; the first is primary),
  says busy / started / acted / failed (409 → "Someone else acted on this step first"), hands downloads and links over.
- `ui/` — **the shared look and the parts every area builds with; one import, `ui/ui.dart`.** `theme.dart` (the `ThemeData`,
  from the brand colour), `bpm_tokens.dart` (`BpmTokens`: everything ColorScheme / TextTheme have no slot for — tones and
  the status / ticket / delegation tone maps, presence, spacing, radii, line and compact sizes, the FAB shadow). **The
  web's look** (the redesign of 2026-10-29; mobile `DESIGN.md` → its first section): Montserrat + Open Sans
  (`assets/fonts/`, static TTF), pill buttons, 8 / 12 / 16 px corners; **the brand is for the main action only** (filled
  buttons, the floating button, the chosen tab, the company name) — links and what opens are `BpmTokens.link` (blue), done
  is `BpmTokens.done` (green), counts `BpmTokens.navy`; a person's initials `BpmTokens.avatarToneOf(id)` (the web's
  colour for the same person); each tab icon its own colour (`tabHome`, `tabProcesses`, `tabProjects`, `tabChat`); a list header is
  `section` (grey), the company name `eyebrow` (brand),
  `format.dart` (dates and times in the phone's locale; the server sends UTC), `screen_data.dart` (`ScreenData`: a screen's
  one answer — load, pull to refresh, Try again, reload on news and `reopened`; `hears` narrows the news to what the screen
  shows: the board and the ticket list hear only their project's "ticket.changed", 2026-11-06), `search_words.dart` (`searchFold` /
  `searchWords`: I/İ/ı/i one letter, as the server's SearchText). `widgets/`:
  - `basics.dart`: `BpmCard`, `BpmGroup`, `StatusPill`, `ToneChip`, `CountBadge`, `PersonAvatar` (the person's picture by
    their `userId` - `AppServices.photos`, `people_photos.dart`: everyone's, `GET api/People/Photos`, again on "person.photo"
    and `reopened` - or their initials; pass the id everywhere), `PresenceDot`, `EntityAvatar`,
    `ListHeader`, `EmptyState`, `BpmSpinner`, `ErrorState`, `SkeletonList`, `ConnectionStrip`, `Frosted` (a bar over the
    content: nearly opaque white, **no blur** — a blur is drawn again on every frame a list scrolls under it; performance
    review 2026-10-29; a picture is decoded at the size it is shown, `cacheWidth`);
  - `bars.dart`: `RootBar`, `MeButton`, `PushedBar` (an `avatar` slot for a conversation), `ActionBar` + `BarAction`, `showSnack`;
  - `controls.dart`: `EntityIcons` (process, report, data list, Timer, channel, private channel, meeting, project, ticket), `ProcessRow`,
    `InfoLine`, `SearchField`, `FilterPill`, `CompactButton`, `BpmFab`;
  - `forms.dart`: `confirmStep` (the one confirmation of a step that cannot be undone), `FieldLabel`, `ErrorBanner`,
    `PasswordField`;
  - `assignee_picker.dart`: **the one "who" picker** — `Assignees` (key, name, denied, request), `AssigneeAvatar`,
    `AssigneeRow` (Deny / Denied, ×), `pickAssignees` (single or multiple, typed words too): delegates, a step's delegation,
    a private channel's people, the process page's person filter;
  - `mentions.dart`: **the one place for mentions** (`<@Id>`) — `Mentions` (parts, plain text, tokens, "@" being typed,
    matching), `MentionText` (mention chips, links, found words), `MentionChip`, `MentionList`, `MentionDraft`, `MentionPicker`:
    chat messages and the composer, tickets' descriptions and comments;
  - `picture_viewer.dart`: `PictureViewer` (light, zoom, drag to close, share); `fading_column.dart`.
  - `rich_text_view.dart`: `RichTextView` (2026-11-06) - a ticket's description and comments, a rich document or plain
    text, drawn with Flutter's own widgets (headings, lists with read-only ticks, quote, code, panels, tables, the
    ticket's pictures - "Image removed" for one gone - links, mention chips); the one reader is `ui/rich_document.dart` →
    `RichDocument` (`parse`, `isDocument`: the backend's `RichText.cs` form). The phone writes plain text: a document
    opens read only in `TicketEditor` ("edit it on the web"). Tickets follow the detailed permissions
    (`ProjectHeaderDto.allowed`, `tickets/ticket_permissions.dart` → `may`): what the person may not do is hidden.
  **Screens never write a hex value, a font size or a radius**; a new value goes into `BpmTokens` first. An area's own
  sizes live in one file of its own (`chat/chat_look.dart`, `meetings/meeting_look.dart`) until another area needs them.
- `l10n/strings.dart` (`S`: the shared texts) and **one strings file per area** next to its screens (`web_strings.dart` →
  `W`, `me_strings.dart` → `M`, ...): every visible text lives in one of them (translation later). Texts from the server
  are shown as they come.
- Areas (each with its own strings class):
  - `home/` (Home, the Start new process sheet, `TaskCard`), `processes/` (the Processes tab - the menu, each process
    with its records' numbers -, a process's page, process search),
    `flow/` — one order for every process, running or ended: the header, the drawn flow, the family. The drawn flow is
    the one picture of the steps (user decision 2026-10-29: no separate timeline, nothing twice): `flow_map.dart` lays
    it out (the web's `<bpm-flow>` layering turned top to bottom from `Nodes` / `Edges`; a step's box carries its dates,
    who it waits for and all its actions - `FlowNodeDto.Actions` -, the taken one apart, its paths leaving from them; a path
    back to its own step - 2026-12-01, the step opens again - loops round the box's right side, in the gap beside it, with
    the line and arrow of every path) and paints it; `flow_section.dart` puts it on the screen, full screen, and a step's sheet (every time the process was
    there, from `InstanceFlowDto.History`); Who can act; how a step looks (its mark, its words, "took", "waiting for")
    is in one place, `step_look.dart`;
  - `chat/` — `ChatHub` (one chat state per app: the calls, presence, the reaction palette, the picker's people, drafts,
    the conversation on screen), `FeedController` + `MessageFeed` (a center-anchored list: older pages, live messages and
    pictures never move what the person reads), `MessageCell`, `Composer`, `ThreadView` (a thread; a meeting's chat too),
    attachments (HEIC → JPEG, no EXIF, the server's size limit, progress and cancel). **The list's top (Sally, 2026-10-31, as
    on the web):** one search (`jump_to_screen.dart`: names first, last "Search messages for …", which opens `SearchScreen` with
    those words; no second field) with Mentions beside it; no floating button, a conversation with several people is the "+" of
    Direct messages. **AIAsistan** (`BackEnd/CLAUDE.md`): the first row (`ChatDto.assistant`; a tap is `POST Chat/Assistant`, Id
    empty until the first opening) whenever its conversation exists, on or off (owner's decision 2026-12-04), before that only
    while it is on; its picture through the people's list (`assistant.png`) with a person's presence dot (`ChatDto.presence` has it
    only while it is on; off: the offline ring), no Info or meeting in its conversation; while it is off the conversation is read
    only - `ComposerNote` with the server's sentence `ChatChannelDto.unavailable` in the composer's place; news `assistant.switched`
    (on or off) reloads the list and the open assistant conversation's header; its answer fills in as it is written (news
    `assistant.text` → `FeedController.showDraft`, last in the feed; the finished message replaces it in `addNewer`);
  - `notifications/` (Notifications from Me: the tasks waiting and the ticket notifications, `GET api/Notifications/Inbox`),
    `tickets/` — work tracking (user decisions 2026-10-30; the backlog, sprints, project settings and Administration stay
    on the web): the **Projects** tab (`projects_screen.dart`, `GET api/Projects`), a project's tickets
    (`project_screen.dart`, `GET api/Projects/{code}/Tickets`: words or a key, Mine, Hide done — on at first —, status,
    type, label; the server filters and counts; New ticket for someone who may work), a **simple board**
    (`board_screen.dart`, `GET {code}/Board`: the columns side by side, a tap opens the card, holding it offers its moves —
    `POST {code}/Board/Moves`; no dragging), **New ticket** (`ticket_create_screen.dart`, `GET {code}/TicketForm`: what the
    type's kind takes, the type's required custom fields), and a ticket (`ticket_screen.dart`: one field per request, moves
    in the action bar, Watch in the top bar, Make a copy in ⋯; type, labels, watchers, custom fields among the fields;
    Linked tickets, Processes — Start a process opens the start form with the ticket —, Time tracking with Log work and the
    work log; comments with mentions). The sheets are `ticket_sheets.dart` (one choice, several — labels with typed names,
    watchers —, a day, a text, a move, Log work, a link, and `pickFieldValue`: a custom field's value by its kind, the
    ticket's and the new ticket's); a ticket in a list is `TicketRow` (Home's **My tickets**, a project's tickets); the
    flow's header links back to the ticket a process was started from (`InstanceFlowDto.Ticket`);
  - `meetings/` — `MeetingSession` (the backend's meeting + LiveKit's room), the stage, prejoin, the door, host actions;
    `MeetingCall` (the screen awake; on Android the foreground service with Mute / Leave and picture-in-picture —
    `android/.../MeetingCall.kt`, `MeetingCallService.kt`); its chat is the chat's `ThreadView`;
  - `me/` (`me_sheet.dart` → `showMe`, its header opens `profile_page.dart` - the picture: gallery or camera, upright,
    the middle square, 512 px JPEG -, who they are, Change password and Two-step sign-in; `me_pages.dart`: My delegations
    and the sign-in rows), `start/`.
- `prefs.dart` — this phone's small choices (the notification ask shown, the biometric lock, folded chat sections, chat
  drafts). `phone.dart` — the app's own channel "bpm/phone" (`Phone.kt`, `AppDelegate.swift` → `BpmPhone`): this app's page
  in Settings (a refused permission), Android's "Nearby devices" for a Bluetooth headset — a few lines of our own instead of
  a permissions package (whose Android part did not build with the SDK names of the day).

## Rules

- A screen gets its data from the screen's own endpoint (as the web does); counts, flags and lists are the backend's — the
  app does not derive statuses, resolve assignments or count lists.
- Every list: pull to refresh, a skeleton after 300 ms, one sentence when empty, `ErrorState` with Try again; live news
  update it in place (`Realtime.on(...)`, `reopened` → fetch again) without moving what the person reads.
- Touch targets ≥ 48; every icon-only button has a tooltip / semantics label; statuses are a pill with a word.
- Packages only with a permissive licence (MIT / BSD / Apache) and our own code otherwise (`sellable-own-code-no-fees`).
- Check: `C:\flutter\bin\flutter.bat analyze` (Flutter is not on PATH); an Android debug build needs `JAVA_HOME` =
  Android Studio's `jbr`. The iPhone build needs a Mac (release/build-mobile.sh).
- Not built yet (decided, for later): two panes from 600 dp (the shell has the rail), the "Return to meeting" bar,
  CallKit / ConnectionService, iPhone picture-in-picture and screen sharing.
