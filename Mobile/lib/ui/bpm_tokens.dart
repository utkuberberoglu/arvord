import 'package:flutter/material.dart';

/// The five tones every status uses (DESIGN.md "Status"): a pill is always a dot + a word in one of them.
enum Tone { info, attention, danger, success, neutral }

class ToneColors {
  const ToneColors(this.ink, this.fill, [Color? dot]) : dot = dot ?? ink;
  final Color ink;
  final Color fill;

  /// A pill's dot: the ink, or a brighter shade of it (waiting amber, done green - the web's).
  final Color dot;
}

class PresenceColors {
  const PresenceColors({required this.available, required this.busy, required this.away, required this.offlineRing});
  final Color available;
  final Color busy;
  final Color away;
  final Color offlineRing;
}

/// What ColorScheme and TextTheme have no slot for (DESIGN.md): the brand's pressed shade and tints, the text tiers, the
/// status tones, presence, chat and meeting colours, the eyebrow and pill text, spacing and radii. The one place for
/// them: screens read `BpmTokens.of(context)`, never a hex value or a size of their own.
///
/// The values are the web's (`FrontEnd/css/tokens.css`, the redesign of 2026-10-29 after creatio.com): the brand (the
/// company's; the product's orange `#FF4013`) is for the main action, a selected tab and the floating button only; links,
/// "running" and the things one opens are the blue [link]; headings navy; done is green.
@immutable
class BpmTokens extends ThemeExtension<BpmTokens> {
  const BpmTokens({
    required this.brand,
    required this.brandPressed,
    required this.brandTint6,
    required this.brandTint10,
    required this.brandTint14,
    required this.eyebrow,
    required this.section,
    required this.pill,
  });

  final Color brand;
  final Color brandPressed;
  final Color brandTint6;
  final Color brandTint10;
  final Color brandTint14;
  /// The company's name over a screen's title: small capitals in the brand as text.
  final TextStyle eyebrow;

  /// A list's or a part's header (MY PROCESSES, PROCESS FAMILY): the same small capitals, quiet (muted).
  final TextStyle section;
  final TextStyle pill;

  // Neutrals and meaning (DESIGN.md "Colors", the web's tokens.css) - the same in every company.
  static const canvas = Color(0xFFF8FAFE);
  static const surface = Color(0xFFFFFFFF);
  static const hairline = Color(0xFFE2E6EA);
  static const contour = Color(0xFFC4CFDF);
  static const fill = Color(0xFFF1F4F8);
  static const textStrong = Color(0xFF0D2E4E); // navy: headings, names, the things one reads first
  static const textBody = Color(0xFF181818);
  static const textMuted = Color(0xFF666666);
  static const textFaint = Color(0xFF8095B3);
  static const attention = Color(0xFFFF8800);
  static const attentionInk = Color(0xFF9A4F00);
  static const attentionBg = Color(0xFFFFF1DC);
  static const error = Color(0xFFC41010);
  static const errorInk = Color(0xFF9B0C0C);
  static const errorBg = Color(0xFFFDE4E4);
  static const mentioningRow = Color(0xFFFFF8EE);
  static const meetingSpeaking = Color(0xFF087000);

  /// The blue of links, "running" and what opens (the web's cobalt), with its tints (6 %, 10 %, its soft fill).
  static const link = Color(0xFF004FD6);
  static const linkTint6 = Color(0xFFF0F5FD);
  static const linkTint10 = Color(0xFFE6EEFB);
  static const linkSoft = Color(0xFFE0EAFA);

  /// Done (a step that was acted on, the path taken, the action chosen): the web's completed green, and its tint.
  static const done = Color(0xFF087000);
  static const doneBg = Color(0xFFE4F5E1);

  /// The navy of a count that is not an alarm (a conversation's unread messages, as on the web).
  static const navy = Color(0xFF0D2E4E);

  static const presence = PresenceColors(
    available: Color(0xFF22AC14),
    busy: Color(0xFFC41010),
    away: Color(0xFFFF8800),
    offlineRing: Color(0xFF8095B3),
  );

  static const tones = {
    Tone.info: ToneColors(Color(0xFF004FD6), Color(0xFFE0EAFA)),
    Tone.attention: ToneColors(Color(0xFF9A4F00), Color(0xFFFFF1DC), Color(0xFFFF8800)),
    Tone.danger: ToneColors(Color(0xFFC41010), Color(0xFFFDE4E4)),
    Tone.success: ToneColors(Color(0xFF087000), Color(0xFFE4F5E1), Color(0xFF22AC14)),
    Tone.neutral: ToneColors(Color(0xFF475569), Color(0xFFEEF1F5)),
  };

  /// A person's initials in one of six colours, the same for the same person on the web and here ([avatarToneOf]).
  static const avatarTones = [
    ToneColors(Color(0xFF004FD6), Color(0xFFE0EAFA)), // blue
    ToneColors(Color(0xFFC42A05), Color(0xFFFFE8E3)), // orange
    ToneColors(Color(0xFF5B2FD6), Color(0xFFEEE8FD)), // violet
    ToneColors(Color(0xFF087000), Color(0xFFE4F5E1)), // green
    ToneColors(Color(0xFF9A4F00), Color(0xFFFFF1DC)), // amber
    ToneColors(Color(0xFF08697A), Color(0xFFDFF4F7)), // teal
  ];

  /// The tab bar's icons, each in a colour of its own (the web menu's: Home blue, Processes teal, Projects violet, Chat
  /// green).
  static const tabHome = Color(0xFF0058D6);
  static const tabProcesses = Color(0xFF00797A);
  static const tabProjects = Color(0xFF6A3DE8);
  static const tabChat = Color(0xFF1E7B34);

  /// The web's avatar colour rule (`dom.ts` → toneOf): a 32-bit hash of the person's id, so a person keeps their colour.
  static ToneColors avatarToneOf(String key) {
    var hash = 0;
    for (final unit in key.codeUnits) {
      hash = (hash * 31 + unit) & 0xFFFFFFFF;
    }
    final signed = hash >= 0x80000000 ? hash - 0x100000000 : hash;
    return avatarTones[signed.abs() % avatarTones.length];
  }

  // Spacing (4 / 8 rhythm), radii and fixed sizes.
  static const xs = 4.0;
  static const sm = 8.0;
  static const md = 12.0;
  static const lg = 16.0;
  static const xl = 24.0;
  static const xxl = 32.0;
  static const edge = 16.0;
  static const edgeThread = 12.0;
  static const touch = 48.0;
  static const radiusControl = 8.0; // inputs, small controls (buttons are pills)
  static const radiusCard = 12.0; // cards, bubbles, sheets
  static const radiusOverlay = 16.0; // dialogs, a sheet's top
  static const maxContentWidth = 720.0;
  static const twoPaneWidth = 600.0;

  /// A person or thing inside a line of text (an actor, "waiting for"), and an icon there.
  static const lineAvatar = 20.0;
  static const lineIcon = 20.0;

  /// A compact button inside a card or a timeline item (its target stays 48).
  static const compactHeight = 36.0;

  // Rich text (a ticket's description and comments, widgets/rich_text_view.dart): a quote's bar on its left, the code
  // box's fill, a monospace face (the phone's own: no font file of ours for it), a list marker's width, a table cell's
  // widest, a picture's highest; a panel's colours by its tone ([panelTone]).
  static const quoteBar = contour;
  static const quoteBarWidth = 3.0;
  static const codeFill = fill;
  static const monoFamily = 'monospace';
  static const monoFallback = ['Menlo', 'Courier'];
  static const listMarkerWidth = 24.0;
  static const tableCellWidth = 240.0;
  static const richImageHeight = 320.0;

  /// A rich text panel's colours: info blue, note violet, success green, warning amber, error red.
  static ToneColors panelTone(String tone) => switch (tone) {
    'note' => avatarTones[2],
    'success' => tones[Tone.success]!,
    'warning' => tones[Tone.attention]!,
    'error' => tones[Tone.danger]!,
    _ => tones[Tone.info]!,
  };

  static const cardShadow = [
    BoxShadow(color: Color(0x0F0D2E4E), offset: Offset(0, 1), blurRadius: 2),
  ];
  static const overlayShadow = [
    BoxShadow(color: Color(0x1F0D2E4E), offset: Offset(0, 8), blurRadius: 24, spreadRadius: -6),
  ];

  /// A dialog's and a sheet's scrim: the navy at 45 % (the web's).
  static const scrim = Color(0x730D2E4E);

  /// The extended floating button's own shadow (DESIGN.md: 0 8 16 -4, the brand at 35%).
  static List<BoxShadow> fabShadow(Color brand) => [
    BoxShadow(color: brand.withValues(alpha: 0.35), offset: const Offset(0, 8), blurRadius: 16, spreadRadius: -4),
  ];

  /// A process's status word (as the server sends it) as its tone.
  static Tone toneOfStatus(String status) => switch (status) {
    'Running' => Tone.info,
    'Pending' => Tone.attention,
    'Stuck' => Tone.danger,
    'Completed' => Tone.success,
    _ => Tone.neutral,
  };

  /// A ticket status's category (TicketStatuses.Category) as its tone: To do neutral, In progress info, Done success.
  static Tone toneOfTicketCategory(String category) => switch (category) {
    'InProgress' => Tone.info,
    'Done' => Tone.success,
    _ => Tone.neutral,
  };

  /// A delegation's state (the server's) as its tone: Upcoming attention, Running info, Ended neutral.
  static Tone toneOfDelegation(String state) => switch (state) {
    'Upcoming' => Tone.attention,
    'Running' => Tone.info,
    _ => Tone.neutral,
  };

  static BpmTokens of(BuildContext context) => Theme.of(context).extension<BpmTokens>()!;

  @override
  BpmTokens copyWith({Color? brand}) => this;

  @override
  BpmTokens lerp(ThemeExtension<BpmTokens>? other, double t) => this;
}
