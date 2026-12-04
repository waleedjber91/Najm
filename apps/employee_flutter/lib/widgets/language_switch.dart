import 'package:material_ui/material_ui.dart';

import '../app_state.dart';

/// Toggles between Arabic and English.
class LanguageSwitch extends StatelessWidget {
  const LanguageSwitch({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final ar = state.locale.languageCode == 'ar';
    return TextButton(
      onPressed: () => state.setLanguage(ar ? 'en' : 'ar'),
      child: Text(ar ? 'English' : 'العربية'),
    );
  }
}
