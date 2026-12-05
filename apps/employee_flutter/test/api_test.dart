import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:najm_employee/api/api_client.dart';
import 'package:najm_employee/api/models.dart';
import 'package:najm_employee/api/token_store.dart';

Map<String, dynamic> auth(String access, String refresh) => {
      'accessToken': access,
      'accessTokenExpiresAt': '2026-12-04T10:00:00Z',
      'refreshToken': refresh,
      'refreshTokenExpiresAt': '2027-01-04T10:00:00Z',
      'user': {'id': 'u1', 'mobile': '+962795550001', 'role': 'Employee', 'isNewUser': false},
    };

http.Response json(Object body, [int status = 200]) =>
    http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});

void main() {
  test('reads make logos from the public catalog, without signing in', () async {
    final api = ApiClient(
      baseUrl: 'http://api',
      tokens: MemoryTokenStore(),
      httpClient: MockClient((r) async {
        expect(r.url.toString(), 'http://api/api/v1/catalog/vehicle-makes');
        expect(r.headers['Authorization'], isNull);
        return json([
          {'id': 'm1', 'name': 'Toyota', 'logoUrl': '/api/v1/catalog/logos/m1/a.png'},
          {'id': 'm2', 'name': 'Kia', 'logoUrl': null},
        ]);
      }),
    );
    expect(await api.makeLogos(), {'m1': '/api/v1/catalog/logos/m1/a.png'});
  });

  test('signs in as an employee and stores the session', () async {
    final store = MemoryTokenStore();
    late Map<String, dynamic> sent;
    final api = ApiClient(
      baseUrl: 'http://api',
      tokens: store,
      httpClient: MockClient((r) async {
        sent = jsonDecode(r.body) as Map<String, dynamic>;
        expect(r.url.toString(), 'http://api/api/v1/auth/otp/verify');
        return json(auth('a1', 'r1'));
      }),
    );
    await api.verifyOtp('0795550001', '123456');
    expect(sent['app'], 'Employee');
    expect(store.session!.refreshToken, 'r1');
  });

  test('refreshes the token once on 401 and retries the call', () async {
    final store = MemoryTokenStore()..session = Session(accessToken: 'old', refreshToken: 'r1', mobile: '');
    final calls = <String>[];
    final api = ApiClient(
      baseUrl: 'http://api',
      tokens: store,
      httpClient: MockClient((r) async {
        calls.add('${r.url.path} ${r.headers['Authorization'] ?? ''}');
        if (r.url.path.endsWith('/auth/refresh')) return json(auth('new', 'r2'));
        if (r.headers['Authorization'] == 'Bearer old') return http.Response('', 401);
        return json([]);
      }),
    );
    await api.restore();
    expect(await api.jobs('2026-12-04'), isEmpty);
    expect(calls, [
      '/api/v1/employee/bookings Bearer old',
      '/api/v1/auth/refresh ',
      '/api/v1/employee/bookings Bearer new',
    ]);
    expect(store.session!.refreshToken, 'r2');
  });

  test('signs out when the refresh token is rejected', () async {
    final store = MemoryTokenStore()..session = Session(accessToken: 'old', refreshToken: 'bad', mobile: '');
    var signedOut = false;
    final api = ApiClient(
      baseUrl: 'http://api',
      tokens: store,
      onSignedOut: () => signedOut = true,
      httpClient: MockClient((r) async => r.url.path.endsWith('/auth/refresh')
          ? json({'title': 'Invalid', 'code': 'identity.refresh_token_invalid'}, 401)
          : http.Response('', 401)),
    );
    await api.restore();
    await expectLater(api.me(), throwsA(isA<ApiException>().having((e) => e.status, 'status', 401)));
    expect(signedOut, isTrue);
    expect(store.session, isNull);
  });

  test('turns problem details into a translated error with its code', () async {
    final api = ApiClient(
      baseUrl: 'http://api',
      tokens: MemoryTokenStore()..session = Session(accessToken: 'a', refreshToken: 'r', mobile: ''),
      httpClient: MockClient((r) async {
        expect(r.headers['Accept-Language'], 'ar');
        expect(jsonDecode(r.body), {'latitude': 31.9, 'longitude': 35.8, 'accuracyMeters': 8.0});
        return json({'title': 'أنت بعيد عن موقع العميل', 'code': 'bookings.too_far', 'status': 400}, 400);
      }),
    );
    await api.restore();
    await expectLater(
      api.arrive('b1', const GpsFix(31.9, 35.8, 8)),
      throwsA(isA<ApiException>().having((e) => e.code, 'code', 'bookings.too_far')),
    );
  });

  test('sends the idempotency key with cash and reads the receipt', () async {
    final api = ApiClient(
      baseUrl: 'http://api',
      tokens: MemoryTokenStore()..session = Session(accessToken: 'a', refreshToken: 'r', mobile: ''),
      httpClient: MockClient((r) async {
        expect(r.headers['Idempotency-Key'], 'key-1');
        expect(jsonDecode(r.body), {'amount': 7.5});
        return json({
          'payment': {'id': 'p1'},
          'receipt': {
            'receiptNumber': 'R261204-ABCDE',
            'bookingReference': 'NMWBMJPZ',
            'amount': 7.5,
            'currency': 'JOD',
            'method': 'Cash',
            'paidAt': '2026-12-04T13:05:00+00:00',
            'lines': [
              {'name': 'Express Wash', 'price': 7.5},
            ],
            'collectedBy': 'Waleed Washer',
            'voided': false,
          },
        }, 201);
      }),
    );
    await api.restore();
    final receipt = await api.recordCash('b1', 7.5, 'key-1');
    expect(receipt.receiptNumber, 'R261204-ABCDE');
    expect(receipt.lines.single.name, 'Express Wash');
  });

  test('uploads a photo as multipart with its GPS fix', () async {
    final api = ApiClient(
      baseUrl: 'http://api',
      tokens: MemoryTokenStore()..session = Session(accessToken: 'a', refreshToken: 'r', mobile: ''),
      httpClient: MockClient((r) async {
        expect(r.headers['content-type'], startsWith('multipart/form-data'));
        final body = utf8.decode(r.bodyBytes, allowMalformed: true);
        expect(body, contains('name="kind"\r\n\r\nBefore'));
        expect(body, contains('name="accuracyMeters"\r\n\r\n6.0'));
        expect(body, contains('name="file"; filename="photo.jpg"'));
        return json({}, 201);
      }),
    );
    await api.restore();
    await api.uploadPhoto('b1', PhotoKind.before, [0xFF, 0xD8, 0xFF], DateTime.utc(2026, 12, 4), const GpsFix(31.9, 35.8, 6));
  });
}
