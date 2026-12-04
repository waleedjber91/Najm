import 'package:cached_network_image/cached_network_image.dart';
import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';
import 'skeleton.dart';

/// A service photo: cached, shimmering while it loads, and a branded gradient with a service icon when there is
/// no photo or it fails to load.
class PackageImage extends StatelessWidget {
  const PackageImage({super.key, required this.url, this.height, this.width, this.icon = Icons.local_car_wash});

  final String? url;
  final double? height;
  final double? width;
  final IconData icon;

  @override
  Widget build(BuildContext context) {
    final placeholder = _Placeholder(icon: icon, height: height, width: width);
    if (url == null || url!.isEmpty) return placeholder;
    return ExcludeSemantics(
      child: CachedNetworkImage(
        imageUrl: url!,
        height: height,
        width: width,
        fit: BoxFit.cover,
        fadeInDuration: Motion.of(context, Motion.medium),
        placeholder: (context, _) => SkeletonShimmer(
          child: SkeletonBox(height: height ?? 120, width: width, radius: 0),
        ),
        errorWidget: (context, _, _) => placeholder,
      ),
    );
  }
}

class _Placeholder extends StatelessWidget {
  const _Placeholder({required this.icon, this.height, this.width});

  final IconData icon;
  final double? height;
  final double? width;

  @override
  Widget build(BuildContext context) {
    final palette = context.palette;
    final short = (height ?? 120) < 100;
    return Container(
      height: height,
      width: width,
      decoration: BoxDecoration(gradient: palette.hero),
      child: Stack(
        fit: StackFit.expand,
        children: [
          // Soft "bubbles" so the gradient reads as artwork, not an empty box.
          if (!short) ...[
            PositionedDirectional(
              top: -24,
              end: -18,
              child: _Bubble(size: 110, color: Colors.white.withValues(alpha: 0.10)),
            ),
            PositionedDirectional(
              bottom: -30,
              start: 30,
              child: _Bubble(size: 80, color: palette.gold.withValues(alpha: 0.22)),
            ),
          ],
          Center(
            child: Icon(icon, size: short ? 30 : 46, color: Colors.white.withValues(alpha: 0.92)),
          ),
        ],
      ),
    );
  }
}

class _Bubble extends StatelessWidget {
  const _Bubble({required this.size, required this.color});

  final double size;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
    width: size,
    height: size,
    decoration: BoxDecoration(shape: BoxShape.circle, color: color),
  );
}
