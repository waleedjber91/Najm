import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:material_ui/material_ui.dart';
import 'package:najm_employee/api/api_client.dart';
import 'package:najm_employee/api/models.dart';
import 'package:najm_employee/api/token_store.dart';
import 'package:najm_employee/app_state.dart';
import 'package:najm_employee/main.dart';

void main() {
  setUpAll(initializeDateFormatting);

  testWidgets('starts in Arabic, right to left, on the sign-in screen', (tester) async {
    final requests = <String>[];
    final state = AppState(
      ApiClient(
        baseUrl: 'http://api',
        tokens: MemoryTokenStore(),
        httpClient: MockClient((r) async {
          requests.add(r.url.path);
          return http.Response('{"expiresInSeconds":300,"resendAfterSeconds":60}', 202);
        }),
      ),
    );
    await state.load(readPreferences: false);
    await tester.pumpWidget(NajmEmployeeApp(state: state));
    await tester.pumpAndSettle();

    expect(find.text('تسجيل دخول الموظف'), findsOneWidget);
    expect(Directionality.of(tester.element(find.text('إرسال الرمز'))), TextDirection.rtl);

    await tester.enterText(find.byKey(const Key('mobile')), '0795550001');
    await tester.tap(find.text('إرسال الرمز'));
    await tester.pumpAndSettle();
    // Branding and the make logos are read at start-up.
    expect(requests, ['/api/v1/branding', '/api/v1/catalog/vehicle-makes', '/api/v1/auth/otp/request']);
    expect(find.byKey(const Key('code')), findsOneWidget);
  });

  testWidgets('signed-in employees see unread notifications and can mark them read', (tester) async {
    var unread = 1;
    final posts = <String>[];
    final tokens = MemoryTokenStore()..session = Session(accessToken: 'a', refreshToken: 'r', mobile: '0795550001');
    final state = AppState(
      ApiClient(
        baseUrl: 'http://api',
        tokens: tokens,
        httpClient: MockClient((r) async {
          final path = r.url.path;
          if (r.method == 'POST') {
            posts.add(path);
            unread = 0;
            return http.Response('', 204);
          }
          return switch (path) {
            '/api/v1/me/notifications' => http.Response(
              '{"items":[{"id":"n1","event":"job.assigned","title":"مهمة جديدة","body":"K7M2Q9XA","bookingId":null,'
              '"createdAt":"2026-12-04T09:00:00Z","readAt":${unread == 0 ? '"2026-12-04T09:01:00Z"' : 'null'}}],'
              '"total":1,"unread":$unread,"page":1,"pageSize":50}',
              200,
              headers: {'content-type': 'application/json; charset=utf-8'},
            ),
            '/api/v1/employee/me' => http.Response(
              '{"id":"e1","code":"W-1","fullName":"Ali","mobile":"+962795550001"}',
              200,
            ),
            _ => http.Response('[]', 200),
          };
        }),
      ),
    );
    await state.load(readPreferences: false);
    await tester.pumpWidget(NajmEmployeeApp(state: state));
    await tester.pumpAndSettle();

    // Unread count on the tab badge.
    expect(find.text('1'), findsOneWidget);
    await tester.tap(find.text('الإشعارات'));
    await tester.pumpAndSettle();
    expect(find.text('مهمة جديدة'), findsOneWidget);

    await tester.tap(find.byIcon(Icons.done_all));
    await tester.pumpAndSettle();
    expect(posts, ['/api/v1/me/notifications/read-all']);
    expect(find.text('1'), findsNothing);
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
    await tester.pumpWidget(NajmEmployeeApp(state: state));
    await tester.pumpAndSettle();

    expect(state.locale.languageCode, 'en');
    expect(state.appName, 'Shine');
    expect(state.branding.primaryColor, const Color(0xFF12AB34));
    expect(find.bySemanticsLabel('Shine'), findsOneWidget);
    await state.setLanguage('ar');
    expect(state.appName, 'لمعة');
  });
}
