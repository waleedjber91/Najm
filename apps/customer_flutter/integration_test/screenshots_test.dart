// Screenshots of the redesigned screens, on a simulator against the local API (see the README):
//
//   flutter drive -d <simulator> --driver=test_driver/integration_test.dart \
//     --target=integration_test/screenshots_test.dart --dart-define=SHOTS=gallery,home
//
// Files go to docs/ui/customer/. Signs in with the development OTP (123456) as a test customer.
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:material_ui/material_ui.dart';
import 'package:najm_customer/api/api_client.dart';
import 'package:najm_customer/api/token_store.dart';
import 'package:najm_customer/app_state.dart';
import 'package:najm_customer/config.dart';
import 'package:najm_customer/main.dart';

const _shots = String.fromEnvironment('SHOTS', defaultValue: 'gallery');
const _mobile = String.fromEnvironment('MOBILE', defaultValue: '0791112233');

late IntegrationTestWidgetsFlutterBinding binding;
late WidgetTester tester;
late AppState state;

/// Lets real network calls and animations run (pumpAndSettle never settles with shimmers).
Future<void> wait([int ms = 1500]) async {
  final end = DateTime.now().add(Duration(milliseconds: ms));
  while (DateTime.now().isBefore(end)) {
    await tester.pump(const Duration(milliseconds: 50));
  }
}

Future<void> shot(String name) async {
  await wait(600);
  await binding.takeScreenshot(name);
}

Future<void> tap(Finder finder, {int ms = 1200}) async {
  await tester.ensureVisible(finder.first);
  await tester.pump();
  await tester.tap(finder.first);
  await wait(ms);
}

Future<void> back() async {
  tester.state<NavigatorState>(find.byType(Navigator).first).pop();
  await wait();
}

Future<void> language(String code) async {
  await state.setLanguage(code);
  await wait(1500);
}

Future<void> signIn() async {
  // Always the test customer, so no real account appears in the screenshots.
  if (state.signedIn && state.api.session?.mobile != '+962${_mobile.substring(1)}') {
    await state.signOut();
    await wait(1500);
  }
  if (state.signedIn) return;
  final mobile = find.byKey(const Key('mobile'));
  if (mobile.evaluate().isEmpty) return;
  await tester.enterText(mobile, _mobile);
  await tap(find.byKey(const Key('sendCode')), ms: 2000);
  await tester.enterText(find.byKey(const Key('code')), '123456');
  await wait(300);
  final verify = find.byKey(const Key('verify'));
  if (verify.evaluate().isNotEmpty) await tap(verify, ms: 2500);
  await wait(2000);
  final name = find.byKey(const Key('fullName'));
  if (name.evaluate().isNotEmpty) {
    await tester.enterText(name, 'Rana');
    await tap(find.byKey(const Key('saveProfile')), ms: 2000);
  }
}

/// Sign-in and (with a brand-new number) profile setup.
Future<void> signInShots() async {
  if (state.signedIn) {
    await state.signOut();
    await wait(1500);
  }
  for (final code in ['ar', 'en']) {
    await language(code);
    await shot('signin-$code');
  }
  final fresh = '079${DateTime.now().millisecondsSinceEpoch % 10000000}'.padRight(10, '0');
  await tester.enterText(find.byKey(const Key('mobile')), fresh);
  await tap(find.byKey(const Key('sendCode')), ms: 2000);
  await tester.enterText(find.byKey(const Key('code')), '1234');
  await shot('signin-code-en');
  await language('ar');
  await shot('signin-code-ar');
  await tester.enterText(find.byKey(const Key('code')), '123456');
  await tap(find.byKey(const Key('verify')), ms: 3000);
  await shot('profile-ar');
  await language('en');
  await shot('profile-en');
  state.profileDone();
  await wait();
  await state.signOut();
  await wait(1500);
  await language('ar');
}

Future<void> tab(IconData icon) async => tap(find.byIcon(icon), ms: 2000);

Future<void> gallery() async {
  await language('ar');
  await tab(Icons.person_outline);
  await tester.longPress(find.byKey(const Key('version')));
  await wait(2000);
  final list = find.byType(Scrollable).first;
  Future<void> pages(String name) async {
    await shot('$name-1');
    await tester.drag(list, const Offset(0, -1100));
    await shot('$name-2');
    await tester.drag(list, const Offset(0, -1100));
    await shot('$name-3');
    await tester.drag(list, const Offset(0, 3300));
    await wait(500);
  }

  await pages('gallery-ar-light');
  await tap(find.byKey(const Key('galleryDark')));
  await pages('gallery-ar-dark');
  await tap(find.byKey(const Key('galleryLanguage')));
  await pages('gallery-en-dark');
  await tap(find.byKey(const Key('galleryDark')));
  await pages('gallery-en-light');
  await back();
}

void main() {
  binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('screenshots', (t) async {
    tester = t;
    await initializeDateFormatting();
    state = AppState(ApiClient(baseUrl: AppConfig.apiBaseUrl, tokens: SecureTokenStore()));
    await tester.pumpWidget(NajmCustomerApp(state: state));
    await state.load();
    await wait(2500);
    final groups = _shots.split(',');
    if (groups.contains('signin')) await signInShots();
    await signIn();
    if (groups.contains('gallery')) await gallery();
  }, timeout: const Timeout(Duration(minutes: 15)));
}
