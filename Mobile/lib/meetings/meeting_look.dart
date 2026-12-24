import 'package:flutter/material.dart';
import 'package:livekit_client/livekit_client.dart';

import '../ui/ui.dart';

/// The meeting's own sizes and the few colours BpmTokens has no name for yet (DESIGN.md "Chat, notices and meetings",
/// mockup.html §12) - the one place for them in this area, to move into BpmTokens when another area needs them. Every
/// colour here is a BpmTokens colour or derived from one.
class MeetingLook {
  MeetingLook._();

  /// Video tiles are 16:9 and never squeezed (user, 2026-10-27).
  static const aspect = 16 / 9;

  /// The small tiles' width on a phone (mockup: 140 x 79); a landscape column grows them a little.
  static const smallWidth = 140.0;
  static const columnShare = 0.2;
  static const columnWidthMax = 220.0;
  static const stageGap = BpmTokens.sm;

  /// The 2 px teal ring of the person speaking.
  static const speakingRing = 2.0;

  /// Name tags: white at 92% with a hairline, on the large tile 28 high, on a small one 20.
  static final tagFill = BpmTokens.surface.withValues(alpha: 0.92);
  static const tagLarge = 28.0;
  static const tagSmall = 20.0;
  static const tagIconLarge = 14.0;
  static const tagIconSmall = 12.0;

  /// The raised hand's round badge (attention tones), with the white ring badges and stacked avatars have.
  static const handBadge = 24.0;
  static const ring = 1.5;

  /// Who is inside, before going in: up to four 24 px avatars overlapping by 8.
  static const stackShown = 4;
  static const stackAvatar = 24.0;
  static const stackOverlap = 8.0;

  /// Initials where there is no video.
  static const faceLarge = 72.0;
  static const faceSmall = 40.0;

  /// The stage's top bar is as high as a pushed screen's (PushedBar); the controls under the stage about this high.
  static const topBarHeight = 56.0;
  static const controlsHeight = 96.0;

  /// Icons inside a row or a pill (DESIGN.md "Iconography": 20).
  static const inlineIcon = 20.0;

  /// The top bar's Chat and People buttons: 36 high pills (a 48 target).
  static const topButton = 36.0;

  /// The three connection bars, 3 px wide, 2 apart.
  static const barWidth = 3.0;
  static const barGap = 2.0;
  static const barRadius = 1.0;
  static const barHeights = [5.0, 8.0, 12.0];

  /// The stage's strip under the top bar (as high as ConnectionStrip), with a 16 px spinner when it waits.
  static const stripHeight = 36.0;
  static const spinner = 16.0;

  /// A reaction's emoji as it rises, and how far and how long.
  static const reactionSize = 34.0;
  static const reactionRise = 96.0;
  static const reactionTime = Duration(seconds: 3);

  /// With "reduce motion" a reaction stays still this long instead (EXPERIENCE.md §12).
  static const reactionStill = Duration(seconds: 2);

  /// A shared screen zooms up to this; a double tap goes to its 100% - or this step when it is smaller than the tile.
  static const zoomMax = 6.0;
  static const zoomStep = 2.0;

  /// Sheets are as high as their content, up to this share of the screen (DESIGN.md "Bottom sheet"); the chat opens at
  /// half and can grow to it.
  static const sheetMax = 0.9;
  static const sheetHalf = 0.5;

  /// Landscape: the bars hide after this without a touch.
  static const barsHideAfter = Duration(seconds: 4);
  static const barsFade = Duration(milliseconds: 200);

  /// Own connection: weak this long before it is said; reconnecting this long before it is called lost.
  static const weakAfter = Duration(seconds: 5);
  static const reconnectGiveUp = Duration(seconds: 30);

  /// The colour of each of the three bars for a connection (good teal, weak amber, lost red, not measured off).
  static List<Color> bars(ConnectionQuality quality) {
    const off = BpmTokens.contour;
    return switch (quality) {
      ConnectionQuality.excellent ||
      ConnectionQuality.good => const [BpmTokens.meetingSpeaking, BpmTokens.meetingSpeaking, BpmTokens.meetingSpeaking],
      ConnectionQuality.poor => const [BpmTokens.attention, BpmTokens.attention, off],
      ConnectionQuality.lost => const [BpmTokens.error, off, off],
      ConnectionQuality.unknown => const [off, off, off],
    };
  }
}
