import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

http.Response json(Object? body, [int status = 200]) =>
    http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json; charset=utf-8'});

http.Response problem(int status, String code, String title) =>
    json({'status': status, 'code': code, 'title': title}, status);

Map<String, dynamic> auth(String access, String refresh, {bool isNewUser = false}) => {
  'accessToken': access,
  'accessTokenExpiresAt': '2026-12-04T10:00:00Z',
  'refreshToken': refresh,
  'refreshTokenExpiresAt': '2027-01-04T10:00:00Z',
  'user': {'id': 'u1', 'mobile': '+962795550001', 'role': 'Customer', 'isNewUser': isNewUser},
};

Map<String, dynamic> bookingJson({
  String id = 'b1',
  String status = 'Confirmed',
  String startsAt = '2026-12-05T10:00:00+03:00',
  double discount = 0,
  String? couponCode,
  String? completedAt,
  bool canChange = true,
}) => {
  'id': id,
  'reference': 'K7M2Q9XA',
  'groupId': 'g1',
  'status': status,
  'paymentStatus': 'Unpaid',
  'startsAt': startsAt,
  'endsAt': '2026-12-05T10:45:00+03:00',
  'durationMinutes': 45,
  'totalPrice': 8.5 - discount,
  'subtotal': 8.5,
  'discount': discount,
  'couponCode': couponCode,
  'vehicle': {
    'id': 'v1',
    'plateNumber': '12-34567',
    'year': 2021,
    'category': 'Sedan',
    'make': 'Toyota',
    'makeId': 'toyota',
    'model': 'Corolla',
    'color': 'White',
  },
  'location': {
    'latitude': 31.95,
    'longitude': 35.875,
    'serviceAreaId': 'a1',
    'serviceArea': 'Abdoun',
    'addressId': 'ad1',
    'label': 'Home',
    'street': null,
    'buildingNumber': null,
    'floor': null,
    'apartment': null,
    'landmark': null,
    'accessInstructions': null,
    'gateCode': null,
    'parkingDetails': null,
    'notes': null,
  },
  'lines': [
    {'kind': 'Package', 'itemId': 'p1', 'name': 'Express Wash', 'price': 7.5, 'durationMinutes': 40},
    {'kind': 'Extra', 'itemId': 'e1', 'name': 'Air freshener', 'price': 1.0, 'durationMinutes': 5},
  ],
  'notes': null,
  'canChange': canChange,
  'changeDeadline': '2026-12-05T08:00:00+03:00',
  'createdAt': '2026-12-04T09:00:00Z',
  'cancelledAt': null,
  'onTheWayAt': null,
  'arrivedAt': null,
  'serviceStartedAt': null,
  'completedAt': completedAt,
};

final vehicleJson = {
  'id': 'v1',
  'vehicleCategory': {'id': 'sedan', 'name': 'Sedan'},
  'make': {'id': 'toyota', 'name': 'Toyota'},
  'model': {'id': 'corolla', 'name': 'Corolla'},
  'color': {'id': 'white', 'name': 'White'},
  'year': 2021,
  'plateNumber': '12-34567',
  'isDefault': true,
};

final addressJson = {
  'id': 'ad1',
  'label': 'Home',
  'latitude': 31.95,
  'longitude': 35.875,
  'street': 'Abdoun Circle',
  'buildingNumber': '7',
  'floor': null,
  'apartment': null,
  'landmark': null,
  'accessInstructions': null,
  'gateCode': null,
  'parkingDetails': null,
  'isDefault': true,
};

final packageJson = {
  'id': 'p1',
  'categoryId': 'c1',
  'name': 'Express Wash',
  'description': 'Outside wash',
  'imageUrl': null,
  'features': ['Foam wash'],
  'prices': [
    {'vehicleCategoryId': 'sedan', 'vehicleCategoryName': 'Sedan', 'price': 7.5, 'durationMinutes': 40},
    {'vehicleCategoryId': 'suv', 'vehicleCategoryName': 'SUV', 'price': 9.0, 'durationMinutes': 50},
  ],
};

/// A minimal customer API: records every request and answers the screens' calls.
class FakeServer {
  final requests = <http.Request>[];
  final bookings = <Map<String, dynamic>>[];
  String? rejectCoupon;

  /// What the sign-in answers: a brand-new account goes through the profile setup.
  bool newUser = false;

  List<String> get paths => [for (final r in requests) '${r.method} ${r.url.path}'];

  MockClient get client => MockClient((r) async {
    requests.add(r);
    final path = r.url.path.replaceFirst('/api/v1', '');
    final body = r.body.isEmpty ? null : jsonDecode(r.body);
    switch ((r.method, path)) {
      case ('GET', '/me'):
        return json({
          'id': 'u1',
          'mobile': '+962795550001',
          'fullName': 'Rana',
          'email': null,
          'preferredLanguage': 'ar',
        });
      case ('PATCH', '/me'):
        return json({
          'id': 'u1',
          'mobile': '+962795550001',
          'fullName': (body as Map)['fullName'] ?? 'Rana',
          'email': null,
          'preferredLanguage': 'ar',
        });
      case ('POST', '/auth/otp/request'):
        return json({'expiresInSeconds': 300, 'resendAfterSeconds': 60}, 202);
      case ('POST', '/auth/otp/verify'):
        return json(auth('a', 'r', isNewUser: newUser));
      case ('POST', '/auth/logout'):
        return http.Response('', 204);
      case ('GET', '/catalog/vehicle-makes'):
        return json([
          {'id': 'toyota', 'name': 'Toyota', 'logoUrl': '/api/v1/catalog/logos/toyota/logo.png'},
          {'id': 'kia', 'name': 'Kia', 'logoUrl': null},
        ]);
      case ('GET', '/catalog/vehicle-categories'):
        return json([
          {'id': 'sedan', 'name': 'Sedan'},
          {'id': 'suv', 'name': 'SUV'},
        ]);
      case ('GET', '/catalog/packages'):
        return json([packageJson]);
      case ('GET', '/catalog/extras'):
        return json([
          {
            'id': 'e1',
            'name': 'Air freshener',
            'description': null,
            'prices': [
              {'vehicleCategoryId': 'sedan', 'vehicleCategoryName': 'Sedan', 'price': 1.0, 'durationMinutes': 5},
            ],
          },
        ]);
      case ('GET', '/me/vehicles'):
        return json([vehicleJson]);
      case ('GET', '/me/addresses'):
        return json([addressJson]);
      case ('GET', '/coverage/check'):
        return json({
          'isCovered': true,
          'serviceArea': {'id': 'a1', 'name': 'Abdoun'},
        });
      case ('GET', '/availability'):
        return json({
          'date': r.url.queryParameters['date'],
          'timeZone': 'Asia/Amman',
          'serviceAreaId': 'a1',
          'durationMinutes': 45,
          'totalPrice': 8.5,
          'slots': [
            {
              'startsAt': '${r.url.queryParameters['date']}T10:00:00+03:00',
              'endsAt': '${r.url.queryParameters['date']}T10:45:00+03:00',
            },
            {
              'startsAt': '${r.url.queryParameters['date']}T11:00:00+03:00',
              'endsAt': '${r.url.queryParameters['date']}T11:45:00+03:00',
            },
          ],
        });
      case ('POST', '/bookings/quote'):
        final code = (body as Map)['couponCode'] as String?;
        if (code != null && code == rejectCoupon) {
          return problem(400, 'promotions.coupon_invalid', 'رمز الخصم غير صالح.');
        }
        final discount = code == null ? 0.0 : 0.85;
        return json({'items': [], 'subtotal': 8.5, 'discount': discount, 'total': 8.5 - discount, 'couponCode': code});
      case ('POST', '/bookings'):
        final created = bookingJson(couponCode: (body as Map)['couponCode'] as String?);
        bookings.add(created);
        return json({
          'groupId': 'g1',
          'bookings': [created],
        }, 201);
      case ('GET', '/me/bookings'):
        return json(r.url.queryParameters['scope'] == 'past' ? [] : bookings);
      case ('GET', '/me/bookings/b1'):
        return json(bookings.isEmpty ? bookingJson() : bookings.first);
      case ('GET', '/me/notifications'):
        return json({'items': [], 'total': 0, 'unread': 0, 'page': 1, 'pageSize': 50});
    }
    return problem(404, 'not_found', 'Not found: ${r.method} $path');
  });
}
