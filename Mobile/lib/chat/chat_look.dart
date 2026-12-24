import 'package:flutter/material.dart';

/// The chat's own measures from DESIGN.md "Chat" that BpmTokens has no slot for yet - the one place for them until they
/// move there (then this file goes). Colours, spacing and radii are BpmTokens' and the theme's.
class ChatLook {
  ChatLook._();

  static const headingAvatar = 56.0;
  static const rowAvatar = 40.0;
  static const messageAvatar = 32.0;
  static const smallAvatar = 24.0;
  static const reactionHeight = 28.0;
  static const count = 20.0;
  static const pill = 32.0;
  static const mentionEdge = 3.0;
  static const pictureWidth = 240.0;
  static const pictureHeight = 180.0;
  static const gridWidth = 288.0;
  static const gridHeight = 112.0;
  static const cardWidth = 300.0;
  static const uploadTile = 56.0;
  static const compactButton = Size(64, 36);
  static const typingHeight = 18.0;

  /// A compact button inside a card (Join): 36 to the eye, 48 to the finger.
  static final compact = FilledButton.styleFrom(minimumSize: compactButton, tapTargetSize: MaterialTapTargetSize.padded);
}
