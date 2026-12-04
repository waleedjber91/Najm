import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:material_ui/material_ui.dart';
import 'package:najm_customer/api/api_client.dart';
import 'package:najm_customer/api/token_store.dart';
import 'package:najm_customer/app_state.dart';
import 'package:najm_customer/main.dart';
import 'package:najm_customer/screens/book_screen.dart';
import 'package:najm_customer/screens/sign_in_screen.dart';
import 'package:najm_customer/widgets/map.dart';
import 'package:najm_customer/widgets/ui/selectable_card.dart';

import 'fake_server.dart';

/// A guest who already saw the welcome, in English, on a phone-sized screen.
Future<AppState> guest(WidgetTester tester, FakeServer server) async {
  tester.view.physicalSize = const Size(1179, 2556);
  tester.view.devicePixelRatio = 3;
  addTearDown(tester.view.reset);
  final state = AppState(ApiClient(baseUrl: 'http://api', tokens: MemoryTokenStore(), httpClient: server.client));
  await state.load(readPreferences: false);
  await state.setLanguage('en');
  await state.finishWelcome();
  await tester.pumpWidget(NajmCustomerApp(state: state));
  await tester.pumpAndSettle();
  return state;
}

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> signIn(WidgetTester tester) async {
  await tester.enterText(find.byKey(const Key('mobile')), '0795550001');
  await tapKey(tester, 'sendCode');
  await tester.enterText(find.byKey(const Key('code')), '123456');
  await tapKey(tester, 'verify');
}

void main() {
  setUpAll(() async {
    await initializeDateFormatting();
    mapTilesEnabled = false;
  });

  testWidgets('a guest sees the services but no Bookings tab, and nothing under /me is called', (tester) async {
    final server = FakeServer();
    await guest(tester, server);

    expect(find.text('Express Wash'), findsOneWidget);
    expect(find.byKey(const Key('signInBanner')), findsOneWidget);
    expect(find.text('My bookings'), findsNothing);
    expect(find.text('Notifications'), findsNothing);
    expect(find.text('Account'), findsOneWidget);
    expect(server.paths.where((p) => p.contains('/me')), isEmpty);
  });

  testWidgets('a guest tapping Book is asked to sign in, and closing it keeps them a guest', (tester) async {
    final server = FakeServer();
    final state = await guest(tester, server);

    await tapKey(tester, 'bookNow');
    expect(find.byType(SignInScreen), findsOneWidget);
    await tester.tap(find.byTooltip('Close'));
    await tester.pumpAndSettle();
    expect(find.byType(SignInScreen), findsNothing);
    expect(find.byType(BookScreen), findsNothing);
    expect(state.signedIn, isFalse);
  });

  testWidgets('after signing in from a package, the checkout opens with it chosen', (tester) async {
    final server = FakeServer()..newUser = true;
    await guest(tester, server);

    await tester.tap(find.text('Express Wash'));
    await tester.pumpAndSettle();
    expect(find.text('Foam wash'), findsOneWidget);
    await tapKey(tester, 'category-suv');
    expect(find.text('9.000 JOD'), findsWidgets); // the price card and the bottom bar
    await tapKey(tester, 'bookPackage');

    await signIn(tester);
    // A new account gives its name first.
    await tester.enterText(find.byKey(const Key('fullName')), 'Rana');
    await tapKey(tester, 'saveProfile');

    expect(find.byType(BookScreen), findsOneWidget);
    await tapKey(tester, 'next');
    final card = tester.widget<SelectableCard>(find.byKey(const Key('package-v1-p1')));
    expect(card.selected, isTrue);
  });

  testWidgets('signing out returns to the guest Home, whose Account has no sign-out', (tester) async {
    final server = FakeServer();
    final state = await guest(tester, server);

    await tester.tap(find.text('Account'));
    await tester.pumpAndSettle();
    expect(find.text('Sign out'), findsNothing);
    await tapKey(tester, 'accountSignIn');
    await signIn(tester);
    expect(state.signedIn, isTrue);
    expect(find.text('My bookings'), findsOneWidget);

    await tester.tap(find.text('Account'));
    await tester.pumpAndSettle();
    await tester.ensureVisible(find.text('Sign out'));
    await tester.tap(find.text('Sign out'));
    await tester.pumpAndSettle();

    expect(state.signedIn, isFalse);
    expect(find.text('My bookings'), findsNothing);
    expect(find.byKey(const Key('signInBanner')), findsOneWidget);
  });

  testWidgets('an expired session returns to the guest Home with a message', (tester) async {
    final server = FakeServer();
    final state = await guest(tester, server);
    await tapKey(tester, 'signInBanner');
    await signIn(tester);
    // The banner books, so signing in from it continues to the checkout.
    expect(find.byType(BookScreen), findsOneWidget);

    state.api.onSignedOut!();
    await tester.pumpAndSettle();
    expect(find.byType(BookScreen), findsNothing);
    expect(find.byKey(const Key('signInBanner')), findsOneWidget);
    expect(find.text('You were signed out. Sign in again to book'), findsOneWidget);
  });
}
