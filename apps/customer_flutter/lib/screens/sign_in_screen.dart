import 'dart:async';

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../app_state.dart';
import '../design/tokens.dart';
import '../l10n/strings.dart';
import '../widgets/auth_shell.dart';
import '../widgets/feedback.dart';
import '../widgets/language_switch.dart';
import '../widgets/otp_field.dart';
import '../widgets/ui/primary_button.dart';

/// WhatsApp OTP sign-in. The customer account is created on the first sign-in.
class SignInScreen extends StatefulWidget {
  const SignInScreen({super.key});

  @override
  State<SignInScreen> createState() => _SignInScreenState();
}

/// Seconds before a new code can be asked for (the server's `resendAfterSeconds`).
const _resendSeconds = 60;

class _SignInScreenState extends State<SignInScreen> {
  final _mobile = TextEditingController();
  final _code = TextEditingController();
  bool _codeSent = false;
  bool _busy = false;
  int _resendIn = 0;
  Timer? _timer;

  @override
  void dispose() {
    _timer?.cancel();
    _mobile.dispose();
    _code.dispose();
    super.dispose();
  }

  /// The number as the server expects it (07XXXXXXXX). The field shows +962, so customers may type 7XXXXXXXX;
  /// anything else is sent as typed for the server to judge.
  String get _number {
    final digits = _mobile.text.replaceAll(RegExp(r'[^0-9]'), '');
    if (digits.startsWith('962')) return '0${digits.substring(3)}';
    if (digits.startsWith('7')) return '0$digits';
    return digits.isEmpty ? _mobile.text.trim() : digits;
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

  void _startCountdown() {
    _timer?.cancel();
    _resendIn = _resendSeconds;
    _timer = Timer.periodic(const Duration(seconds: 1), (t) {
      if (!mounted) return t.cancel();
      setState(() {
        _resendIn--;
      });
      if (_resendIn <= 0) t.cancel();
    });
  }

  Future<void> _send() => _run(() async {
    await AppScope.of(context).api.requestOtp(_number);
    final resent = _codeSent;
    setState(() {
      _codeSent = true;
      _code.clear();
      _startCountdown();
    });
    if (resent && mounted) showMessage(context, S.of(context).codeResent);
  });

  Future<void> _verify() => _run(() async {
    final state = AppScope.of(context);
    final isNew = await state.api.verifyOtp(_number, _code.text.trim());
    state.signedInNow(isNewUser: isNew);
  });

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return AuthShell(
      title: AppScope.of(context).appName,
      subtitle: s.tagline,
      trailing: (foreground) => LanguageSwitch(pill: true, foreground: foreground),
      leading: !_codeSent
          ? (Navigator.of(context).canPop()
                ? (foreground) => IconButton(
                    tooltip: MaterialLocalizations.of(context).closeButtonTooltip,
                    color: foreground,
                    icon: const Icon(Icons.close),
                    onPressed: () => Navigator.of(context).pop(false),
                  )
                : null)
          : (foreground) => IconButton(
              tooltip: s.changeNumber,
              color: foreground,
              icon: Icon(Icons.adaptive.arrow_back),
              onPressed: _busy
                  ? null
                  : () => setState(() {
                      _codeSent = false;
                    }),
            ),
      child: AnimatedSwitcher(
        duration: Motion.of(context, Motion.medium),
        switchInCurve: Motion.curve,
        child: _codeSent ? _codeStep(s) : _mobileStep(s),
      ),
    );
  }

  Widget _mobileStep(S s) => Column(
    key: const ValueKey('mobileStep'),
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      Text(s.signInTitle, style: context.text.headlineSmall),
      const SizedBox(height: Space.xs),
      _WhatsAppNote(text: s.whatsappNote),
      const SizedBox(height: Space.xl),
      Directionality(
        textDirection: TextDirection.ltr,
        child: TextField(
          key: const Key('mobile'),
          controller: _mobile,
          enabled: !_busy,
          keyboardType: TextInputType.phone,
          autofillHints: const [AutofillHints.telephoneNumberNational],
          inputFormatters: [
            FilteringTextInputFormatter.allow(RegExp(r'[0-9+ ]')),
            LengthLimitingTextInputFormatter(14),
          ],
          style: context.text.titleMedium!.copyWith(fontFeatures: tabular, letterSpacing: 0.5),
          decoration: InputDecoration(
            labelText: s.mobile,
            hintText: s.mobileLocalHint,
            prefixIcon: const _CountryPrefix(),
          ),
          onSubmitted: (_) => _send(),
        ),
      ),
      const SizedBox(height: Space.xl),
      PrimaryButton(
        key: const Key('sendCode'),
        label: s.sendCode,
        icon: Icons.forum_outlined,
        loading: _busy,
        onPressed: _send,
      ),
    ],
  );

  Widget _codeStep(S s) {
    final shown = '+962 ${_number.startsWith('0') ? _number.substring(1) : _number}';
    return Column(
      key: const ValueKey('codeStep'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(s.enterCode, style: context.text.headlineSmall),
        const SizedBox(height: Space.xs),
        _WhatsAppNote(text: s.codeSentTo('\u2066$shown\u2069')),
        const SizedBox(height: Space.xl),
        OtpField(controller: _code, fieldKey: const Key('code'), label: s.code, enabled: !_busy),
        const SizedBox(height: Space.xl),
        PrimaryButton(key: const Key('verify'), label: s.verify, loading: _busy, onPressed: _verify),
        const SizedBox(height: Space.s),
        Wrap(
          alignment: WrapAlignment.center,
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [
            TextButton(
              onPressed: _busy || _resendIn > 0 ? null : _send,
              child: Text(_resendIn > 0 ? s.resendIn(_resendIn) : s.resend),
            ),
            Text('·', style: context.text.bodyMedium!.copyWith(color: context.palette.textMuted)),
            TextButton(
              onPressed: _busy
                  ? null
                  : () => setState(() {
                      _codeSent = false;
                    }),
              child: Text(s.changeNumber),
            ),
          ],
        ),
      ],
    );
  }
}

/// The fixed "+962" before the mobile number.
class _CountryPrefix extends StatelessWidget {
  const _CountryPrefix();

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsetsDirectional.only(start: Space.s, end: Space.s),
    child: Container(
      padding: const EdgeInsets.symmetric(horizontal: Space.s + 2, vertical: Space.s - 2),
      decoration: BoxDecoration(color: context.palette.surfaceMuted, borderRadius: Radii.smallAll),
      child: Text('🇯🇴 +962', style: context.text.titleSmall!.copyWith(fontFeatures: tabular)),
    ),
  );
}

class _WhatsAppNote extends StatelessWidget {
  const _WhatsAppNote({required this.text});

  final String text;

  @override
  Widget build(BuildContext context) => Row(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      Padding(
        padding: const EdgeInsets.only(top: 2),
        child: Icon(Icons.forum_outlined, size: 18, color: context.palette.success),
      ),
      const SizedBox(width: Space.s),
      Expanded(
        child: Text(text, style: context.text.bodyMedium!.copyWith(color: context.palette.textSecondary)),
      ),
    ],
  );
}
