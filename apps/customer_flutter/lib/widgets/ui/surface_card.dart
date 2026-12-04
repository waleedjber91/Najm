import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';

/// A rounded card with a soft shadow (light) or a hairline border (dark). Tappable when [onTap] is set.
class SurfaceCard extends StatelessWidget {
  const SurfaceCard({
    super.key,
    required this.child,
    this.onTap,
    this.onLongPress,
    this.padding = const EdgeInsets.all(Space.l),
    this.margin,
    this.color,
    this.gradient,
    this.borderColor,
    this.borderWidth = 1,
    this.radius = Radii.card,
    this.shadow = true,
  });

  final Widget child;
  final VoidCallback? onTap;
  final VoidCallback? onLongPress;
  final EdgeInsetsGeometry padding;
  final EdgeInsetsGeometry? margin;
  final Color? color;
  final Gradient? gradient;
  final Color? borderColor;
  final double borderWidth;
  final double radius;
  final bool shadow;

  @override
  Widget build(BuildContext context) {
    final palette = context.palette;
    final light = Theme.of(context).brightness == Brightness.light;
    final shape = BorderRadius.circular(radius);
    final border = borderColor ?? (light ? null : palette.border);
    return Container(
      margin: margin,
      clipBehavior: Clip.antiAlias,
      decoration: BoxDecoration(
        color: gradient == null ? (color ?? context.colors.surface) : null,
        gradient: gradient,
        borderRadius: shape,
        boxShadow: shadow && light ? palette.softShadow : null,
        border: border == null ? null : Border.all(color: border, width: borderWidth),
      ),
      child: Material(
        type: MaterialType.transparency,
        child: InkWell(
          onTap: onTap,
          onLongPress: onLongPress,
          borderRadius: shape,
          child: Padding(padding: padding, child: child),
        ),
      ),
    );
  }
}
