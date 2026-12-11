---
name: BPM Mobile — Design spine
status: draft (M0, waiting for the user's approval)
updated: 2026-10-28
sources:
  - velvet-brewing-diffie.md        # the approved plan, "Tasarım (Sally) — mobil"
  - (the owner's reference 16, not in the repository) DESIGN.md + screen.png  # reference: type, colour, layout, the user's place
  - FrontEnd/css/tokens.css                                       # the web's tokens: status meanings, chat, meeting
companion: EXPERIENCE.md (screens, flows, states, push texts), mockup.html (the main screens)
colors:
  brand: '#1E3A8A'            # company.json may replace it
  brand-pressed: '#172554'
  brand-tint-6: '#F2F3F8'     # brand 6% over white
  brand-tint-10: '#E8EBF3'    # brand 10% over white
  brand-tint-14: '#DFE3EF'    # brand 14% over white
  canvas: '#F8FAFC'
  surface: '#FFFFFF'
  hairline: '#E2E8F0'
  contour: '#CBD5E1'
  fill: '#F1F5F9'
  text-strong: '#0F172A'
  text-body: '#334155'
  text-muted: '#5A6B82'
  text-faint: '#94A3B8'
  attention: '#F59E0B'
  attention-ink: '#B45309'
  attention-bg: '#FEF3C7'
  error: '#DC2626'
  error-ink: '#B91C1C'
  error-bg: '#FEE2E2'
  success-ink: '#0F766E'
  success-bg: '#CCFBF1'
  info-ink: '#1E3A8A'
  info-bg: '#DCE1FF'
  neutral-ink: '#475569'
  neutral-bg: '#F1F5F9'
  presence-available: '#10B981'
  presence-busy: '#DC2626'
  presence-away: '#F59E0B'
  presence-offline-ring: '#94A3B8'
typography:
  family: Plus Jakarta Sans (bundled, OFL; weights 400/500/600/700; tabular figures everywhere)
  display:   { size: 32, line: 40, weight: 700, tracking: -0.03em }
  headline-l: { size: 24, line: 32, weight: 700, tracking: -0.02em }
  headline-m: { size: 20, line: 28, weight: 600, tracking: -0.015em }
  headline-s: { size: 18, line: 24, weight: 600, tracking: -0.01em }
  title:     { size: 16, line: 22, weight: 600, tracking: -0.01em }
  title-s:   { size: 14, line: 20, weight: 600, tracking: 0 }
  body-l:    { size: 15, line: 22, weight: 400, tracking: -0.005em }
  body-m:    { size: 14, line: 20, weight: 400, tracking: 0 }
  body-s:    { size: 13, line: 18, weight: 400, tracking: 0 }
  label-m:   { size: 12, line: 16, weight: 600, tracking: 0.01em }
  label-s:   { size: 11, line: 14, weight: 600, tracking: 0.02em }
  eyebrow:   { size: 11, line: 14, weight: 600, tracking: 0.08em, case: upper }
  pill:      { size: 11, line: 14, weight: 600, tracking: 0.04em, case: upper }
rounded: { control: 4, card: 8, entity-avatar-small: 4, entity-avatar: 8, full: 9999 }
spacing: { xs: 4, sm: 8, md: 12, lg: 16, xl: 24, xxl: 32, edge: 16, edge-thread: 12, edge-compact: 12, touch: 48 }
elevation:
  L0: canvas, no shadow
  L1: '#FFFFFF + 1px hairline + 0 1px 3px rgba(15,23,42,.04), 0 1px 2px -1px rgba(15,23,42,.02)'
  L2: 'rgba(255,255,255,.88) + blur 12 + 1px hairline keyline'
  L3: '#FFFFFF + 1px contour + 0 12px 24px -4px rgba(15,23,42,.08), 0 4px 6px -2px rgba(15,23,42,.04)'
---

# BPM Mobile — Design spine

How the phone app looks. How it behaves is in `EXPERIENCE.md`; the main screens are drawn in `mockup.html`. When a mock-up
and this file disagree, this file wins.

**One theme only: light.** There is no dark theme, no dark block (no black snackbar, no black image viewer, no dark
meeting stage). Every value below lives in **one place in code**: `Mobile/lib/ui/theme.dart` (the `ThemeData`) +
`Mobile/lib/ui/bpm_tokens.dart` (a `ThemeExtension<BpmTokens>` for what `ColorScheme` / `TextTheme` have no slot for).
Screens never write a hex value, a font size or a radius; they read the theme.

## The redesign of 2026-10-29 — the web's look on the phone (wins over the values below)

The web was redesigned after creatio.com (`../ux-BPM-2026-10-29-redesign/DESIGN.md`) and the phone follows it (user: "apply
the same design there"). Where this section and the older values below differ, this section is the truth; the code
(`bpm_tokens.dart`, `theme.dart`) carries it.

- **Type:** Montserrat (headings, buttons, labels, tab words, numbers) + Open Sans (text), bundled as static TTF files
  (`assets/fonts/`, OFL; Open Sans has no 500 file — the nearest weight is used). Plus Jakarta Sans is gone.
- **The brand** (the company's; the product's example `#FF4013`, pressed `#C42A05` — also the brand as text) is for the
  main action only: filled buttons, the floating button, the chosen tab's pill, the company name over a screen's title.
  **Blue `#004FD6`** (`BpmTokens.link` + its tints) is for links, "running", what opens, mentions, the chosen filter, my
  reactions, a new notification's edge; **green `#087000`** (`BpmTokens.done`) for done — a flow's acted step, the path
  taken, the action chosen; **navy `#0D2E4E`** for headings and an unread conversation's count.
- **Neutrals:** canvas `#F8FAFE`, hairline `#E2E6EA`, contour `#C4CFDF`, fill `#F1F4F8`, text navy / `#181818` / `#666666`,
  faint `#8095B3`. **Statuses** as the web's: info `#004FD6`/`#E0EAFA`, attention `#9A4F00`/`#FFF1DC` (dot `#FF8800`),
  danger `#C41010`/`#FDE4E4`, success `#087000`/`#E4F5E1` (dot `#22AC14`), neutral `#475569`/`#EEF1F5`; presence green
  `#22AC14`, busy `#C41010`, away `#FF8800`.
- **Shapes:** buttons and the floating button are pills; inputs 8 px (navy line when focused), cards and bubbles 12 px,
  dialogs and a sheet's top 16 px; the scrim navy at 45 %; one soft card shadow.
- **Status pill:** 22 high, a 6 px dot (the brighter shade for waiting and done) and the word as written — no capitals.
- **People:** initials in one of six colours, the same per person as on the web (`BpmTokens.avatarToneOf`, the web's
  `dom.ts` hash of the id).
- **Tabs:** each icon in a colour of its own, as the web menu's — Home blue, Processes teal, Projects violet, Chat green; the chosen tab on a
  light brand pill with its word bold navy.
- **Headers:** the company name over a title in the brand as text (`eyebrow`); a list's header (MY PROCESSES, PROCESS
  FAMILY) quiet grey (`section`).
- **Home's tiles:** a 4 px bar in the state's colour along the top (Monday's), the number big and navy.

## Brand & Style

Calm, dense, readable — an enterprise tool used between meetings, often with one thumb. Hierarchy comes from type
weight, hairlines and a micro shadow, never from decoration. Colour carries meaning (action, attention, status), so it is
used sparingly: most of a screen is white cards on a pale canvas with slate text, and the brand colour marks only what
can be pressed or what is selected.

What we take from the reference (`New folder (16)`): Plus Jakarta Sans, the cobalt + amber + teal palette, hairline cards
on `#F8FAFC`, frosted bars, the small uppercase company name over a large screen title, the avatar with a status dot top
right. What we do **not** take: its CRM content and its two bugs — a title must never overlap the line below it (titles
wrap and push the content down), and a time must never wrap ("10:30 AM" and "Yesterday" are always one line; the title
beside them gives way).

## Colors

### Brand (replaceable)

A company sets its brand colour in `Mobile/company/company.json` → `brandColor` (optional `brandPressedColor`). Only
these follow it: primary buttons, the selected tab, links, focus rings, selected chips, the unread tint, my reactions,
mentions. **Status colours never follow the brand** — Running stays cobalt in every company, as on the web.

Derived values (computed once in `theme.dart`, never typed by hand):

| Token | Default | Rule |
|---|---|---|
| `brand` | `#1E3A8A` | `company.json` `brandColor` |
| `brandPressed` | `#172554` | `brandPressedColor`, else `brand` with HSL lightness −10 points |
| `brandTint6` | `#F2F3F8` | brand 6% over white — unread notification rows |
| `brandTint10` | `#E8EBF3` | brand 10% over white — selected tab indicator, selected chip, mention chip |
| `brandTint14` | `#DFE3EF` | brand 14% over white — avatar initials background, my reaction |

The build script refuses a brand colour with less than **4.5:1** contrast against white (white button text must stay
readable) and says why.

### Neutrals and meaning

| Token | Hex | Use |
|---|---|---|
| canvas | `#F8FAFC` | screen background (L0) |
| surface | `#FFFFFF` | cards, sheets, bars under the frost, inputs |
| hairline | `#E2E8F0` | card border, dividers, bar keylines |
| contour | `#CBD5E1` | input border, secondary button border, sheet/menu contour (L3), drag handle |
| fill | `#F1F5F9` | reaction pills, tags, entity avatar of a channel / Timer, disabled input |
| text-strong | `#0F172A` | titles, names, numbers |
| text-body | `#334155` | message text, paragraphs, values |
| text-muted | `#5A6B82` | metadata, times, placeholders, idle icons (≥ 4.5:1 on white, canvas, tints and amber-bg) |
| text-faint | `#94A3B8` | disabled only, the Offline ring — never for readable text |
| attention | `#F59E0B` | dots, bars, borders that ask for attention — **never text** (2.1:1) |
| attention-ink / -bg | `#B45309` / `#FEF3C7` | text and fill for attention (Pending, timers, mentions of me, raised hand) |
| error | `#DC2626` | error icons, borders, the red badge, the "new messages" line, Leave in a meeting |
| error-ink / -bg | `#B91C1C` / `#FEE2E2` | text on a red fill, the Stuck pill, inline error banners |

### Status (identical meaning to the web)

One component, five tones. A status is always a pill with a **dot + a word**, never colour alone.

| Status (process) | Tone | Ink (text + dot) | Fill | Contrast |
|---|---|---|---|---|
| Running | info | `#1E3A8A` | `#DCE1FF` | 8.0:1 |
| Pending (a waiting step) | attention | `#B45309` | `#FEF3C7` | 4.5:1 |
| Stuck (nobody can act / timer failed) | danger | `#B91C1C` | `#FEE2E2` | 5.3:1 |
| Completed | success | `#0F766E` | `#CCFBF1` | 4.9:1 |
| Cancelled | neutral | `#475569` | `#F1F5F9` | 6.9:1 |

The same five tones serve the other lists, so no new hue appears: ticket status category To do → neutral, In progress →
info, Done → success (the pill shows the customer's status name); delegation Upcoming → attention, Running → info,
Ended → neutral; a meeting card that ended → neutral.

### People (presence)

| Status | Dot (on avatars) | Word beside the name |
|---|---|---|
| Available | solid `#10B981` | — (nothing) |
| Busy | solid `#DC2626` with a white bar across | "Busy" in text-muted |
| Away | solid `#F59E0B` | "Away" in `#B45309` |
| Offline | hollow: white with a 1.5 px `#94A3B8` ring | — (the hollow ring says it) |

The dot sits bottom right on the avatar with a 1.5 px white ring: 8 px on 20–24 px avatars, 10 px on 32–40, 14 px on 56+.

### Chat, notices and meetings (from the web's tokens, same meaning)

| Token | Value | Use |
|---|---|---|
| mention | brand on brandTint10 | "@Name" in a message |
| mention-me | `#B45309` on `#FEF3C7` | "@" the reader |
| mentioning-row | `#FFFBEB` | the background of a message that mentions the reader |
| new-line | error `#DC2626` | the "New" line where unread messages start |
| unread-count | brand fill, white text | a conversation's unread count |
| mention-count | error fill, white text | "@3" — unread messages that mention the reader |
| reaction / mine | fill `#F1F5F9` / brandTint14 + 1 px brand edge | reaction pills |
| notice-unread | brandTint6 + 3 px brand left edge | a notification since the last look |
| meeting-stage | canvas `#F8FAFC` | behind the tiles (light, like the web) |
| meeting-tile | brandTint10 | a person's tile without video |
| meeting-speaking | `#0F766E`, 2 px ring | the person speaking |
| meeting-hand | attention-ink / attention-bg | a raised hand |
| quality good / poor / lost / off | `#0F766E` / `#F59E0B` / `#DC2626` / `#CBD5E1` | the three connection bars |

### Flutter mapping — `ColorScheme` (Material 3, `useMaterial3: true`)

| Role | Value | Who reads it |
|---|---|---|
| `primary` / `onPrimary` | brand / `#FFFFFF` | FilledButton, Switch, progress, focus, links |
| `primaryContainer` / `onPrimaryContainer` | brandTint14 / brand | avatar initials, my reaction |
| `secondary` / `onSecondary` | `#334155` / `#FFFFFF` | (rarely used by M3; kept slate so nothing turns purple) |
| `secondaryContainer` / `onSecondaryContainer` | brandTint10 / brand | NavigationBar indicator, selected FilterChip / SegmentedButton |
| `tertiary` / `onTertiary` | `#B45309` / `#FFFFFF` | attention text |
| `tertiaryContainer` / `onTertiaryContainer` | `#FEF3C7` / `#B45309` | attention fills |
| `error` / `onError` | `#DC2626` / `#FFFFFF` | errors, Badge |
| `errorContainer` / `onErrorContainer` | `#FEE2E2` / `#B91C1C` | error banners, Stuck |
| `surface` / `onSurface` | `#FFFFFF` / `#0F172A` | cards, sheets, dialogs, default text |
| `onSurfaceVariant` | `#5A6B82` | muted text, idle icons |
| `surfaceContainerLowest` / `Low` | `#FFFFFF` / `#FFFFFF` | cards, bottom sheets (M3 defaults point here) |
| `surfaceContainer` | `#F8FAFC` | canvas-level containers |
| `surfaceContainerHigh` | `#F1F5F9` | fills: reactions, tags, disabled inputs |
| `surfaceContainerHighest` | `#E2E8F0` | skeleton blocks, progress tracks |
| `outline` / `outlineVariant` | `#CBD5E1` / `#E2E8F0` | input + secondary button border / hairlines, dividers, card border |
| `shadow` / `scrim` | `#0F172A` / `#0F172A` (used at 24%) | shadows, modal barrier |
| `surfaceTint` | `Colors.transparent` | M3's tint overlay is off — elevation never tints a surface |
| `inverseSurface` / `onInverseSurface` / `inversePrimary` | `#334155` / `#FFFFFF` / `#B6C4FF` | not used on purpose (no dark blocks); set only so M3 has values |

`ThemeData.scaffoldBackgroundColor` = canvas `#F8FAFC`. Everything without a `ColorScheme` slot (brandPressed, the tints,
text tiers, status tones, presence, chat, meeting) is in `BpmTokens` with the names used in the tables above
(`tokens.status(Status.running).ink`, `tokens.presence.away`, …).

## Typography

Plus Jakarta Sans, **bundled** in the app (`assets/fonts/`, OFL; never fetched at run time). The WebView pages get the
same family and the brand colour through the bridge (the product also ships the font in `FrontEnd/fonts/`, one font).
**Tabular figures on every style** (`fontFeatures: [FontFeature.tabularFigures()]` applied once in `theme.dart`), so
numbers, times, counts and process numbers line up everywhere. Slight negative tracking on headlines only.

### Flutter mapping — `TextTheme`

Flutter's `letterSpacing` is in logical pixels (em × size); `height` is line ÷ size. Use
`leadingDistribution: TextLeadingDistribution.even`.

| Slot | Size / line | Weight | letterSpacing | Colour | Used for |
|---|---|---|---|---|---|
| `displaySmall` | 32 / 40 (1.25) | 700 | −0.96 | strong | sign-in company name, the "Done" result |
| `headlineLarge` | 24 / 32 (1.333) | 700 | −0.48 | strong | the root screen title in the top bar, Home stat numbers |
| `headlineMedium` | 20 / 28 (1.4) | 600 | −0.30 | strong | a process / ticket title on its page, Home greeting |
| `headlineSmall` | 18 / 24 (1.333) | 600 | −0.18 | strong | sheet titles, dialog titles |
| `titleLarge` | 18 / 24 (1.333) | 600 | −0.18 | strong | pushed-screen title in the top bar (AppBar reads this slot) — same metrics as headlineSmall |
| `titleMedium` | 16 / 22 (1.375) | 600 | −0.16 | strong | card titles (step name), section headers |
| `titleSmall` | 14 / 20 (1.429) | 600 | 0 | strong | names in rows, message author, list row titles |
| `bodyLarge` | 15 / 22 (1.467) | 400 | −0.075 | body | message text, comment text, input text |
| `bodyMedium` | 14 / 20 (1.429) | 400 | 0 | body | default text, row second lines |
| `bodySmall` | 13 / 18 (1.385) | 400 | 0 | muted | metadata, top bar subtitle, captions, the typing line |
| `labelLarge` | 14 / 20 (1.429) | 600 | 0 | — | button labels |
| `labelMedium` | 12 / 16 (1.333) | 600 | +0.12 | muted | tab labels, times, chip labels, day separators |
| `labelSmall` | 11 / 14 (1.273) | 600 | +0.22 | — | badges, counters, reaction counts |

Two variants live in `BpmTokens.text`: **eyebrow** (labelSmall, uppercase, +0.88, muted — the company name over the
screen title, list group headers) and **pill** (labelSmall, uppercase, +0.44 — status pills). Uppercase is applied in the
widget (`toUpperCase()` on display only); screen readers get the normal word.

Rules: titles **wrap** (two lines, then ellipsis — never a fixed height that makes the next line overlap); times, counts
and pills are **one line** (`softWrap: false`) and keep their width — the text beside them shrinks. With system text
scaling, everything scales up to 200%; rows grow in height, nothing is clipped (see EXPERIENCE.md → Accessibility).

## Layout & Spacing

4 / 8 base rhythm: `xs 4 · sm 8 · md 12 · lg 16 · xl 24 · xxl 32`.

- **Edge margin 16** on every screen; **12** inside conversations and threads (more room for text) and on compact phones
  (< 360 dp wide).
- Inside a card: 12 padding on dense cards (task, process row), 16 on content cards (header card, ticket fields).
- Gaps: 4 between a label and its micro-metadata, 8 between title and metadata lines, 12 between parallel controls, 24
  between sections (section header has 20 above, 8 below).
- **Touch targets ≥ 48 × 48** always. A visually smaller control (a 32 px chip, a 20 px reaction pill, a 36 px compact
  button) keeps a 48 px hit area (`MaterialTapTargetSize.padded` / an outer `SizedBox`).
- Row heights: one line 48, two lines 64, three lines 76 (these are minimums; text scaling grows them).
- Fixed heights: top bar (root) 60 + status bar, top bar (pushed) 56 + status bar, tab bar 60 + bottom inset, action bar
  72 + bottom inset (48 button + 12 above and below), composer ≥ 56 (grows to 5 lines, then scrolls).
- **Width classes:** < 600 dp one pane with bottom tabs; **≥ 600 dp two panes** (list 360 dp | detail, a 1 px hairline
  between) and the tabs become a left **navigation rail** (72 dp, same icons, labels and badges). Content inside a pane
  never exceeds 720 dp (forms and the flow centre in wide panes).

## Elevation & Depth

| Level | What | Flutter |
|---|---|---|
| L0 | canvas | `scaffoldBackgroundColor` |
| L1 | cards, list groups, the composer field | `DecoratedBox`: white, 1 px hairline, radius 8, shadows `[BoxShadow(0x0A0F172A, offset (0,1), blur 3), BoxShadow(0x050F172A, offset (0,1), blur 2, spread −1)]` — a `BpmCard` widget; **not** M3 `elevation` (it tints and uses the wrong shadow) |
| L2 | top bar, tab bar, action bar, meeting controls | `ClipRect` + `BackdropFilter(ImageFilter.blur(sigmaX: 12, sigmaY: 12))` over white at 88% (`0xE0FFFFFF`) + 1 px hairline keyline toward the content. With "Reduce transparency" (iOS), and on Android devices where the blur drops frames (one switch in `theme.dart`), white at 97% and no blur |
| L3 | bottom sheets, menus, dialogs, in-app banners, snackbars, the @ picker | white, 1 px contour `#CBD5E1`, shadows `[BoxShadow(0x140F172A, offset (0,12), blur 24, spread −4), BoxShadow(0x0A0F172A, offset (0,4), blur 6, spread −2)]`; modal barrier `#0F172A` at 24% |

Content scrolls **under** L2 bars (the frost is visible); the bars never cast a shadow.

## Shapes

| Radius | Applies to |
|---|---|
| 4 | buttons, inputs, compact buttons, tags, image thumbnails in a composer, small entity avatars (≤ 24 px) |
| 8 | cards, bottom sheets (top corners), dialogs, menus, message attachments, the meeting card, video tiles, entity avatars (≥ 32 px), the extended FAB |
| full | status pills, badges, filter chips, reaction pills, presence dots, people avatars, the tab indicator |

**People are round, things are square.** Person avatar = circle with the person's own picture (user decision
2026-10-29: set on their Profile; cover-cropped) or, without one, their initials (`titleSmall`/`labelMedium`, brand on
brandTint14) - the initials also while the picture loads. Entity avatar = rounded square with an icon: process (flow icon, brand on
brandTint10), report (chart), data list (table), channel (`#`, neutral on fill; private channel: lock), Timer (clock,
neutral on fill), meeting (video, brand on brandTint10). Sizes: 20, 24, 32, 40, 56, 72.

## Iconography

Material Symbols **Rounded**, bundled as a font (Apache-2.0), weight 400, optical size 24, fill 0; fill 1 only for the
selected tab. Sizes 24 (bars, tabs), 20 (inline in rows and buttons), 16 (inside chips and pills). Idle icons
text-muted, active brand, destructive error. Every icon-only button has a text label for screen readers and a 48 px target.

## Components

Each component is one widget in `Mobile/lib/ui/` (name in brackets) and reads only the theme.

### Top bar `[BpmTopBar]` — L2
- **Root screens (tabs):** left: eyebrow company name (from `company.json`, one line, ellipsis) over the screen title
  (`headlineLarge`, one line — root titles are short); right: contextual **search** icon button, then the **avatar
  button** (32 px avatar + presence dot) which opens **Me**. Height 60 + status bar. Padding 16 left, 8 right.
- **Pushed screens:** back button (48), title (`titleLarge`, wraps to 2 lines) over an optional subtitle (`bodySmall`,
  1 line), up to two trailing icon buttons; more go into a ⋯ menu. Height ≥ 56 + status bar; grows when the title wraps.
- A conversation's bar shows the person's presence dot on a 32 px avatar (direct message) or the channel's entity avatar.

### Tab bar `[BpmTabBar]` — L2
- Home · Processes · Projects · Chat (Notifications is under the avatar, user decision 2026-10-29); only Chat carries a badge — its new
  messages since the tab was last opened.
- 60 high + bottom inset. Icon 24 in a 56 × 30 indicator pill (brandTint10 when selected), label `labelMedium` below.
  Selected: brand icon (filled) + brand label; idle: text-muted.
- **Badge** `[BpmBadge]`: red `#DC2626` fill, white `labelSmall` bold, 18 high, min 18 wide, fully round, 2 px white ring,
  top-right of the icon; "99+" cap. **Dot badge**: 8 px red with the white ring (Chat when only "other unread" exist).
  Home = tasks waiting for me; Chat = the chat badge (number or dot); Notifications = unread notifications.

### Buttons `[BpmButton]`
| Kind | Look | When |
|---|---|---|
| Primary | brand fill, white `labelLarge`, radius 4, 48 high; pressed brandPressed | the one main action on a screen / in an action bar |
| Secondary | white, 1 px contour, text-strong | every other action |
| Reject | white, 1 px error `#DC2626` border, error-ink text | an action the backend marks as rejecting (see EXPERIENCE.md, form) |
| Destructive text | no fill, error-ink text | Sign out, Leave channel, Delete in sheets |
| Compact | 36 visual / 48 target, `labelLarge` 13 | inside cards and flow boxes ("Open task", "Join") |
| Icon | 48 × 48, icon 24 | bars, composer |
| Extended FAB | brand fill, radius 8, 48 high, icon + label, shadow `0 8 16 −4 brand@35%`; shrinks to a 48 icon-only button when the list scrolls down | Start new process (Home), New message (Chat) |

Busy state: the label is replaced by a 18 px spinner in the same colour; the button keeps its width; the other buttons
in the bar are disabled. Disabled: 40% opacity, no shadow.

### Action bar `[BpmActionBar]` — L2
Native, pinned to the bottom of a form, a report and a ticket. 12 top padding, 16 sides, bottom inset.
- 1 action → full width. 2 → side by side, equal width, **primary on the right**. 3 or more → primary on the right
  (2/3 width) + **"More"** secondary on the left, which opens a sheet with the rest (each a full-width button, same kinds).
- Reports: **Refresh** (secondary) + **Download** (primary).
- Above the buttons, an optional one-line note (`bodySmall`): a waiting reason (attention-ink), a read-only reason
  (muted). When the action bar has no buttons at all, the note alone takes its place.
- Hides while the keyboard is up (fields are never covered), returns when it closes.

### Cards
- **Task card `[TaskCard]`** (Home → Waiting for me), L1, padding 12:
  row 1 — process name + "No. 1042" (`labelMedium`, muted, one line) left · timer chip right;
  row 2 — the step name (`titleMedium`, wraps to 2);
  row 3 — 20 px initiator avatar + "Ayse Kaya" (`bodySmall`) · "waiting 3h" (one line).
  Timer chip: a pill, 22 high, clock icon 14 + `labelSmall`: attention tone "Approve 09:00"; danger tone "Timer could
  not act". The whole card is one tap target (opens the form) and one screen-reader node.
- **Process row `[ProcessRow]`** (lists): white row in an L1 group; left 40 px process entity avatar (omitted on a
  process's own page); line 1 title (`titleSmall`, wraps to 2) + status pill right (top-aligned); line 2 metadata
  (`bodySmall`: "No. 1042 · Manager approval"); line 3 optional ("Ayse Kaya · 27 Oct"). Hairline between rows, inset
  to the text.
- **Header card** (process flow, ticket): L1, padding 16; title `headlineMedium` (wraps), pill row, a two-column
  definition list (label `labelMedium` muted / value `bodyMedium`).
- **Delegation note** (Home): brandTint6 fill, 1 px brandTint14 border, radius 8, people icon + one sentence +
  chevron (opens My delegations).

### Flow map `[FlowMap]` (process flow — the one picture of a process)
The web's `<bpm-flow>` turned for a tall screen: rows top to bottom instead of columns left to right; the same meaning of
colours (the web's `--flow-*`). There is no separate timeline: a step's dates and actions are on its box, its earlier
times in its sheet.
- **Section:** L1 card, padding 0; a 48 head row — "Flow" `titleMedium`, the legend (`labelSmall`, an 8 px mark per
  word: brand dot Done, attention ring Waiting, contour ring Not reached), the ⤢ icon button (48 target); the drawing
  under it at its natural size (16 margin inside the card), sideways scroll when wider than the card.
- **State mark** (24 px, the step's state everywhere — box, sheet): **done** — brand fill, white check; **taken by the
  Timer** — neutral fill, clock; **waiting** — white, 2 px attention ring, 8 px attention dot; **stuck** — white, 2 px
  error ring, "!" error-ink; **closed** (cancelled while waiting) — neutral ring, dash; **not reached** — white, 2 px
  contour ring, empty.
- **Step box:** as wide as the widest row lets it be — (the drawing's width − margins − lanes − gaps) ÷ the most boxes
  in a row, between 168 and 300 (rows line up); padding 10 / 8, radius 8, min height 48. Top: the mark, 8 gap, the name
  `titleSmall` (2 lines, then …) and its lines `labelSmall` muted, one line each (…). Then **Open task** — a primary
  `CompactButton` the box's inner width — when the viewer can act. At the bottom the **actions**, one row, centred: a
  pill 24 high (more with a large text size), 8 px side padding, 6 apart, `labelSmall` w600, shrunk to fit (never under
  40, the name …): the **taken** one brand fill, white text and a white 10 px check; the others surface with a 1 px
  outline — body ink and a muted outline while the step waits, muted ink and a contour outline otherwise.
  Fill and border by state: done — brandTint6, 1.5 px brand; waiting — attention fill, 2 px attention; stuck — error
  fill, 2 px error; closed — neutral fill, 1.5 px neutral ink; not reached — surface, 1.5 px contour dashed 5 / 4, the
  name in muted ink. "×2" — a neutral pill on the top border, 8 from the right — when the process was there more than
  once.
- **Condition box:** 36 high, as wide as its name (128 to the step width), radius 18; branch icon 16 + the name `labelMedium`; brand border when the process passed
  it, contour (dashed) when not. Not tappable.
- **Rows:** 16 margin, 16 between boxes in a row; under a row one 8 px level per path leaving it, at least 40 to the
  next row. Inside a row the boxes sit in the order their paths leave the row above (as on the web), each row centred.
- **Paths:** they leave from under their action (an automatic one spread along the box's bottom) and arrive spread
  along the next box's top (a lone one straight down when it leaves from above the box); orthogonal, 8 px rounded corners; taken — brand 2.5 solid; not taken — contour 1.5 dashed
  5 / 4; an 8 px arrowhead in the path's colour. A path back runs in a lane right of the drawing and enters the step's
  right side, a row-skipping one a lane left of it and the left side; lanes 16 apart, the nearer the steps the nearer
  the lane. No labels on paths — the action they leave from names them.
- **Full screen:** canvas background, 24 margin round the drawing, **Fit** — a secondary `CompactButton` bottom right.
- **Step sheet:** the name `titleLarge` + its pill; every time the process was there, the latest first, divided by
  hairlines: the mark, the lines (`InfoLine`: "Gul Mudur took **Approve**" with the 20 px avatar, "Waiting for …",
  timer, "↩ via …"), the time right (`labelMedium`, one line), a chevron when it opens the step's page.
- No animation; never colour alone — every box has its mark and its words.

### Chat
- **Conversation row `[ConversationRow]`**: 40 px avatar (person round + presence / channel square), title
  `titleSmall` (bold 700 when unread; muted at 60% opacity when muted) + time right (`labelMedium`, one line, never
  wraps); line 2 last message `bodySmall`, one line, ellipsis ("You: …" for mine); right: unread count (brand) or @N
  (red). A channel row without last-message text is one line (48).
- **Message cell `[MessageCell]`** — **flat, full width, no bubbles** (like the web, Slack-like): 32 px avatar left, name
  (`titleSmall`) + time (`labelMedium` muted) on one line, text `bodyLarge` below. Messages by the same person within
  5 minutes join the group: no avatar/name, time shown on long press. 12 px edges. Marks: "(edited)" `labelMedium`
  muted after the text; a deleted message keeps its place as "This message was deleted." (`bodyMedium` italic muted).
  Mentioning me: the whole cell on mentioning-row `#FFFBEB` with a 3 px attention left edge. Highlighted (opened from
  search / push): attention-bg fading out over 2 s.
- **Mention chip**: inline text "@Gul Mudur" in brand on brandTint10, radius 4 (mention-me: attention tones).
- **Reaction pill `[ReactionPill]`**: 28 high (48 target), radius full, fill `#F1F5F9`, emoji 14 + count `labelSmall`;
  mine: brandTint14 + 1 px brand edge + brand count. A trailing "+" pill (smile icon) adds one.
- **Replies link**: "2 replies" (`labelMedium` brand) + up to 3 stacked 20 px avatars + "Last reply 10:42" muted.
- **Day separator**: centred pill "Today" (`labelMedium`, white, 1 px hairline) on a hairline across.
- **New-messages line**: 1 px error line with a right-aligned "New" (`labelSmall`, error-ink).
- **Attachments**: images as 8 px-radius previews, max 240 × 240, aspect kept (2-up grid for several); files as an L1
  row (file-type entity avatar 40, name middle-ellipsis `titleSmall`, size `bodySmall`, download icon).
  Upload state inside the composer: 56 px tile with a circular progress ring + × (cancel); failed: error border,
  "Failed · Retry".
- **Meeting card `[MeetingCard]`**: L1 card on brandTint6, radius 8: meeting entity avatar, "Meeting" (`titleSmall`),
  "Started by Ayse Kaya · 12 min" (`bodySmall`), up to 4 stacked avatars of people inside + "+2", compact primary
  **Join**. Ended: neutral tone, "Meeting ended · 34 min · 6 joined", no button.
- **Typing line**: `bodySmall` muted above the composer, 18 high, three animated dots (static with reduce motion).
- **Composer `[Composer]`**: L2 bar; `+` icon button (attachment sheet), an L1 field (radius 8, grows to 5 lines,
  placeholder "Message #hr-team"), send icon button (brand when there is something to send, faint otherwise). Above it
  when needed: the upload tiles row, the "Editing message · Cancel" bar, the @ picker (L3, max 5 rows).

### Status pill `[StatusPill]`
20 high, padding 0 8, radius full, 6 px dot + 6 gap + pill text (11 px uppercase). Tone from the table above. Screen
reader: "Status: Running".

### Presence dot `[PresenceDot]` and avatars `[PersonAvatar]` `[EntityAvatar]`
As in Colors → People and Shapes. The avatar button in the top bar carries the notifications' badge `[BpmBadge]` on its
top-right corner (the tasks waiting + the ticket notifications not read) and announces "Me, Gul Mudur, Available, 4
notifications".

### Bottom sheet `[BpmSheet]` — L3
Top corners 8, drag handle 32 × 4 contour at 8 from the top, title `headlineSmall` + optional close icon, content
padding 16. Height: content-sized up to 90% of the screen; long lists scroll inside with the title fixed. Sheets that
pick: rows with radio / check on the right; multi-pick sheets have a primary **Done** at the bottom (L2 bar).

### Text field `[BpmTextField]`
48 high, white, 1 px contour, radius 4, padding 12 × 14, text `bodyLarge`, label above (`labelMedium`, strong), helper
below (`bodySmall` muted). Focus: 1.5 px brand. Error: 1.5 px error + message below in error-ink with an alert icon.
Disabled: fill `#F1F5F9`, faint text. Search field variant: 40 visual / 48 target, fill `#F1F5F9`, no border, search icon
inside, radius 8.

### Segmented chips `[FilterChips]`
A horizontal, scrollable row of pills 32 high (48 target), radius full: idle white + 1 px contour + body text; selected
brandTint10 + 1 px brand + brand text. A count sits inside after the label (`labelMedium` muted / brand). A filter with a
value (person filter) shows "Ayse Kaya ×". The Me status choice (Available / Busy / Away) is a three-part segmented
control with the same colours and a presence dot in each part.

### List header `[ListHeader]`
Eyebrow style (11 px uppercase muted) at 16 edge, 20 above / 8 below; optional trailing action ("See all" `labelMedium`
brand, or a `+`). Collapsible variant (Chat sections): a chevron that rotates; what is folded is remembered on the device.

### Empty, skeleton, offline
- **Empty**: one sentence (`bodyMedium` muted) centred in the section's space, with an optional compact secondary
  button. No illustrations.
- **Skeleton**: the real layout with `#E2E8F0` blocks (radius 4, text lines 10 high) inside real cards; a slow shimmer
  (1.2 s); static with reduce motion. Shown only if loading takes > 300 ms.
- **Connection strip `[ConnectionStrip]`**: under the top bar, 36 high, attention-bg, attention-ink `bodySmall` + "Try
  again" `labelMedium` link. Server errors use the error-bg / error-ink tones.

### In-app banner and snackbar `[BpmBanner]` `[BpmSnackbar]` — L3, never dark
- **Banner** (a push while the app is open): top, under the status bar, L3 card radius 8, avatar/entity + title
  (`titleSmall`) + one line (`bodySmall`); 4 s; swipe up to dismiss; tap opens.
- **Snackbar**: bottom, above the tab / action bar, L3 card radius 8, an icon in tone (success check / error alert /
  info) + one sentence (`bodyMedium` strong) + optional action (`labelLarge` brand). 4 s (7 s with an action).

### Dialog `[BpmDialog]` — L3
Only for confirmations of destructive or irreversible steps. Radius 8, title `headlineSmall`, one or two sentences,
buttons right-aligned: secondary "Cancel" + destructive (error fill, white) or primary.

## Do's and Don'ts

**Do**
- Read every colour, size and radius from the theme; add a new value to `BpmTokens` first.
- Write every status as a pill with a word; write presence as a dot and, for Busy / Away, a word.
- Keep one primary button per screen area; everything else secondary.
- Let titles wrap; keep times and counts on one line with their full width.
- Use the same pill, chip and row widgets for processes, tickets and delegations — only the tone changes.
- Keep 48 px targets even when the visible control is smaller.
- Use the device's locale for dates and times; numbers with tabular figures.

**Don't**
- No dark surfaces anywhere (no black snackbar, tooltip, image viewer or meeting stage); no dark theme.
- No amber text (use attention-ink); no `#94A3B8` for anything that must be read.
- No colour from the brand for statuses; no new hue for a new status (pick one of the five tones).
- No bubbles, no left/right alignment by author in chat — flat cells like the web.
- No M3 elevation tints or default M3 shadows; no FAB on screens other than Home and Chat.
- No illustrations, gradients, or decorative icons in empty states.
- No title with a fixed height, no time that wraps, no text drawn over another line (the reference's bug).
- No "request" in any text (a run is a **process**; the starter is the **Initiator** / "Started by").
