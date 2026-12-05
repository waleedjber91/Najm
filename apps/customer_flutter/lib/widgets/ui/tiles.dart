import 'package:cached_network_image/cached_network_image.dart';
import 'package:material_ui/material_ui.dart';

import '../../api/models.dart';
import '../../app_state.dart';
import '../../design/tokens.dart';
import '../../l10n/strings.dart';

/// A Jordanian-style plate: dark text in a white, outlined box, always left to right.
class PlateBox extends StatelessWidget {
  const PlateBox(this.plate, {super.key, this.dense = false});

  final String plate;
  final bool dense;

  @override
  Widget build(BuildContext context) => Semantics(
    label: '${S.of(context).plateNumber} $plate',
    excludeSemantics: true,
    child: Container(
      padding: EdgeInsets.symmetric(horizontal: dense ? 6 : Space.s, vertical: dense ? 1 : Space.xxs),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(6),
        border: Border.all(color: NajmColors.text, width: 1.2),
      ),
      child: Text(
        plate,
        textDirection: TextDirection.ltr,
        style: (dense ? context.text.labelSmall : context.text.labelMedium)!.copyWith(
          color: NajmColors.text,
          fontWeight: FontWeight.w700,
          fontFeatures: tabular,
          letterSpacing: 0.6,
        ),
      ),
    ),
  );
}

/// A small label in gold (default car or address).
class GoldBadge extends StatelessWidget {
  const GoldBadge(this.label, {super.key});

  final String label;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: Space.s, vertical: Space.xxs),
    decoration: BoxDecoration(color: context.palette.gold, borderRadius: BorderRadius.circular(40)),
    child: Text(
      label,
      style: context.text.labelSmall!.copyWith(color: context.palette.onGold, fontWeight: FontWeight.w700),
    ),
  );
}

/// An icon in a tinted rounded square.
class IconBadge extends StatelessWidget {
  const IconBadge({super.key, required this.icon, this.color, this.size = 44});

  final IconData icon;
  final Color? color;
  final double size;

  @override
  Widget build(BuildContext context) {
    final c = color ?? context.colors.primary;
    final dark = Theme.of(context).brightness == Brightness.dark;
    return Container(
      width: size,
      height: size,
      decoration: BoxDecoration(
        color: c.withValues(alpha: dark ? 0.22 : 0.12),
        borderRadius: Radii.controlAll,
      ),
      child: Icon(icon, color: dark ? Color.lerp(c, Colors.white, 0.3) : c, size: size * 0.5),
    );
  }
}

/// The car's make logo (set in the admin portal) on a white tile, or a car icon when there is none.
class MakeLogo extends StatelessWidget {
  const MakeLogo({super.key, required this.makeId, this.size = 44});

  final String? makeId;
  final double size;

  @override
  Widget build(BuildContext context) {
    final url = AppScope.of(context).makeLogo(makeId);
    final fallback = IconBadge(icon: Icons.directions_car_filled_outlined, size: size);
    if (url == null) return fallback;
    return ExcludeSemantics(
      child: Container(
        width: size,
        height: size,
        padding: EdgeInsets.all(size * 0.12),
        decoration: BoxDecoration(
          // Logos are drawn for light backgrounds, so the tile stays white in dark mode too.
          color: Colors.white,
          borderRadius: BorderRadius.circular(size <= 28 ? 6 : Radii.small),
          border: Border.all(color: context.palette.border),
        ),
        child: CachedNetworkImage(
          imageUrl: url,
          fit: BoxFit.contain,
          fadeInDuration: Motion.of(context, Motion.fast),
          placeholder: (_, _) => const SizedBox.shrink(),
          errorWidget: (_, _, _) =>
              Icon(Icons.directions_car_filled_outlined, size: size * 0.6, color: NajmColors.textMuted),
        ),
      ),
    );
  }
}

/// A car: make and model, year, a plate box, the car type and a default badge.
class VehicleTile extends StatelessWidget {
  const VehicleTile({super.key, required this.vehicle, this.trailing, this.showDefault = true});

  final Vehicle vehicle;
  final Widget? trailing;
  final bool showDefault;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final v = vehicle;
    return Row(
      children: [
        MakeLogo(makeId: v.make.id),
        const SizedBox(width: Space.m),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Flexible(
                    child: Text(
                      '${v.title} · ${v.year}',
                      style: context.text.titleMedium,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
                  if (showDefault && v.isDefault) ...[const SizedBox(width: Space.s), GoldBadge(s.defaultLabel)],
                ],
              ),
              const SizedBox(height: Space.xs),
              Wrap(
                spacing: Space.s,
                runSpacing: Space.xs,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  PlateBox(v.plateNumber, dense: true),
                  Text('${v.category.name} · ${v.color.name}', style: context.text.bodySmall),
                ],
              ),
            ],
          ),
        ),
        ?trailing,
      ],
    );
  }
}

enum AddressKind { home, work, other }

/// Guesses Home / Work / Other from the label the customer typed.
AddressKind addressKind(String label) {
  final l = label.toLowerCase();
  if (['home', 'house', 'منزل', 'بيت', 'البيت', 'المنزل'].any(l.contains)) return AddressKind.home;
  if (['work', 'office', 'عمل', 'العمل', 'مكتب', 'الشغل', 'شغل'].any(l.contains)) return AddressKind.work;
  return AddressKind.other;
}

IconData addressIcon(AddressKind kind) => switch (kind) {
  AddressKind.home => Icons.home_outlined,
  AddressKind.work => Icons.work_outline,
  AddressKind.other => Icons.place_outlined,
};

/// A place: Home/Work/Other icon, label, details line and a default badge.
class AddressTile extends StatelessWidget {
  const AddressTile({super.key, required this.label, this.summary, this.isDefault = false, this.trailing, this.icon});

  AddressTile.address(Address a, {Key? key, Widget? trailing})
    : this(key: key, label: a.label, summary: a.summary, isDefault: a.isDefault, trailing: trailing);

  final String label;
  final String? summary;
  final bool isDefault;
  final Widget? trailing;

  /// Overrides the icon guessed from the label.
  final IconData? icon;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Row(
      children: [
        IconBadge(icon: icon ?? addressIcon(addressKind(label)), color: context.palette.info),
        const SizedBox(width: Space.m),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Flexible(
                    child: Text(label, style: context.text.titleMedium, maxLines: 1, overflow: TextOverflow.ellipsis),
                  ),
                  if (isDefault) ...[const SizedBox(width: Space.s), GoldBadge(s.defaultLabel)],
                ],
              ),
              if (summary != null && summary!.isNotEmpty) ...[
                const SizedBox(height: Space.xxs),
                Text(summary!, style: context.text.bodySmall, maxLines: 2, overflow: TextOverflow.ellipsis),
              ],
            ],
          ),
        ),
        ?trailing,
      ],
    );
  }
}
