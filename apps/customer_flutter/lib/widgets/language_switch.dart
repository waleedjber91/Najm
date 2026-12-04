import 'package:material_ui/material_ui.dart';

import '../app_state.dart';
import '../design/tokens.dart';

/// Toggles between Arabic and English. [pill] is the rounded corner button used over the brand header.
class LanguageSwitch extends StatelessWidget {
  const LanguageSwitch({super.key, this.pill = false, this.foreground});

  final bool pill;

  /// Text colour of the pill (the header's text colour).
  final Color? foreground;

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final ar = state.locale.languageCode == 'ar';
    final label = ar ? 'English' : 'العربية';
    void toggle() => state.setLanguage(ar ? 'en' : 'ar');
    if (!pill) return TextButton(onPressed: toggle, child: Text(label));
    final color = foreground ?? context.colors.onSurface;
    return Semantics(
      button: true,
      label: label,
      excludeSemantics: true,
      child: Material(
        color: color.withValues(alpha: 0.14),
        shape: const StadiumBorder(),
        child: InkWell(
          customBorder: const StadiumBorder(),
          onTap: toggle,
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: Space.tap, minWidth: Space.tap),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: Space.l),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Icon(Icons.translate, size: 18, color: color),
                  const SizedBox(width: Space.s),
                  Text(label, style: context.text.labelLarge!.copyWith(color: color)),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
