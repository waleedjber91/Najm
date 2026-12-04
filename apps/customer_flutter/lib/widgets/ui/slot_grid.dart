import 'package:material_ui/material_ui.dart';

import '../../api/models.dart';
import '../../design/tokens.dart';
import '../../format.dart';

/// Start times as a grid of chips. Each chip has the key `<keyPrefix><startsAt ISO>`.
class SlotGrid extends StatelessWidget {
  const SlotGrid({
    super.key,
    required this.slots,
    required this.selected,
    required this.onSelected,
    this.keyPrefix = 'slot-',
  });

  final List<Slot> slots;
  final DateTime? selected;
  final ValueChanged<Slot> onSelected;
  final String keyPrefix;

  @override
  Widget build(BuildContext context) {
    final locale = Localizations.localeOf(context).languageCode;
    final scale = MediaQuery.textScalerOf(context).scale(1);
    return LayoutBuilder(
      builder: (context, constraints) {
        final columns = constraints.maxWidth / scale >= 340 ? 4 : 3;
        const gap = Space.s;
        final width = (constraints.maxWidth - gap * (columns - 1)) / columns;
        return Wrap(
          spacing: gap,
          runSpacing: gap,
          children: [
            for (final slot in slots)
              _SlotChip(
                key: Key('$keyPrefix${slot.startsAt.toIso8601String()}'),
                label: formatTime(slot.startsAt, locale),
                selected: selected == slot.startsAt,
                width: width,
                onTap: () => onSelected(slot),
              ),
          ],
        );
      },
    );
  }
}

class _SlotChip extends StatelessWidget {
  const _SlotChip({super.key, required this.label, required this.selected, required this.width, required this.onTap});

  final String label;
  final bool selected;
  final double width;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final palette = context.palette;
    return Semantics(
      button: true,
      selected: selected,
      child: AnimatedContainer(
        duration: Motion.of(context, Motion.fast),
        curve: Motion.curve,
        width: width,
        constraints: const BoxConstraints(minHeight: Space.tap + 4),
        decoration: BoxDecoration(
          color: selected ? colors.primary : colors.surface,
          borderRadius: Radii.controlAll,
          border: Border.all(color: selected ? colors.primary : palette.border, width: 1.2),
        ),
        child: Material(
          type: MaterialType.transparency,
          child: InkWell(
            borderRadius: Radii.controlAll,
            onTap: onTap,
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: Space.m, horizontal: Space.xs),
              child: Text(
                label,
                textAlign: TextAlign.center,
                maxLines: 1,
                style: context.text.labelLarge!.copyWith(
                  color: selected ? colors.onPrimary : colors.onSurface,
                  fontFeatures: tabular,
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
