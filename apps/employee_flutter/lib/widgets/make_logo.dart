import 'package:material_ui/material_ui.dart';

import '../app_state.dart';

/// The car's make logo (set in the admin portal) on a white tile, or a car icon when there is none.
class MakeLogo extends StatelessWidget {
  const MakeLogo({super.key, required this.makeId, this.size = 40});

  final String? makeId;
  final double size;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final url = AppScope.of(context).makeLogo(makeId);
    final icon = Icon(Icons.directions_car_filled_outlined, size: size * 0.55, color: scheme.onSurfaceVariant);
    return ExcludeSemantics(
      child: Container(
        width: size,
        height: size,
        padding: EdgeInsets.all(size * 0.12),
        alignment: Alignment.center,
        decoration: BoxDecoration(
          // Logos are drawn for light backgrounds, so the tile is white even in dark mode.
          color: url == null ? scheme.surfaceContainerHighest : Colors.white,
          borderRadius: BorderRadius.circular(10),
          border: Border.all(color: scheme.outlineVariant),
        ),
        child: url == null ? icon : Image.network(url, fit: BoxFit.contain, errorBuilder: (_, _, _) => icon),
      ),
    );
  }
}
