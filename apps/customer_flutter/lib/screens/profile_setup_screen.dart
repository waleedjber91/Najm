import 'package:material_ui/material_ui.dart';

import '../app_state.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';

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
    return Scaffold(
      appBar: AppBar(
        actions: [TextButton(onPressed: state.profileDone, child: Text(s.skip))],
      ),
      body: SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(s.welcome, style: Theme.of(context).textTheme.headlineSmall),
              const SizedBox(height: 8),
              Text(s.welcomeHint),
              const SizedBox(height: 24),
              TextField(
                key: const Key('fullName'),
                controller: _name,
                autofocus: true,
                maxLength: 100,
                textCapitalization: TextCapitalization.words,
                decoration: InputDecoration(labelText: s.fullName),
                onSubmitted: (_) => _save(),
              ),
              const SizedBox(height: 8),
              FilledButton(
                key: const Key('saveProfile'),
                onPressed: _busy ? null : _save,
                child: Text(s.continueLabel),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
