import 'package:material_ui/material_ui.dart';
import 'package:shimmer/shimmer.dart';

import '../../design/tokens.dart';

/// One moving highlight over placeholder shapes. Still when the user reduces motion.
class SkeletonShimmer extends StatelessWidget {
  const SkeletonShimmer({super.key, required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context) {
    final base = context.palette.surfaceMuted;
    return Shimmer.fromColors(
      enabled: !(MediaQuery.maybeDisableAnimationsOf(context) ?? false),
      baseColor: base,
      highlightColor: Color.lerp(base, context.colors.surface, 0.75)!,
      direction: Directionality.of(context) == TextDirection.rtl ? ShimmerDirection.rtl : ShimmerDirection.ltr,
      child: child,
    );
  }
}

/// A placeholder block (inside a [SkeletonShimmer]).
class SkeletonBox extends StatelessWidget {
  const SkeletonBox({super.key, this.width, this.height = 16, this.radius = Radii.small});

  final double? width;
  final double height;
  final double radius;

  @override
  Widget build(BuildContext context) => Container(
    width: width,
    height: height,
    decoration: BoxDecoration(color: context.palette.surfaceMuted, borderRadius: BorderRadius.circular(radius)),
  );
}

/// Loading cards shaped like the content that will replace them.
class SkeletonList extends StatelessWidget {
  const SkeletonList({super.key, this.count = 3, this.itemHeight = 88, this.padding, this.horizontal = false});

  final int count;
  final double itemHeight;
  final EdgeInsetsGeometry? padding;

  /// A row of carousel-sized cards instead of a column.
  final bool horizontal;

  @override
  Widget build(BuildContext context) {
    final boxes = [
      for (var i = 0; i < count; i++)
        Padding(
          padding: horizontal ? const EdgeInsetsDirectional.only(end: Space.m) : const EdgeInsets.only(bottom: Space.m),
          child: SkeletonBox(height: itemHeight, width: horizontal ? 260 : null, radius: Radii.card),
        ),
    ];
    return Semantics(
      label: MaterialLocalizations.of(context).refreshIndicatorSemanticLabel,
      child: SkeletonShimmer(
        child: Padding(
          padding: padding ?? const EdgeInsets.symmetric(horizontal: Space.gutter),
          child: horizontal
              ? SizedBox(
                  height: itemHeight,
                  child: ListView(
                    scrollDirection: Axis.horizontal,
                    physics: const NeverScrollableScrollPhysics(),
                    children: boxes,
                  ),
                )
              : Column(children: boxes),
        ),
      ),
    );
  }
}
