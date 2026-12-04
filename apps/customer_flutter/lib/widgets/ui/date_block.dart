import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';
import '../../format.dart';

/// A calendar-style block: day number over the short month (a business-time instant).
class DateBlock extends StatelessWidget {
  const DateBlock({super.key, required this.at, this.highlight = false});

  final DateTime at;
  final bool highlight;

  @override
  Widget build(BuildContext context) {
    final locale = Localizations.localeOf(context).languageCode;
    final day = businessTime(at);
    final palette = context.palette;
    final colors = context.colors;
    final background = highlight ? palette.gold : colors.primaryContainer;
    final foreground = highlight ? palette.onGold : colors.onPrimaryContainer;
    return Container(
      width: 56,
      padding: const EdgeInsets.symmetric(vertical: Space.s),
      decoration: BoxDecoration(color: background, borderRadius: Radii.controlAll),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Text(
            formatDayNumber(day),
            style: context.text.titleLarge!.copyWith(color: foreground, fontFeatures: tabular, height: 1.1),
          ),
          Text(
            formatMonthShort(day, locale),
            maxLines: 1,
            overflow: TextOverflow.fade,
            softWrap: false,
            style: context.text.labelSmall!.copyWith(color: foreground),
          ),
        ],
      ),
    );
  }
}
