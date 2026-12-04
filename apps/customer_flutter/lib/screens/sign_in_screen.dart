import 'package:material_ui/material_ui.dart';

import '../app_state.dart';
import '../l10n/strings.dart';
import '../widgets/brand_logo.dart';
import '../widgets/feedback.dart';
import '../widgets/language_switch.dart';

/// WhatsApp OTP sign-in. The customer account is created on the first sign-in.
class SignInScreen extends StatefulWidget {
  const SignInScreen({super.key});

  @override
  State<SignInScreen> createState() => _SignInScreenState();
}

class _SignInScreenState extends State<SignInScreen> {
  final _mobile = TextEditingController();
  final _code = TextEditingController();
  bool _codeSent = false;
  bool _busy = false;

  @override
  void dispose() {
    _mobile.dispose();
    _code.dispose();
    super.dispose();
  }

  Future<void> _run(Future<void> Function() action) async {
    setState(() {
      _busy = true;
    });
    try {
      await action();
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

  Future<void> _send() => _run(() async {
    await AppScope.of(context).api.requestOtp(_mobile.text.trim());
    setState(() {
      _codeSent = true;
    });
  });

  Future<void> _verify() => _run(() async {
    final state = AppScope.of(context);
    final isNew = await state.api.verifyOtp(_mobile.text.trim(), _code.text.trim());
    state.signedInNow(isNewUser: isNew);
  });

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(actions: const [LanguageSwitch()]),
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 420),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const BrandLogo(size: 64, decorative: true),
                  const SizedBox(height: 12),
                  Semantics(
                    header: true,
                    child: Text(
                      AppScope.of(context).appName,
                      textAlign: TextAlign.center,
                      style: Theme.of(context).textTheme.headlineMedium,
                    ),
                  ),
                  Text(s.tagline, textAlign: TextAlign.center, style: Theme.of(context).textTheme.bodyLarge),
                  const SizedBox(height: 8),
                  Text(s.signInTitle, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
                  const SizedBox(height: 32),
                  TextField(
                    key: const Key('mobile'),
                    controller: _mobile,
                    enabled: !_codeSent && !_busy,
                    keyboardType: TextInputType.phone,
                    textDirection: TextDirection.ltr,
                    decoration: InputDecoration(labelText: s.mobile, hintText: s.mobileHint),
                    onSubmitted: (_) => _send(),
                  ),
                  const SizedBox(height: 16),
                  if (!_codeSent)
                    FilledButton(key: const Key('sendCode'), onPressed: _busy ? null : _send, child: Text(s.sendCode))
                  else ...[
                    Text(s.codeSentTo(_mobile.text.trim())),
                    const SizedBox(height: 12),
                    TextField(
                      key: const Key('code'),
                      controller: _code,
                      autofocus: true,
                      keyboardType: TextInputType.number,
                      textDirection: TextDirection.ltr,
                      maxLength: 6,
                      decoration: InputDecoration(labelText: s.code),
                      onSubmitted: (_) => _verify(),
                    ),
                    FilledButton(key: const Key('verify'), onPressed: _busy ? null : _verify, child: Text(s.verify)),
                    TextButton(
                      onPressed: _busy
                          ? null
                          : () => setState(() {
                              _codeSent = false;
                            }),
                      child: Text(s.changeNumber),
                    ),
                  ],
                  if (_busy) const Padding(padding: EdgeInsets.only(top: 16), child: LinearProgressIndicator()),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
