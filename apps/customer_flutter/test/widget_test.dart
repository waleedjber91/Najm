import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:material_ui/material_ui.dart';
import 'package:najm_customer/api/api_client.dart';
import 'package:najm_customer/api/models.dart';
import 'package:najm_customer/api/token_store.dart';
import 'package:najm_customer/app_state.dart';
import 'package:najm_customer/main.dart';
import 'package:najm_customer/screens/sign_in_screen.dart';
import 'package:najm_customer/widgets/map.dart';

import 'fake_server.dart';

Future<AppState> signedIn(FakeServer server) async {
  final tokens = MemoryTokenStore()..session = Session(accessToken: 'a', refreshToken: 'r', mobile: '0795550001');
  final state = AppState(ApiClient(baseUrl: 'http://api', tokens: tokens, httpClient: server.client));
  await state.load(readPreferences: false);
  return state;
}

Future<void> tapText(WidgetTester tester, String text) async {
  await tester.ensureVisible(find.text(text).first);
  await tester.tap(find.text(text).first);
  await tester.pumpAndSettle();
}

void main() {
  setUpAll(() async {
    await initializeDateFormatting();
    mapTilesEnabled = false;
  });

  testWidgets('new customers sign in in Arabic and give their name', (tester) async {
    final requests = <String>[];
    final state = AppState(
      ApiClient(
        baseUrl: 'http://api',
        tokens: MemoryTokenStore(),
        httpClient: MockClient((r) async {
          requests.add('${r.method} ${r.url.path}');
          if (r.url.path.endsWith('/otp/request')) {
            return json({'expiresInSeconds': 300, 'resendAfterSeconds': 60}, 202);
          }
          if (r.url.path.endsWith('/otp/verify')) return json(auth('a', 'r', isNewUser: true));
          if (r.url.path == '/api/v1/me') {
            return json({
              'id': 'u1',
              'mobile': '+962795550001',
              'fullName': 'Rana',
              'email': null,
              'preferredLanguage': 'ar',
            });
          }
          return http.Response('[]', 200);
        }),
      ),
    );
    await state.load(readPreferences: false);
    await tester.pumpWidget(NajmCustomerApp(state: state));
    await tester.pumpAndSettle();

    // First launch: the welcome, then sign in from it.
    expect(find.text('نأتي إلى سيارتك'), findsOneWidget);
    await tester.tap(find.byKey(const Key('welcomeSignIn')));
    await tester.pumpAndSettle();
    expect(Directionality.of(tester.element(find.byType(SignInScreen))), TextDirection.rtl);
    await tester.enterText(find.byKey(const Key('mobile')), '0795550001');
    await tapText(tester, 'إرسال الرمز عبر واتساب');
    await tester.enterText(find.byKey(const Key('code')), '123456');
    await tapText(tester, 'دخول');

    expect(find.text('أهلاً بك!'), findsOneWidget);
    await tester.enterText(find.byKey(const Key('fullName')), 'Rana');
    await tapText(tester, 'متابعة');
    expect(find.text('احجز غسيل'), findsOneWidget);
    expect(requests.where((r) => r == 'PATCH /api/v1/me'), hasLength(2)); // language sync + name
  });

  testWidgets('books a car wash with a coupon from start to finish', (tester) async {
    tester.view.physicalSize = const Size(1179, 2556);
    tester.view.devicePixelRatio = 3;
    addTearDown(tester.view.reset);
    final server = FakeServer();
    final state = await signedIn(server);
    await state.setLanguage('en');
    await tester.pumpWidget(NajmCustomerApp(state: state));
    await tester.pumpAndSettle();

    expect(find.text('Express Wash'), findsOneWidget);
    expect(find.text('From 7.500 JOD'), findsOneWidget);
    await tester.tap(find.byKey(const Key('bookNow')));
    await tester.pumpAndSettle();

    // Where: the default address is chosen and covered.
    expect(find.text('We serve this area: Abdoun'), findsOneWidget);
    await tester.tap(find.byKey(const Key('next')));
    await tester.pumpAndSettle();

    // What: the default car is selected; choose the service and an extra.
    await tester.tap(find.byKey(const Key('package-v1-p1')));
    await tester.pumpAndSettle();
    await tapText(tester, 'Air freshener +1.000');
    await tester.tap(find.byKey(const Key('next')));
    await tester.pumpAndSettle();

    // When: tomorrow at 11:00.
    await tester.tap(find.byKey(const Key('day-1')));
    await tester.pumpAndSettle();
    await tapText(tester, '11:00 AM');
    await tester.tap(find.byKey(const Key('next')));
    await tester.pumpAndSettle();

    // Review: a rejected coupon falls back to the full price; a valid one shows the discount.
    expect(find.text('8.500 JOD'), findsWidgets);
    server.rejectCoupon = 'BAD';
    await tester.enterText(find.byKey(const Key('coupon')), 'BAD');
    await tapText(tester, 'Apply');
    expect(find.text('رمز الخصم غير صالح.'), findsOneWidget);
    await tester.enterText(find.byKey(const Key('coupon')), 'TEN');
    await tapText(tester, 'Apply');
    expect(find.text('7.650 JOD'), findsWidgets); // summary card and the bottom bar

    await tester.tap(find.byKey(const Key('next')));
    await tester.pumpAndSettle();
    expect(find.text('Booked!'), findsOneWidget);

    final book = server.requests.lastWhere((r) => r.method == 'POST' && r.url.path == '/api/v1/bookings');
    final body = jsonDecode(book.body) as Map<String, dynamic>;
    expect(body['location'], {'addressId': 'ad1'});
    expect(body['couponCode'], 'TEN');
    final item = (body['items'] as List).single as Map<String, dynamic>;
    expect(item['packageId'], 'p1');
    expect(item['extraIds'], ['e1']);
    expect(DateTime.parse(item['startsAt'] as String).toUtc().hour, 8); // 11:00 in Amman
    expect(book.headers['Idempotency-Key'], isNotEmpty);

    // The new booking opens with its details.
    await tapText(tester, 'View booking');
    expect(find.text('Booking K7M2Q9XA'), findsOneWidget);
    await tester.scrollUntilVisible(find.byKey(const Key('cancel')), 300);
    expect(find.byKey(const Key('cancel')), findsOneWidget);
  });

  testWidgets('uses the branding set by an admin and its default language', (tester) async {
    final state = AppState(
      ApiClient(
        baseUrl: 'http://api',
        tokens: MemoryTokenStore(),
        httpClient: MockClient((r) async {
          if (r.url.path == '/api/v1/branding') {
            return http.Response(
              jsonEncode({
                'appName': {'en': 'Shine', 'ar': 'لمعة'},
                'primaryColor': '#12AB34',
                'logoUrl': null,
                'defaultLanguage': 'en',
              }),
              200,
              headers: {'content-type': 'application/json; charset=utf-8'},
            );
          }
          return http.Response('{}', 404);
        }),
      ),
    );
    await state.load(readPreferences: false);
    await tester.pumpWidget(NajmCustomerApp(state: state));
    await tester.pumpAndSettle();

    expect(state.locale.languageCode, 'en');
    expect(state.appName, 'Shine');
    expect(state.branding.primaryColor, const Color(0xFF12AB34));
    expect(find.text('Shine'), findsOneWidget); // the welcome shows the name next to the decorative logo
    await state.setLanguage('ar');
    expect(state.appName, 'لمعة');
  });
}
