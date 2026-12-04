import 'package:material_ui/material_ui.dart';

import '../api/models.dart';

/// Fixed brand colours. The primary colour is not here: it comes from the admin's branding.
abstract final class NajmColors {
  /// Recommended primary ("night navy"); also the built-in default in `Branding.defaults`.
  static const navy = Color(0xFF0B1F3A);

  /// Star gold: highlights, badges, the selected day and rating stars. Always with [onGold] text.
  static const gold = Color(0xFFF5B700);
  static const onGold = Color(0xFF0F172A);

  /// Water blue.
  static const info = Color(0xFF2EC4F1);

  static const white = Color(0xFFFFFFFF);
  static const background = Color(0xFFF5F7FA);
  static const text = Color(0xFF0F172A);
  static const textSecondary = Color(0xFF475569);
  static const textMuted = Color(0xFF94A3B8);
  static const border = Color(0xFFE2E8F0);

  static const success = Color(0xFF16A34A);
  static const warning = Color(0xFFF59E0B);
  static const error = Color(0xFFDC2626);

  // Dark theme neutrals.
  static const darkBackground = Color(0xFF0B1220);
  static const darkSurface = Color(0xFF131C2E);
  static const darkSurfaceHigh = Color(0xFF1B2640);
  static const darkText = Color(0xFFE2E8F0);
  static const darkTextSecondary = Color(0xFFA7B3C6);
  static const darkTextMuted = Color(0xFF6B7A90);
  static const darkBorder = Color(0xFF26324A);
}

/// 8-point spacing.
abstract final class Space {
  static const double xxs = 2;
  static const double xs = 4;
  static const double s = 8;
  static const double m = 12;
  static const double l = 16;
  static const double xl = 24;
  static const double xxl = 32;
  static const double xxxl = 48;

  /// Page side padding.
  static const double gutter = 16;

  /// Gap between page sections.
  static const double section = 24;

  /// Smallest tap target.
  static const double tap = 44;
}

abstract final class Radii {
  static const double card = 20;
  static const double control = 14;
  static const double sheet = 28;
  static const double small = 10;

  static const cardAll = BorderRadius.all(Radius.circular(card));
  static const controlAll = BorderRadius.all(Radius.circular(control));
  static const smallAll = BorderRadius.all(Radius.circular(small));
  static const sheetTop = BorderRadius.vertical(top: Radius.circular(sheet));
}

abstract final class Motion {
  static const fast = Duration(milliseconds: 200);
  static const medium = Duration(milliseconds: 250);
  static const slow = Duration(milliseconds: 300);
  static const curve = Curves.easeOutCubic;

  /// [d], or no animation when the user asked the system to reduce motion.
  static Duration of(BuildContext context, Duration d) =>
      MediaQuery.maybeDisableAnimationsOf(context) ?? false ? Duration.zero : d;
}

/// Colours that depend on light or dark mode and are not part of [ColorScheme]. Read with `context.palette`.
@immutable
class NajmPalette extends ThemeExtension<NajmPalette> {
  const NajmPalette({
    required this.gold,
    required this.onGold,
    required this.info,
    required this.success,
    required this.warning,
    required this.textSecondary,
    required this.textMuted,
    required this.surfaceMuted,
    required this.border,
    required this.shadow,
    required this.heroStart,
    required this.heroEnd,
  });

  factory NajmPalette.of(Brightness brightness, Color primary) => brightness == Brightness.light
      ? NajmPalette(
          gold: NajmColors.gold,
          onGold: NajmColors.onGold,
          info: NajmColors.info,
          success: NajmColors.success,
          warning: NajmColors.warning,
          textSecondary: NajmColors.textSecondary,
          textMuted: NajmColors.textMuted,
          surfaceMuted: NajmColors.background,
          border: NajmColors.border,
          shadow: const Color(0xFF0F172A).withValues(alpha: 0.06),
          heroStart: primary,
          heroEnd: Color.lerp(primary, NajmColors.info, 0.45)!,
        )
      : NajmPalette(
          gold: NajmColors.gold,
          onGold: NajmColors.onGold,
          info: NajmColors.info,
          success: const Color(0xFF22C55E),
          warning: NajmColors.warning,
          textSecondary: NajmColors.darkTextSecondary,
          textMuted: NajmColors.darkTextMuted,
          surfaceMuted: NajmColors.darkSurfaceHigh,
          border: NajmColors.darkBorder,
          shadow: Colors.black.withValues(alpha: 0.35),
          heroStart: Color.lerp(primary, NajmColors.darkBackground, 0.25)!,
          heroEnd: Color.lerp(primary, NajmColors.info, 0.35)!,
        );

  final Color gold;
  final Color onGold;
  final Color info;
  final Color success;
  final Color warning;
  final Color textSecondary;
  final Color textMuted;

  /// A tonal fill one step away from the card colour (chips, plate boxes, skeletons).
  final Color surfaceMuted;
  final Color border;
  final Color shadow;

  /// The brand gradient used for headers and image placeholders.
  final Color heroStart;
  final Color heroEnd;

  LinearGradient get hero => LinearGradient(
    begin: AlignmentDirectional.topStart,
    end: AlignmentDirectional.bottomEnd,
    colors: [heroStart, heroEnd],
  );

  /// Soft, low shadow for cards.
  List<BoxShadow> get softShadow => [BoxShadow(color: shadow, blurRadius: 18, offset: const Offset(0, 6))];

  @override
  NajmPalette copyWith() => this;

  @override
  NajmPalette lerp(NajmPalette? other, double t) {
    if (other == null) return this;
    Color l(Color a, Color b) => Color.lerp(a, b, t)!;
    return NajmPalette(
      gold: l(gold, other.gold),
      onGold: l(onGold, other.onGold),
      info: l(info, other.info),
      success: l(success, other.success),
      warning: l(warning, other.warning),
      textSecondary: l(textSecondary, other.textSecondary),
      textMuted: l(textMuted, other.textMuted),
      surfaceMuted: l(surfaceMuted, other.surfaceMuted),
      border: l(border, other.border),
      shadow: l(shadow, other.shadow),
      heroStart: l(heroStart, other.heroStart),
      heroEnd: l(heroEnd, other.heroEnd),
    );
  }

  /// The colour that stands for a booking status (chips, tracker).
  Color status(BookingStatus status, ColorScheme scheme) => switch (status) {
    BookingStatus.confirmed => scheme.primary,
    BookingStatus.onTheWay => info,
    BookingStatus.arrived => info,
    BookingStatus.serviceStarted => warning,
    BookingStatus.completed => success,
    BookingStatus.cancelled => textMuted,
    BookingStatus.customerUnavailable => scheme.error,
  };
}

extension NajmTheme on BuildContext {
  NajmPalette get palette => Theme.of(this).extension<NajmPalette>()!;
  ColorScheme get colors => Theme.of(this).colorScheme;
  TextTheme get text => Theme.of(this).textTheme;
}

/// The colour for a booking status in the current theme.
Color statusColor(BuildContext context, BookingStatus status) => context.palette.status(status, context.colors);

/// Tabular figures, so prices and times line up.
const tabular = [FontFeature.tabularFigures()];
