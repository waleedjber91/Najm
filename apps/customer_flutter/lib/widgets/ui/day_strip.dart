import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';
import '../../format.dart';
import '../../l10n/strings.dart';

/// A horizontal strip of days (Today, Tomorrow, then weekdays) with the date. The selected day is gold.
/// Each day has the key `day-<i>`.
class DayStrip extends StatelessWidget {
  const DayStrip({
    super.key,
    required this.first,
    required this.count,
    required this.selected,
    required this.onSelected,
  });

  /// The first day (a business-time date at midnight UTC).
  final DateTime first;
  final int count;
  final DateTime selected;
  final ValueChanged<DateTime> onSelected;

  @override
  Widget build(BuildContext context) {
    final scale = MediaQuery.textScalerOf(context).scale(1).clamp(1.0, 1.4);
    return SizedBox(
      height: 84 * scale,
      child: ListView.separated(
        padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
        scrollDirection: Axis.horizontal,
        itemCount: count,
        separatorBuilder: (_, _) => const SizedBox(width: Space.s),
        itemBuilder: (context, i) {
          final day = first.add(Duration(days: i));
          return _Day(
            key: Key('day-$i'),
            index: i,
            day: day,
            selected: day == selected,
            onTap: () => onSelected(day),
            width: 64 * scale,
          );
        },
      ),
    );
  }
}

class _Day extends StatelessWidget {
  const _Day({
    super.key,
    required this.index,
    required this.day,
    required this.selected,
    required this.onTap,
    required this.width,
  });

  final int index;
  final DateTime day;
  final bool selected;
  final VoidCallback onTap;
  final double width;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final palette = context.palette;
    final text = context.text;
    final name = index == 0
        ? s.today
        : index == 1
        ? s.tomorrow
        : formatWeekday(day, locale);
    final foreground = selected ? palette.onGold : context.colors.onSurface;
    return Semantics(
      button: true,
      selected: selected,
      label: '$name ${formatShortDate(day, locale)}',
      excludeSemantics: true,
      child: AnimatedContainer(
        duration: Motion.of(context, Motion.fast),
        curve: Motion.curve,
        width: width,
        decoration: BoxDecoration(
          color: selected ? palette.gold : context.colors.surface,
          borderRadius: Radii.controlAll,
          border: Border.all(color: selected ? palette.gold : palette.border, width: 1.2),
          boxShadow: selected
              ? [BoxShadow(color: palette.gold.withValues(alpha: 0.35), blurRadius: 12, offset: const Offset(0, 4))]
              : null,
        ),
        child: Material(
          type: MaterialType.transparency,
          child: InkWell(
            borderRadius: Radii.controlAll,
            onTap: onTap,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Text(
                  name,
                  maxLines: 1,
                  overflow: TextOverflow.fade,
                  softWrap: false,
                  style: text.labelSmall!.copyWith(color: selected ? palette.onGold : palette.textSecondary),
                ),
                const SizedBox(height: Space.xxs),
                Text(
                  '${day.day}',
                  style: text.titleLarge!.copyWith(color: foreground, fontFeatures: tabular, height: 1.1),
                ),
                Text(
                  formatMonthShort(day, locale),
                  maxLines: 1,
                  style: text.labelSmall!.copyWith(color: selected ? palette.onGold : palette.textMuted),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
