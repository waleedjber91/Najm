import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';

/// A card that can be selected: a primary border and a check badge in the corner when [selected].
/// Replaces radio and checkbox list tiles.
class SelectableCard extends StatelessWidget {
  const SelectableCard({
    super.key,
    required this.selected,
    required this.onTap,
    required this.child,
    this.padding = const EdgeInsets.all(Space.l),
    this.multiple = false,
  });

  final bool selected;

  /// Null disables the card (it keeps its look).
  final VoidCallback? onTap;
  final Widget child;
  final EdgeInsetsGeometry padding;

  /// Several can be selected (checkbox semantics); otherwise one of a group (radio semantics).
  final bool multiple;

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final palette = context.palette;
    final light = Theme.of(context).brightness == Brightness.light;
    final duration = Motion.of(context, Motion.fast);
    return Semantics(
      selected: selected,
      checked: multiple ? selected : null,
      inMutuallyExclusiveGroup: multiple ? null : true,
      button: true,
      enabled: onTap != null,
      child: AnimatedContainer(
        duration: duration,
        curve: Motion.curve,
        clipBehavior: Clip.antiAlias,
        decoration: BoxDecoration(
          color: selected ? Color.lerp(colors.surface, colors.primaryContainer, 0.35) : colors.surface,
          borderRadius: Radii.cardAll,
          border: Border.all(color: selected ? colors.primary : palette.border, width: selected ? 2 : 1.2),
          boxShadow: light && selected ? palette.softShadow : null,
        ),
        child: Material(
          type: MaterialType.transparency,
          child: InkWell(
            onTap: onTap,
            borderRadius: Radii.cardAll,
            child: Stack(
              children: [
                Padding(padding: padding, child: child),
                PositionedDirectional(
                  top: Space.s,
                  end: Space.s,
                  child: AnimatedScale(
                    scale: selected ? 1 : 0,
                    duration: duration,
                    curve: Curves.easeOutBack,
                    child: Container(
                      width: 22,
                      height: 22,
                      decoration: BoxDecoration(color: colors.primary, shape: BoxShape.circle),
                      child: Icon(Icons.check, size: 15, color: colors.onPrimary),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
