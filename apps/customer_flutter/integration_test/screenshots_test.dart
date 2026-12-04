// Screenshots of the redesigned screens, on a simulator against the local API (see the README):
//
//   flutter drive -d <simulator> --driver=test_driver/integration_test.dart \
//     --target=integration_test/screenshots_test.dart --dart-define=SHOTS=gallery,home
//
// Files go to docs/ui/customer/. Signs in with the development OTP (123456) as a test customer.
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:material_ui/material_ui.dart';
import 'package:najm_customer/api/api_client.dart';
import 'package:najm_customer/api/models.dart';
import 'package:najm_customer/api/token_store.dart';
import 'package:najm_customer/app_state.dart';
import 'package:najm_customer/config.dart';
import 'package:najm_customer/format.dart';
import 'package:najm_customer/main.dart';
import 'package:najm_customer/screens/home/bookings_tab.dart';
import 'package:najm_customer/screens/home_screen.dart';
import 'package:najm_customer/screens/sign_in_flow.dart';
import 'package:najm_customer/widgets/ui/package_card.dart';

const _shots = String.fromEnvironment('SHOTS', defaultValue: 'gallery');
const _theme = String.fromEnvironment('THEME', defaultValue: 'light');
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

/// Screenshot named `<name>` (light) or `<name>-dark` when the simulator is in dark mode (`THEME=dark`).
Future<void> shot(String name) async {
  await wait(600);
  await binding.takeScreenshot(_theme == 'dark' ? '$name-dark' : name);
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

/// Opens the sign-in over the guest Home (as tapping "Sign in" does).
Future<void> openSignIn() async {
  if (!state.welcomeSeen) {
    await state.finishWelcome();
    await wait();
  }
  requireSignIn(tester.element(find.byType(HomeScreen)));
  await wait();
}

Future<void> signIn() async {
  // Always the test customer, so no real account appears in the screenshots.
  if (state.signedIn && state.api.session?.mobile != '+962${_mobile.substring(1)}') {
    await state.signOut();
    await wait(1500);
  }
  if (state.signedIn) return;
  await openSignIn();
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
  await openSignIn();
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

/// First launch and browsing without an account: welcome, guest Home, a package's page, guest Account.
Future<void> guestShots() async {
  for (final code in ['ar', 'en']) {
    await tap(find.byKey(Key('language-$code')));
    await shot('welcome-$code');
  }
  await tester.drag(find.byType(PageView), const Offset(-400, 0));
  await wait();
  await shot('welcome-en-2');
  await tap(find.byKey(const Key('browse')), ms: 3000);
  for (final code in ['ar', 'en']) {
    await language(code);
    await tab(0);
    await shot('home-guest-$code');
    await tap(find.byType(PackageCard), ms: 2500);
    await shot('package-$code');
    await tester.drag(find.byType(Scrollable).first, const Offset(0, -900));
    await shot('package-$code-2');
    await back();
    await tab(1);
    await shot('account-guest-$code');
    await tab(0);
  }
  await language('ar');
}

/// Gives the test customer a car, an address and an upcoming booking, through the public API.
Future<void> ensureData() async {
  final api = state.api;
  var vehicles = await api.vehicles();
  if (vehicles.isEmpty) {
    final category = (await api.vehicleCategories()).first;
    final makes = await api.makes();
    final make = makes.firstWhere(
      (m) => m.name.contains('Toyota') || m.name.contains('تويوتا'),
      orElse: () => makes.first,
    );
    final model = (await api.models(make.id)).first;
    final color = (await api.colors()).first;
    await api.saveVehicle(null, {
      'vehicleCategoryId': category.id,
      'makeId': make.id,
      'modelId': model.id,
      'colorId': color.id,
      'year': 2022,
      'plateNumber': '12-34567',
    });
    vehicles = await api.vehicles();
  }
  var addresses = await api.addresses();
  if (addresses.isEmpty) {
    await api.saveAddress(null, {
      'label': 'Home',
      'latitude': 31.95,
      'longitude': 35.875,
      'street': 'Abdoun Circle',
      'buildingNumber': '7',
    });
    addresses = await api.addresses();
  }
  if ((await api.bookings()).isNotEmpty) return;
  final vehicle = vehicles.first;
  final package = (await api.packages(vehicleCategoryId: vehicle.category.id)).first;
  final now = businessNow();
  for (var d = 1; d <= 7; d++) {
    final day = DateTime.utc(now.year, now.month, now.day).add(Duration(days: d));
    final availability = await api.availability(
      date: isoDate(day),
      latitude: addresses.first.latitude,
      longitude: addresses.first.longitude,
      vehicleCategoryId: vehicle.category.id,
      packageId: package.id,
      extraIds: const [],
    );
    if (availability.slots.isEmpty) continue;
    await api.book(
      location: BookingLocation.address(addresses.first),
      items: [
        BookingItem(
          vehicle: vehicle,
          package: package,
          extras: const [],
          slot: availability.slots[availability.slots.length ~/ 2],
        ),
      ],
      idempotencyKey: ApiClient.newIdempotencyKey(),
    );
    return;
  }
}

Finder keyStartingWith(String prefix) =>
    find.byWidgetPredicate((w) => w.key is ValueKey<String> && (w.key! as ValueKey<String>).value.startsWith(prefix));

Future<void> checkout() async {
  for (final code in ['ar', 'en']) {
    await language(code);
    await tab(0);
    await tap(find.byKey(const Key('bookNow')), ms: 3000);
    await shot('checkout-1-where-$code');
    await tap(find.byKey(const Key('next')), ms: 2500);
    await tap(keyStartingWith('package-'), ms: 1200);
    await shot('checkout-2-what-$code');
    await tap(find.byKey(const Key('next')), ms: 2500);
    for (var d = 0; d < 7 && keyStartingWith('slot-').evaluate().isEmpty; d++) {
      await tap(find.byKey(Key('day-$d')), ms: 2500);
    }
    await tap(keyStartingWith('slot-'), ms: 1000);
    await shot('checkout-3-when-$code');
    await tap(find.byKey(const Key('next')), ms: 3000);
    await shot('checkout-4-review-$code');
    await tester.drag(find.byType(Scrollable).first, const Offset(0, -900));
    await shot('checkout-4-review-$code-2');
    if (code == 'en') {
      await tap(find.byKey(const Key('next')), ms: 3500);
      await shot('checkout-5-success-$code');
      await back();
      await wait(2000);
    } else {
      await back();
    }
  }
}

Future<void> screens() async {
  final list = find.byType(Scrollable);
  for (final code in ['ar', 'en']) {
    await language(code);
    // Bookings
    await tab(1);
    await shot('bookings-$code');
    // Details and reschedule
    await tap(find.byType(BookingCard), ms: 3000);
    await shot('details-$code');
    await tester.drag(list.first, const Offset(0, -900));
    await shot('details-$code-2');
    if (_theme == 'light') {
      await tester.drag(list.first, const Offset(0, -900));
      await shot('details-$code-3');
      final reschedule = find.byKey(const Key('reschedule'));
      if (reschedule.evaluate().isNotEmpty) {
        await tap(reschedule, ms: 3000);
        for (var d = 1; d < 7 && keyStartingWith('slot-').evaluate().isEmpty; d++) {
          await tap(find.byKey(Key('day-$d')), ms: 2000);
        }
        if (keyStartingWith('slot-').evaluate().isNotEmpty) await tap(keyStartingWith('slot-'), ms: 800);
        await shot('reschedule-$code');
        await back();
      }
    }
    await back();
    if (_theme == 'dark') continue;
    await tap(find.byType(SegmentedButton<bool>), ms: 300);
    await tap(find.text(code == 'ar' ? 'السابقة' : 'Past'), ms: 2500);
    await shot('bookings-past-$code');
    await tap(find.text(code == 'ar' ? 'القادمة' : 'Upcoming'), ms: 1500);
    // Notifications
    await tab(2);
    await shot('notifications-$code');
    // Account and its screens
    await tab(3);
    await shot('account-$code');
    await tap(find.text(code == 'ar' ? 'سياراتي' : 'My cars'), ms: 2500);
    await shot('vehicles-$code');
    await tap(find.text('12-34567'), ms: 3000);
    await shot('vehicle-form-$code');
    await back();
    await back();
    await tap(find.text(code == 'ar' ? 'عناويني' : 'My addresses'), ms: 2500);
    await shot('addresses-$code');
    await tap(find.byType(FloatingActionButton), ms: 2500);
    await shot('address-form-$code');
    await tap(find.byKey(const Key('pickOnMap')), ms: 9000);
    await shot('map-picker-$code');
    await back();
    await back();
    await back();
    await tap(find.text(code == 'ar' ? 'تواصل معنا' : 'Contact us'), ms: 2500);
    await shot('contact-$code');
    await back();
  }
}

Future<void> home() async {
  for (final code in ['ar', 'en']) {
    await language(code);
    await tab(0);
    await tester.drag(find.byType(Scrollable).first, const Offset(0, 2000));
    await wait(2500);
    await shot('home-$code');
    await tester.drag(find.byType(Scrollable).first, const Offset(0, -700));
    await shot('home-$code-2');
    await tester.drag(find.byType(Scrollable).first, const Offset(0, -900));
    await shot('home-$code-3');
    await tester.drag(find.byType(Scrollable).first, const Offset(0, 3000));
    await wait(800);
  }
}

/// Bottom navigation tab by position (0 = Home … last = Account).
Future<void> tab(int index) async => tap(find.byType(NavigationDestination).at(index), ms: 2000);

Future<void> gallery() async {
  await language('ar');
  await tab(3);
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
    final groups = _shots.split(',');
    if (groups.contains('guest')) {
      // As on a first launch: signed out and the welcome not seen yet.
      await const FlutterSecureStorage().delete(key: 'welcomeSeen');
      await SecureTokenStore().clear();
    }
    state = AppState(ApiClient(baseUrl: AppConfig.apiBaseUrl, tokens: SecureTokenStore()));
    await tester.pumpWidget(NajmCustomerApp(state: state));
    await state.load();
    await wait(2500);
    if (groups.contains('guest')) await guestShots();
    if (groups.contains('signin')) await signInShots();
    await signIn();
    await ensureData();
    if (groups.contains('home')) await home();
    if (groups.contains('checkout')) await checkout();
    if (groups.contains('screens')) await screens();
    if (groups.contains('gallery')) await gallery();
  }, timeout: const Timeout(Duration(minutes: 15)));
}
