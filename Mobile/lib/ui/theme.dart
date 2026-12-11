import 'package:flutter/material.dart';

import '../company.dart';
import 'bpm_tokens.dart';

/// The app's one theme - light only (DESIGN.md: no dark theme, no dark block). Built once from the company's brand
/// colour; status colours never follow the brand. The web's look (the redesign of 2026-10-29, after creatio.com):
/// Montserrat for headings, buttons and labels, Open Sans for text; pill buttons, 8 px inputs, 12 px cards; the brand
/// fills the main action, links are blue, headings navy.
ThemeData buildTheme(Company company) {
  final brand = company.brandColor;
  // The pressed shade is also the brand as text (an eyebrow, a selected tab's word): white on the brand is for fills only.
  final pressed = company.brandPressedColor ?? _darker(brand, 0.15);
  Color tint(double amount) => Color.alphaBlend(brand.withValues(alpha: amount), Colors.white);
  const heading = 'Montserrat';
  const body = 'OpenSans';
  const figures = [FontFeature.tabularFigures()];

  TextStyle style(String family, double size, double line, FontWeight weight, double tracking, Color color) => TextStyle(
    fontFamily: family,
    fontSize: size,
    height: line / size,
    fontWeight: weight,
    letterSpacing: tracking,
    color: color,
    fontFeatures: figures,
    leadingDistribution: TextLeadingDistribution.even,
  );

  final text = TextTheme(
    displaySmall: style(heading, 32, 40, FontWeight.w700, -0.5, BpmTokens.textStrong),
    headlineLarge: style(heading, 24, 32, FontWeight.w700, -0.3, BpmTokens.textStrong),
    headlineMedium: style(heading, 20, 28, FontWeight.w700, -0.2, BpmTokens.textStrong),
    headlineSmall: style(heading, 18, 24, FontWeight.w600, -0.1, BpmTokens.textStrong),
    titleLarge: style(heading, 18, 24, FontWeight.w600, -0.1, BpmTokens.textStrong),
    titleMedium: style(heading, 16, 22, FontWeight.w600, 0, BpmTokens.textStrong),
    titleSmall: style(heading, 14, 20, FontWeight.w600, 0, BpmTokens.textStrong),
    bodyLarge: style(body, 15, 22, FontWeight.w400, 0, BpmTokens.textBody),
    bodyMedium: style(body, 14, 21, FontWeight.w400, 0, BpmTokens.textBody),
    bodySmall: style(body, 13, 18, FontWeight.w400, 0, BpmTokens.textMuted),
    labelLarge: style(heading, 14, 20, FontWeight.w600, 0, BpmTokens.textStrong),
    labelMedium: style(heading, 12, 16, FontWeight.w600, 0, BpmTokens.textMuted),
    labelSmall: style(heading, 11, 14, FontWeight.w600, 0.2, BpmTokens.textStrong),
  );

  final scheme = ColorScheme(
    brightness: Brightness.light,
    primary: brand,
    onPrimary: Colors.white,
    primaryContainer: tint(0.10),
    onPrimaryContainer: pressed,
    secondary: BpmTokens.link,
    onSecondary: Colors.white,
    secondaryContainer: BpmTokens.linkSoft,
    onSecondaryContainer: BpmTokens.link,
    tertiary: BpmTokens.attentionInk,
    onTertiary: Colors.white,
    tertiaryContainer: BpmTokens.attentionBg,
    onTertiaryContainer: BpmTokens.attentionInk,
    error: BpmTokens.error,
    onError: Colors.white,
    errorContainer: BpmTokens.errorBg,
    onErrorContainer: BpmTokens.errorInk,
    surface: BpmTokens.surface,
    onSurface: BpmTokens.textStrong,
    onSurfaceVariant: BpmTokens.textMuted,
    surfaceContainerLowest: BpmTokens.surface,
    surfaceContainerLow: BpmTokens.surface,
    surfaceContainer: BpmTokens.canvas,
    surfaceContainerHigh: BpmTokens.fill,
    surfaceContainerHighest: BpmTokens.hairline,
    outline: BpmTokens.contour,
    outlineVariant: BpmTokens.hairline,
    shadow: BpmTokens.textStrong,
    scrim: BpmTokens.textStrong,
    surfaceTint: Colors.transparent,
    inverseSurface: BpmTokens.textStrong,
    onInverseSurface: Colors.white,
    inversePrimary: tint(0.35),
  );

  // Buttons are pills (Creatio's); a field has 8 px corners and turns navy when it has focus.
  const buttonShape = StadiumBorder();
  const buttonSize = Size(64, BpmTokens.touch);
  const buttonPadding = EdgeInsets.symmetric(horizontal: BpmTokens.xl - 4);
  OutlineInputBorder field(Color color, [double width = 1]) => OutlineInputBorder(
    borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
    borderSide: BorderSide(color: color, width: width),
  );
  final overlayShape = RoundedRectangleBorder(
    borderRadius: BorderRadius.circular(BpmTokens.radiusOverlay),
    side: const BorderSide(color: BpmTokens.hairline),
  );
  final menuShape = RoundedRectangleBorder(
    borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
    side: const BorderSide(color: BpmTokens.hairline),
  );

  return ThemeData(
    useMaterial3: true,
    colorScheme: scheme,
    textTheme: text,
    fontFamily: body,
    scaffoldBackgroundColor: BpmTokens.canvas,
    splashFactory: InkSparkle.splashFactory,
    dividerTheme: const DividerThemeData(color: BpmTokens.hairline, thickness: 1, space: 1),
    appBarTheme: AppBarTheme(
      backgroundColor: BpmTokens.surface.withValues(alpha: 0.92),
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      scrolledUnderElevation: 0,
      foregroundColor: BpmTokens.textStrong,
      titleTextStyle: text.titleLarge,
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        backgroundColor: brand,
        foregroundColor: Colors.white,
        minimumSize: buttonSize,
        padding: buttonPadding,
        shape: buttonShape,
        textStyle: text.labelLarge,
      ).copyWith(overlayColor: WidgetStatePropertyAll(pressed.withValues(alpha: 0.4))),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        foregroundColor: BpmTokens.textStrong,
        backgroundColor: BpmTokens.surface,
        minimumSize: buttonSize,
        padding: buttonPadding,
        shape: buttonShape,
        side: const BorderSide(color: BpmTokens.contour),
        textStyle: text.labelLarge,
      ),
    ),
    textButtonTheme: TextButtonThemeData(
      style: TextButton.styleFrom(
        foregroundColor: BpmTokens.link,
        minimumSize: buttonSize,
        textStyle: text.labelLarge,
        shape: buttonShape,
      ),
    ),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: BpmTokens.surface,
      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
      hintStyle: text.bodyLarge?.copyWith(color: BpmTokens.textMuted),
      border: field(BpmTokens.contour),
      enabledBorder: field(BpmTokens.contour),
      focusedBorder: field(BpmTokens.textStrong, 1.5),
      errorBorder: field(BpmTokens.error, 1.5),
      focusedErrorBorder: field(BpmTokens.error, 1.5),
      errorStyle: text.bodySmall?.copyWith(color: BpmTokens.errorInk),
    ),
    bottomSheetTheme: const BottomSheetThemeData(
      backgroundColor: BpmTokens.surface,
      surfaceTintColor: Colors.transparent,
      modalBarrierColor: BpmTokens.scrim,
      showDragHandle: true,
      dragHandleColor: BpmTokens.contour,
      dragHandleSize: Size(32, 4),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(BpmTokens.radiusOverlay))),
    ),
    dialogTheme: DialogThemeData(
      backgroundColor: BpmTokens.surface,
      surfaceTintColor: Colors.transparent,
      barrierColor: BpmTokens.scrim,
      titleTextStyle: text.headlineSmall,
      shape: overlayShape,
    ),
    popupMenuTheme: PopupMenuThemeData(
      color: BpmTokens.surface,
      surfaceTintColor: Colors.transparent,
      textStyle: text.bodyMedium,
      shape: menuShape,
    ),
    snackBarTheme: SnackBarThemeData(
      backgroundColor: BpmTokens.surface,
      contentTextStyle: text.bodyMedium?.copyWith(color: BpmTokens.textStrong),
      actionTextColor: BpmTokens.link,
      behavior: SnackBarBehavior.floating,
      elevation: 0,
      shape: menuShape,
    ),
    tooltipTheme: TooltipThemeData(
      decoration: BoxDecoration(
        color: BpmTokens.surface,
        borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
        border: Border.all(color: BpmTokens.hairline),
        boxShadow: BpmTokens.overlayShadow,
      ),
      textStyle: text.bodySmall?.copyWith(color: BpmTokens.textStrong),
    ),
    // The tabs (the web menu's look): the chosen one on a light brand pill with its word bold navy; the icons keep their
    // own colours (Shell gives them).
    navigationBarTheme: NavigationBarThemeData(
      height: 64,
      backgroundColor: BpmTokens.surface.withValues(alpha: 0.92),
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      indicatorColor: tint(0.12),
      labelTextStyle: WidgetStateProperty.resolveWith(
        (states) => states.contains(WidgetState.selected)
            ? text.labelMedium!.copyWith(color: BpmTokens.textStrong, fontWeight: FontWeight.w700)
            : text.labelMedium!,
      ),
      iconTheme: WidgetStateProperty.resolveWith(
        (states) => IconThemeData(size: 24, color: states.contains(WidgetState.selected) ? pressed : BpmTokens.textMuted),
      ),
    ),
    navigationRailTheme: NavigationRailThemeData(
      backgroundColor: BpmTokens.surface,
      indicatorColor: tint(0.12),
      selectedIconTheme: IconThemeData(color: pressed),
      unselectedIconTheme: const IconThemeData(color: BpmTokens.textMuted),
      selectedLabelTextStyle: text.labelMedium?.copyWith(color: BpmTokens.textStrong, fontWeight: FontWeight.w700),
      unselectedLabelTextStyle: text.labelMedium,
    ),
    chipTheme: ChipThemeData(
      backgroundColor: BpmTokens.surface,
      selectedColor: BpmTokens.linkSoft,
      side: const BorderSide(color: BpmTokens.contour),
      shape: const StadiumBorder(),
      labelStyle: text.bodyMedium,
    ),
    progressIndicatorTheme: ProgressIndicatorThemeData(color: brand, linearTrackColor: BpmTokens.hairline),
    extensions: [
      BpmTokens(
        brand: brand,
        brandPressed: pressed,
        brandTint6: tint(0.06),
        brandTint10: tint(0.10),
        brandTint14: tint(0.14),
        // The eyebrow (the company's name over a screen's title): small capitals in the brand as text.
        eyebrow: text.labelSmall!.copyWith(letterSpacing: 0.88, color: pressed, fontWeight: FontWeight.w700),
        section: text.labelSmall!.copyWith(letterSpacing: 0.88, color: BpmTokens.textMuted, fontWeight: FontWeight.w700),
        pill: text.labelMedium!.copyWith(letterSpacing: 0),
      ),
    ],
  );
}

Color _darker(Color color, double amount) {
  final hsl = HSLColor.fromColor(color);
  return hsl.withLightness((hsl.lightness - amount).clamp(0.0, 1.0)).toColor();
}
