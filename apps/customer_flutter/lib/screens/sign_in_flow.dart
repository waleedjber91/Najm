import 'package:material_ui/material_ui.dart';

import '../app_state.dart';
import 'profile_setup_screen.dart';
import 'sign_in_screen.dart';

/// Signs the customer in when needed and completes true once they are; false when they close the sign-in.
/// New customers give their name before it completes, so the caller can continue what they tapped.
Future<bool> requireSignIn(BuildContext context) async {
  final state = AppScope.of(context);
  if (state.signedIn) return true;
  final done = await Navigator.of(context)
      .push<bool>(MaterialPageRoute(fullscreenDialog: true, builder: (_) => const SignInFlow()));
  return done == true && state.signedIn;
}

/// Sign-in, then (for a new account) profile setup, as one pushed route. Pops `true` when signed in.
class SignInFlow extends StatefulWidget {
  const SignInFlow({super.key});

  @override
  State<SignInFlow> createState() => _SignInFlowState();
}

class _SignInFlowState extends State<SignInFlow> {
  bool _popped = false;

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    if (!state.signedIn) return const SignInScreen();
    if (state.needsProfile) return const ProfileSetupScreen();
    if (!_popped) {
      _popped = true;
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) Navigator.of(context).pop(true);
      });
    }
    return const Scaffold();
  }
}
