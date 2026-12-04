import 'package:material_ui/material_ui.dart';

import '../../api/models.dart';
import '../../design/tokens.dart';
import '../../format.dart';
import '../../l10n/strings.dart';
import 'package_image.dart';
import 'price.dart';
import 'surface_card.dart';

enum PackageCardVariant { carousel, list }

/// Shortest and longest duration across car types, for "40–50 min".
(int, int)? packageDurations(ServicePackage p) {
  if (p.prices.isEmpty) return null;
  final minutes = p.prices.map((x) => x.durationMinutes).toList()..sort();
  return (minutes.first, minutes.last);
}

/// Height of a carousel card at the current text size, for the horizontal list that holds it.
double packageCarouselHeight(BuildContext context) {
  final scale = MediaQuery.textScalerOf(context).scale(1);
  return 140 + 28 + 8 + 12 + 12 + 104 * scale;
}

/// Hero tag shared by a package's card and its details page.
Object packageHeroTag(String packageId) => 'package-image-$packageId';

/// A service package. [PackageCardVariant.carousel] is the tall home card with a hero image;
/// [PackageCardVariant.list] is a compact card with the image on the leading side.
class PackageCard extends StatelessWidget {
  const PackageCard({
    super.key,
    required this.package,
    required this.onTap,
    this.variant = PackageCardVariant.carousel,
    this.width = 280,
    this.hero = true,
  });

  final ServicePackage package;
  final VoidCallback? onTap;
  final PackageCardVariant variant;
  final double width;

  /// Animate the image into the details page.
  final bool hero;

  @override
  Widget build(BuildContext context) => variant == PackageCardVariant.carousel ? _carousel(context) : _list(context);

  Widget _image(double height, {double? width}) {
    final image = PackageImage(url: package.imageUrl, height: height, width: width);
    return hero ? Hero(tag: packageHeroTag(package.id), child: image) : image;
  }

  Widget _meta(BuildContext context) {
    final s = S.of(context);
    final palette = context.palette;
    final durations = packageDurations(package);
    final style = context.text.bodySmall!.copyWith(color: palette.textSecondary);
    return Wrap(
      spacing: Space.m,
      runSpacing: Space.xs,
      children: [
        if (durations != null)
          _IconText(icon: Icons.schedule, text: s.minutesRange(durations.$1, durations.$2), style: style),
        if (package.features.isNotEmpty)
          _IconText(icon: Icons.checklist, text: s.featuresCount(package.features.length), style: style),
      ],
    );
  }

  Widget _carousel(BuildContext context) {
    final s = S.of(context);
    final text = context.text;
    final palette = context.palette;
    final from = package.fromPrice;
    return SizedBox(
      width: width,
      height: packageCarouselHeight(context),
      child: SurfaceCard(
        padding: EdgeInsets.zero,
        onTap: onTap,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Stack(
              children: [
                _image(140, width: width),
                if (from != null)
                  PositionedDirectional(
                    top: Space.m,
                    start: Space.m,
                    child: Container(
                      padding: const EdgeInsets.symmetric(horizontal: Space.s + 2, vertical: Space.xs),
                      decoration: BoxDecoration(color: palette.gold, borderRadius: Radii.smallAll),
                      child: Text(
                        s.fromPrice(formatMoney(from)),
                        style: text.labelMedium!.copyWith(color: palette.onGold, fontFeatures: tabular),
                      ),
                    ),
                  ),
              ],
            ),
            Expanded(
              child: Padding(
                padding: const EdgeInsets.fromLTRB(Space.l, Space.m, Space.l, Space.l),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(package.name, style: text.titleMedium, maxLines: 1, overflow: TextOverflow.ellipsis),
                    const SizedBox(height: Space.xs),
                    Text(
                      package.description ?? package.features.join(' · '),
                      style: text.bodySmall,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                    const Spacer(),
                    _meta(context),
                    const SizedBox(height: Space.s),
                    Align(
                      alignment: AlignmentDirectional.centerEnd,
                      child: _Pill(label: s.bookThis),
                    ),
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _list(BuildContext context) {
    final s = S.of(context);
    final text = context.text;
    final from = package.fromPrice;
    return SurfaceCard(
      padding: const EdgeInsets.all(Space.m),
      onTap: onTap,
      child: Row(
        children: [
          ClipRRect(borderRadius: Radii.controlAll, child: _image(76, width: 76)),
          const SizedBox(width: Space.m),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(package.name, style: text.titleMedium, maxLines: 1, overflow: TextOverflow.ellipsis),
                const SizedBox(height: Space.xxs),
                _meta(context),
                if (from != null) ...[
                  const SizedBox(height: Space.xs),
                  Text(s.fromPrice(formatMoney(from)), style: text.labelMedium!.copyWith(fontFeatures: tabular)),
                ],
              ],
            ),
          ),
          Icon(Icons.adaptive.arrow_forward, size: 18, color: context.palette.textMuted),
        ],
      ),
    );
  }
}

/// A tappable service row: leading photo, name, two-line description and a big trailing price.
class ServiceRow extends StatelessWidget {
  const ServiceRow({super.key, required this.package, required this.onTap});

  final ServicePackage package;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final text = context.text;
    final palette = context.palette;
    final from = package.fromPrice;
    return SurfaceCard(
      onTap: onTap,
      padding: const EdgeInsets.all(Space.m),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          ClipRRect(
            borderRadius: Radii.controlAll,
            child: PackageImage(url: package.imageUrl, height: 72, width: 72),
          ),
          const SizedBox(width: Space.m),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(package.name, style: text.titleMedium, maxLines: 1, overflow: TextOverflow.ellipsis),
                if (package.description != null || package.features.isNotEmpty) ...[
                  const SizedBox(height: Space.xxs),
                  Text(
                    package.description ?? package.features.join(' · '),
                    style: text.bodySmall,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                  ),
                ],
              ],
            ),
          ),
          if (from != null) ...[
            const SizedBox(width: Space.s),
            Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Text(s.from, style: text.labelSmall!.copyWith(color: palette.textMuted)),
                PriceText(from, currency: false, style: text.titleLarge),
                Text(s.jod, style: text.labelSmall),
              ],
            ),
          ],
        ],
      ),
    );
  }
}

class _IconText extends StatelessWidget {
  const _IconText({required this.icon, required this.text, required this.style});

  final IconData icon;
  final String text;
  final TextStyle style;

  @override
  Widget build(BuildContext context) => Row(
    mainAxisSize: MainAxisSize.min,
    children: [
      Icon(icon, size: 14, color: style.color),
      const SizedBox(width: Space.xs),
      Flexible(
        child: Text(
          text,
          style: style.copyWith(fontFeatures: tabular),
          overflow: TextOverflow.ellipsis,
        ),
      ),
    ],
  );
}

/// The soft "Book →" pill on carousel cards.
class _Pill extends StatelessWidget {
  const _Pill({required this.label});

  final String label;

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    return ExcludeSemantics(
      child: Container(
        padding: const EdgeInsetsDirectional.fromSTEB(Space.m, Space.s - 2, Space.s, Space.s - 2),
        decoration: BoxDecoration(color: colors.primaryContainer, borderRadius: BorderRadius.circular(40)),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(label, style: context.text.labelMedium!.copyWith(color: colors.onPrimaryContainer)),
            const SizedBox(width: Space.xs),
            Icon(Icons.adaptive.arrow_forward, size: 16, color: colors.onPrimaryContainer),
          ],
        ),
      ),
    );
  }
}
