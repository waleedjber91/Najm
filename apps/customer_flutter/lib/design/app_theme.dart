import 'package:material_ui/material_ui.dart';

import '../api/branding.dart';
import 'tokens.dart';

const fontFamily = 'IBMPlexSansArabic';

/// Black or white, whichever reads better on [background].
Color onColor(Color background) =>
    ThemeData.estimateBrightnessForColor(background) == Brightness.dark ? Colors.white : NajmColors.text;

/// The primary colour as used in dark mode: a dark brand colour (such as navy) is moved toward water blue until
/// it stands out on the dark background, so it keeps its hue instead of turning grey.
Color darkPrimary(Color primary) {
  var c = primary;
  for (var i = 0; i < 12 && c.computeLuminance() < 0.22; i++) {
    c = Color.lerp(c, NajmColors.info, 0.2)!;
  }
  return c;
}

TextTheme _textTheme(Color text, Color secondary) {
  TextStyle style(double size, FontWeight weight, {double height = 1.35, Color? color}) => TextStyle(
    fontFamily: fontFamily,
    fontSize: size,
    fontWeight: weight,
    height: height,
    color: color ?? text,
    letterSpacing: 0,
  );
  return TextTheme(
    displaySmall: style(34, FontWeight.w700, height: 1.2),
    headlineLarge: style(30, FontWeight.w700, height: 1.25),
    headlineMedium: style(26, FontWeight.w700, height: 1.25),
    headlineSmall: style(22, FontWeight.w700, height: 1.3),
    titleLarge: style(20, FontWeight.w700, height: 1.3),
    titleMedium: style(16, FontWeight.w600),
    titleSmall: style(14, FontWeight.w600),
    bodyLarge: style(16, FontWeight.w400, height: 1.5),
    bodyMedium: style(14, FontWeight.w400, height: 1.5),
    bodySmall: style(12, FontWeight.w400, height: 1.45, color: secondary),
    labelLarge: style(15, FontWeight.w600),
    labelMedium: style(13, FontWeight.w600),
    labelSmall: style(11, FontWeight.w500, color: secondary),
  );
}

/// The app theme: primary from the admin's branding, everything else from the design tokens.
ThemeData buildTheme(Branding branding, Brightness brightness) {
  final light = brightness == Brightness.light;
  final primary = light ? branding.primaryColor : darkPrimary(branding.primaryColor);
  final palette = NajmPalette.of(brightness, branding.primaryColor);
  final surface = light ? NajmColors.white : NajmColors.darkSurface;
  final background = light ? NajmColors.background : NajmColors.darkBackground;
  final text = light ? NajmColors.text : NajmColors.darkText;

  final scheme = ColorScheme.fromSeed(seedColor: branding.primaryColor, brightness: brightness).copyWith(
    primary: primary,
    onPrimary: onColor(primary),
    primaryContainer: Color.lerp(primary, surface, light ? 0.88 : 0.75),
    onPrimaryContainer: light ? primary : text,
    secondary: NajmColors.gold,
    onSecondary: NajmColors.onGold,
    secondaryContainer: Color.lerp(NajmColors.gold, surface, light ? 0.82 : 0.7),
    onSecondaryContainer: light ? NajmColors.onGold : text,
    tertiary: NajmColors.info,
    onTertiary: NajmColors.onGold,
    error: NajmColors.error,
    onError: Colors.white,
    surface: surface,
    onSurface: text,
    onSurfaceVariant: palette.textSecondary,
    surfaceContainerLowest: surface,
    surfaceContainerLow: light ? const Color(0xFFFAFBFD) : NajmColors.darkSurface,
    surfaceContainer: palette.surfaceMuted,
    surfaceContainerHigh: palette.surfaceMuted,
    surfaceContainerHighest: light ? const Color(0xFFEDF1F6) : NajmColors.darkSurfaceHigh,
    outline: palette.textMuted,
    outlineVariant: palette.border,
    shadow: palette.shadow,
  );

  final textTheme = _textTheme(text, palette.textSecondary);
  const controlShape = RoundedRectangleBorder(borderRadius: Radii.controlAll);
  const buttonSize = Size(64, 52);
  final buttonText = textTheme.labelLarge!.copyWith(fontSize: 16);

  OutlineInputBorder border(Color color, [double width = 1]) => OutlineInputBorder(
    borderRadius: Radii.controlAll,
    borderSide: BorderSide(color: color, width: width),
  );

  return ThemeData(
    useMaterial3: true,
    brightness: brightness,
    colorScheme: scheme,
    fontFamily: fontFamily,
    textTheme: textTheme,
    scaffoldBackgroundColor: background,
    canvasColor: background,
    extensions: [palette],
    splashFactory: InkSparkle.splashFactory,
    visualDensity: VisualDensity.standard,
    materialTapTargetSize: MaterialTapTargetSize.padded,
    dividerTheme: DividerThemeData(color: palette.border, thickness: 1, space: 1),
    iconTheme: IconThemeData(color: text),
    appBarTheme: AppBarTheme(
      backgroundColor: background,
      foregroundColor: text,
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      scrolledUnderElevation: 0.5,
      shadowColor: palette.shadow,
      centerTitle: false,
      titleTextStyle: textTheme.titleLarge,
    ),
    cardTheme: CardThemeData(
      color: surface,
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      margin: EdgeInsets.zero,
      shape: RoundedRectangleBorder(
        borderRadius: Radii.cardAll,
        side: light ? BorderSide.none : BorderSide(color: palette.border),
      ),
      clipBehavior: Clip.antiAlias,
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: buttonSize,
        shape: controlShape,
        textStyle: buttonText,
        padding: const EdgeInsets.symmetric(horizontal: Space.xl),
      ),
    ),
    elevatedButtonTheme: ElevatedButtonThemeData(
      style: ElevatedButton.styleFrom(minimumSize: buttonSize, shape: controlShape, textStyle: buttonText),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        minimumSize: buttonSize,
        shape: controlShape,
        textStyle: buttonText,
        foregroundColor: light ? primary : text,
        side: BorderSide(color: palette.border, width: 1.5),
        padding: const EdgeInsets.symmetric(horizontal: Space.xl),
      ),
    ),
    textButtonTheme: TextButtonThemeData(
      style: TextButton.styleFrom(
        minimumSize: const Size(Space.tap, Space.tap),
        shape: controlShape,
        textStyle: textTheme.labelLarge,
        foregroundColor: light ? primary : text,
      ),
    ),
    iconButtonTheme: IconButtonThemeData(style: IconButton.styleFrom(minimumSize: const Size(Space.tap, Space.tap))),
    floatingActionButtonTheme: FloatingActionButtonThemeData(
      backgroundColor: primary,
      foregroundColor: scheme.onPrimary,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.all(Radius.circular(18))),
      elevation: 2,
    ),
    chipTheme: ChipThemeData(
      shape: const RoundedRectangleBorder(borderRadius: Radii.controlAll),
      side: BorderSide(color: palette.border),
      backgroundColor: surface,
      selectedColor: scheme.primaryContainer,
      checkmarkColor: scheme.onPrimaryContainer,
      labelStyle: textTheme.labelMedium,
      padding: const EdgeInsets.symmetric(horizontal: Space.s, vertical: Space.s),
    ),
    segmentedButtonTheme: SegmentedButtonThemeData(
      style: SegmentedButton.styleFrom(
        shape: controlShape,
        minimumSize: const Size(0, Space.tap),
        selectedBackgroundColor: primary,
        selectedForegroundColor: scheme.onPrimary,
        side: BorderSide(color: palette.border),
        textStyle: textTheme.labelLarge,
      ),
    ),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: light ? surface : NajmColors.darkSurfaceHigh,
      contentPadding: const EdgeInsets.symmetric(horizontal: Space.l, vertical: Space.l),
      border: border(palette.border),
      enabledBorder: border(palette.border),
      disabledBorder: border(palette.border.withValues(alpha: 0.5)),
      focusedBorder: border(primary, 1.6),
      errorBorder: border(scheme.error),
      focusedErrorBorder: border(scheme.error, 1.6),
      labelStyle: textTheme.bodyMedium!.copyWith(color: palette.textSecondary),
      floatingLabelStyle: textTheme.bodyMedium!.copyWith(color: light ? primary : text),
      hintStyle: textTheme.bodyMedium!.copyWith(color: palette.textMuted),
    ),
    listTileTheme: ListTileThemeData(
      iconColor: palette.textSecondary,
      contentPadding: const EdgeInsetsDirectional.symmetric(horizontal: Space.l),
      minVerticalPadding: Space.m,
      shape: const RoundedRectangleBorder(borderRadius: Radii.controlAll),
      titleTextStyle: textTheme.titleMedium,
      subtitleTextStyle: textTheme.bodySmall,
    ),
    navigationBarTheme: NavigationBarThemeData(
      backgroundColor: surface,
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      height: 70,
      indicatorColor: scheme.primaryContainer,
      indicatorShape: const StadiumBorder(),
      labelTextStyle: WidgetStateProperty.resolveWith(
        (states) => textTheme.labelSmall!.copyWith(
          fontSize: 12,
          fontWeight: states.contains(WidgetState.selected) ? FontWeight.w700 : FontWeight.w500,
          color: states.contains(WidgetState.selected) ? text : palette.textSecondary,
        ),
      ),
      iconTheme: WidgetStateProperty.resolveWith(
        (states) => IconThemeData(
          color: states.contains(WidgetState.selected) ? scheme.onPrimaryContainer : palette.textSecondary,
        ),
      ),
    ),
    bottomSheetTheme: BottomSheetThemeData(
      backgroundColor: surface,
      surfaceTintColor: Colors.transparent,
      modalBackgroundColor: surface,
      shape: const RoundedRectangleBorder(borderRadius: Radii.sheetTop),
      showDragHandle: true,
      dragHandleColor: palette.border,
      clipBehavior: Clip.antiAlias,
    ),
    dialogTheme: DialogThemeData(
      backgroundColor: surface,
      surfaceTintColor: Colors.transparent,
      shape: const RoundedRectangleBorder(borderRadius: Radii.cardAll),
      titleTextStyle: textTheme.titleLarge,
      contentTextStyle: textTheme.bodyMedium,
    ),
    snackBarTheme: SnackBarThemeData(
      behavior: SnackBarBehavior.floating,
      backgroundColor: light ? NajmColors.text : NajmColors.darkSurfaceHigh,
      contentTextStyle: textTheme.bodyMedium!.copyWith(color: Colors.white),
      shape: const RoundedRectangleBorder(borderRadius: Radii.controlAll),
      insetPadding: const EdgeInsets.all(Space.l),
    ),
    progressIndicatorTheme: ProgressIndicatorThemeData(color: primary, linearTrackColor: palette.border),
    badgeTheme: BadgeThemeData(backgroundColor: scheme.error, textColor: Colors.white),
    checkboxTheme: CheckboxThemeData(shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(6))),
    popupMenuTheme: PopupMenuThemeData(
      color: surface,
      surfaceTintColor: Colors.transparent,
      shape: const RoundedRectangleBorder(borderRadius: Radii.controlAll),
      textStyle: textTheme.bodyMedium,
    ),
  );
}
