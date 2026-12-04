import 'package:material_ui/material_ui.dart';

import '../app_state.dart';

/// The logo an admin set in Branding, or the bundled Najm logo when there is none (or it fails to load).
/// Screen readers hear the app name, unless [decorative] (the name is already shown next to it).
class BrandLogo extends StatelessWidget {
  const BrandLogo({super.key, this.size = 64, this.decorative = false});

  final double size;
  final bool decorative;

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final Widget fallback = Image.asset('assets/brand/logo.png', height: size, width: size, fit: BoxFit.contain);
    final url = state.branding.logoUrl;
    if (decorative) {
      return ExcludeSemantics(child: url == null ? fallback : _image(url, fallback));
    }
    return Semantics(
      image: true,
      label: state.appName,
      excludeSemantics: true,
      child: url == null ? fallback : _image(url, fallback),
    );
  }

  Widget _image(String url, Widget fallback) =>
      Image.network(url, height: size, width: size, fit: BoxFit.contain, errorBuilder: (_, _, _) => fallback);
}
