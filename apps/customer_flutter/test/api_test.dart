import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:najm_customer/api/api_client.dart';
import 'package:najm_customer/api/models.dart';
import 'package:najm_customer/api/token_store.dart';

import 'fake_server.dart';

ApiClient client(MockClient http, {Session? session}) =>
    ApiClient(baseUrl: 'http://api', tokens: MemoryTokenStore()..session = session, httpClient: http);

void main() {
  test('signs in as a customer and reports new accounts', () async {
    late Map<String, dynamic> sent;
    final store = MemoryTokenStore();
    final api = ApiClient(
      baseUrl: 'http://api',
      tokens: store,
      httpClient: MockClient((r) async {
        sent = jsonDecode(r.body) as Map<String, dynamic>;
        return json(auth('a1', 'r1', isNewUser: true));
      }),
    );
    expect(await api.verifyOtp('0795550001', '123456'), isTrue);
    expect(sent['app'], 'Customer');
    expect(store.session!.refreshToken, 'r1');
  });

  test('refreshes the token once on 401 and retries', () async {
    final calls = <String>[];
    final api = client(
      MockClient((r) async {
        calls.add('${r.url.path} ${r.headers['Authorization'] ?? ''}');
        if (r.url.path.endsWith('/auth/refresh')) return json(auth('new', 'r2'));
        if (r.headers['Authorization'] == 'Bearer old') return http.Response('', 401);
        return json([]);
      }),
      session: Session(accessToken: 'old', refreshToken: 'r1', mobile: ''),
    );
    await api.restore();
    expect(await api.vehicles(), isEmpty);
    expect(calls, ['/api/v1/me/vehicles Bearer old', '/api/v1/auth/refresh ', '/api/v1/me/vehicles Bearer new']);
  });

  test('availability repeats extraIds and needs no sign-in', () async {
    late Uri uri;
    late Map<String, String> headers;
    final api = client(
      MockClient((r) async {
        uri = r.url;
        headers = r.headers;
        return json({'durationMinutes': 50, 'totalPrice': 9.5, 'slots': []});
      }),
    );
    final result = await api.availability(
      date: '2026-12-05',
      latitude: 31.95,
      longitude: 35.875,
      vehicleCategoryId: 'sedan',
      packageId: 'p1',
      extraIds: ['e1', 'e2'],
    );
    expect(result.totalPrice, 9.5);
    expect(uri.path, '/api/v1/availability');
    expect(uri.queryParametersAll['extraIds'], ['e1', 'e2']);
    expect(uri.queryParameters['date'], '2026-12-05');
    expect(headers.containsKey('Authorization'), isFalse);
  });

  test('booking sends the location, items, coupon and idempotency key', () async {
    late http.Request request;
    final api = client(
      MockClient((r) async {
        request = r;
        return json({
          'groupId': 'g1',
          'bookings': [bookingJson(discount: 0.85, couponCode: 'TEN')],
        }, 201);
      }),
      session: Session(accessToken: 'a', refreshToken: 'r', mobile: ''),
    );
    await api.restore();
    final vehicle = Vehicle.fromJson(vehicleJson);
    final package = ServicePackage.fromJson(packageJson);
    final bookings = await api.book(
      location: BookingLocation.pin(31.95, 35.875),
      items: [
        BookingItem(
          vehicle: vehicle,
          package: package,
          extras: const [],
          slot: Slot(DateTime.parse('2026-12-05T10:00:00+03:00'), DateTime.parse('2026-12-05T10:45:00+03:00')),
        ),
      ],
      couponCode: 'TEN',
      idempotencyKey: 'key-1',
    );
    final body = jsonDecode(request.body) as Map<String, dynamic>;
    expect(request.headers['Idempotency-Key'], 'key-1');
    expect(body['location'], {'latitude': 31.95, 'longitude': 35.875});
    expect(body['couponCode'], 'TEN');
    expect((body['items'] as List).single, {
      'vehicleId': 'v1',
      'packageId': 'p1',
      'extraIds': [],
      'startsAt': '2026-12-05T07:00:00.000Z',
    });
    expect(bookings.single.discount, 0.85);
  });

  test('missing receipt and rating come back as null; other errors are thrown', () async {
    final api = client(
      MockClient(
        (r) async => r.url.path.endsWith('/receipt')
            ? problem(404, 'payments.receipt_not_found', 'No receipt')
            : r.url.path.endsWith('/rating')
            ? problem(404, 'bookings.rating_not_found', 'Not rated')
            : problem(404, 'bookings.not_found', 'Not found'),
      ),
      session: Session(accessToken: 'a', refreshToken: 'r', mobile: ''),
    );
    await api.restore();
    expect(await api.receipt('b1'), isNull);
    expect(await api.rating('b1'), isNull);
    await expectLater(
      api.booking('b1'),
      throwsA(isA<ApiException>().having((e) => e.code, 'code', 'bookings.not_found')),
    );
  });
}
