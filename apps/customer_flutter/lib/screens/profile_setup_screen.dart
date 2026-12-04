import 'package:material_ui/material_ui.dart';

import '../app_state.dart';
import '../design/tokens.dart';
import '../l10n/strings.dart';
import '../widgets/auth_shell.dart';
import '../widgets/feedback.dart';
import '../widgets/ui/primary_button.dart';

/// Shown once after the first sign-in: the name the team will use.
class ProfileSetupScreen extends StatefulWidget {
  const ProfileSetupScreen({super.key});

  @override
  State<ProfileSetupScreen> createState() => _ProfileSetupScreenState();
}

class _ProfileSetupScreenState extends State<ProfileSetupScreen> {
  final _name = TextEditingController();
  bool _busy = false;

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    final state = AppScope.of(context);
    final name = _name.text.trim();
    if (name.isEmpty) {
      state.profileDone();
      return;
    }
    setState(() {
      _busy = true;
    });
    try {
      await state.api.updateMe(fullName: name);
      state.profileDone();
    } catch (e) {
      if (mounted) showError(context, e);
    } finally {
      if (mounted) {
        setState(() {
          _busy = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final state = AppScope.of(context);
    return AuthShell(
      title: s.welcome,
      subtitle: s.tagline,
      trailing: (foreground) => TextButton(
        style: TextButton.styleFrom(foregroundColor: foreground),
        onPressed: state.profileDone,
        child: Text(s.skip),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(s.welcomeHint, style: context.text.headlineSmall),
          const SizedBox(height: Space.xl),
          TextField(
            key: const Key('fullName'),
            controller: _name,
            autofocus: true,
            maxLength: 100,
            textCapitalization: TextCapitalization.words,
            autofillHints: const [AutofillHints.name],
            style: context.text.titleMedium,
            decoration: InputDecoration(
              labelText: s.fullName,
              counterText: '',
              prefixIcon: const Icon(Icons.person_outline),
            ),
            onSubmitted: (_) => _save(),
          ),
          const SizedBox(height: Space.xl),
          PrimaryButton(key: const Key('saveProfile'), label: s.continueLabel, loading: _busy, onPressed: _save),
        ],
      ),
    );
  }
}
