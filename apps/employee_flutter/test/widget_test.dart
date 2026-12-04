import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:material_ui/material_ui.dart';
import 'package:najm_employee/api/api_client.dart';
import 'package:najm_employee/api/token_store.dart';
import 'package:najm_employee/app_state.dart';
import 'package:najm_employee/main.dart';

void main() {
  setUpAll(initializeDateFormatting);

  testWidgets('starts in Arabic, right to left, on the sign-in screen', (tester) async {
    final requests = <String>[];
    final state = AppState(ApiClient(
      baseUrl: 'http://api',
      tokens: MemoryTokenStore(),
      httpClient: MockClient((r) async {
        requests.add(r.url.path);
        return http.Response('{"expiresInSeconds":300,"resendAfterSeconds":60}', 202);
      }),
    ));
    await state.load(readPreferences: false);
    await tester.pumpWidget(NajmEmployeeApp(state: state));
    await tester.pumpAndSettle();

    expect(find.text('تسجيل دخول الموظف'), findsOneWidget);
    expect(Directionality.of(tester.element(find.text('إرسال الرمز'))), TextDirection.rtl);

    await tester.enterText(find.byKey(const Key('mobile')), '0795550001');
    await tester.tap(find.text('إرسال الرمز'));
    await tester.pumpAndSettle();
    expect(requests, ['/api/v1/auth/otp/request']);
    expect(find.byKey(const Key('code')), findsOneWidget);
  });
}
