import 'dart:async';
import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:uuid/uuid.dart';

import 'branding.dart';
import 'models.dart';
import 'token_store.dart';

/// An API error. [title] is already in the requested language; [code] is the stable machine code.
class ApiException implements Exception {
  ApiException(this.status, this.code, this.title);

  final int status;
  final String? code;
  final String title;

  bool get isUnauthorized => status == 401;

  @override
  String toString() => 'ApiException($status, $code, $title)';
}

/// Raised when the device cannot reach the server.
class OfflineException implements Exception {
  @override
  String toString() => 'OfflineException';
}

/// HTTP client for `/api/v1` (customer app) with bearer auth and one automatic token refresh on 401.
class ApiClient {
  ApiClient({required this.baseUrl, required this.tokens, http.Client? httpClient, this.onSignedOut})
    : _http = httpClient ?? http.Client();

  final String baseUrl;
  final TokenStore tokens;
  final http.Client _http;

  /// Called when the refresh token is rejected; the app returns to sign-in.
  void Function()? onSignedOut;

  /// `ar` or `en`; sent as `Accept-Language` so errors come back translated.
  String language = 'ar';

  Session? _session;
  Future<bool>? _refreshing;

  Session? get session => _session;

  Future<void> restore() async => _session = await tokens.read();

  Uri _uri(String path, [Map<String, String?>? query]) {
    final params = {
      for (final e in (query ?? const {}).entries)
        if (e.value != null) e.key: e.value!,
    };
    return Uri.parse('$baseUrl/api/v1$path').replace(queryParameters: params.isEmpty ? null : params);
  }

  /// Absolute URL of a server path such as a signed photo URL.
  String absolute(String path) => '$baseUrl$path';

  // ---- auth ----

  Future<void> requestOtp(String mobile) =>
      _send('POST', '/auth/otp/request', body: {'mobile': mobile, 'app': 'Customer'}, auth: false);

  /// Signs in; returns true for a brand-new account (show the profile setup).
  Future<bool> verifyOtp(String mobile, String code) async {
    final json = await _send(
      'POST',
      '/auth/otp/verify',
      body: {'mobile': mobile, 'code': code, 'app': 'Customer'},
      auth: false,
    ) as Map<String, dynamic>;
    _session = Session.fromAuth(json);
    await tokens.write(_session!);
    return (json['user'] as Map<String, dynamic>)['isNewUser'] as bool? ?? false;
  }

  Future<void> signOut() async {
    final current = _session;
    _session = null;
    await tokens.clear();
    if (current != null) {
      try {
        await _send('POST', '/auth/logout', body: {'refreshToken': current.refreshToken}, auth: false);
      } catch (_) {
        // Signing out locally is enough; the refresh token expires on its own.
      }
    }
  }

  Future<bool> _refresh() {
    return _refreshing ??= () async {
      final current = _session;
      try {
        if (current == null) return false;
        final json = await _send(
          'POST',
          '/auth/refresh',
          body: {'refreshToken': current.refreshToken},
          auth: false,
        ) as Map<String, dynamic>;
        _session = Session.fromAuth(json);
        await tokens.write(_session!);
        return true;
      } on ApiException {
        _session = null;
        await tokens.clear();
        onSignedOut?.call();
        return false;
      } finally {
        _refreshing = null;
      }
    }();
  }

  // ---- profile ----

  Future<Profile> me() async => Profile.fromJson(await _send('GET', '/me') as Map<String, dynamic>);

  Future<Profile> updateMe({String? fullName, String? email, String? preferredLanguage}) async => Profile.fromJson(
    await _send('PATCH', '/me', body: {'fullName': ?fullName, 'email': ?email, 'preferredLanguage': ?preferredLanguage})
        as Map<String, dynamic>,
  );

  // ---- catalog (public) ----

  Future<List<ServicePackage>> packages({String? vehicleCategoryId}) async =>
      _items(await _send('GET', '/catalog/packages', query: {'vehicleCategoryId': vehicleCategoryId}, auth: false))
          .map(ServicePackage.fromJson)
          .toList();

  Future<List<Extra>> extras({String? vehicleCategoryId}) async =>
      _items(await _send('GET', '/catalog/extras', query: {'vehicleCategoryId': vehicleCategoryId}, auth: false))
          .map(Extra.fromJson)
          .toList();

  Future<List<Named>> vehicleCategories() => _lookup('/catalog/vehicle-categories');

  Future<List<Named>> makes() => _lookup('/catalog/vehicle-makes');

  Future<List<Named>> models(String makeId) => _lookup('/catalog/vehicle-makes/$makeId/models');

  Future<List<Named>> colors() => _lookup('/catalog/vehicle-colors');

  Future<List<Named>> _lookup(String path) async =>
      _items(await _send('GET', path, auth: false)).map(Named.fromJson).toList();

  Future<Coverage> coverage(double latitude, double longitude) async => Coverage.fromJson(
    await _send('GET', '/coverage/check', query: {'latitude': '$latitude', 'longitude': '$longitude'}, auth: false)
        as Map<String, dynamic>,
  );

  Future<ContactInfo> contact() async =>
      ContactInfo.fromJson(await _send('GET', '/contact', auth: false) as Map<String, dynamic>);

  // ---- my vehicles and addresses ----

  Future<List<Vehicle>> vehicles() async => _items(await _send('GET', '/me/vehicles')).map(Vehicle.fromJson).toList();

  Future<Vehicle> saveVehicle(String? id, Map<String, Object?> body) async => Vehicle.fromJson(
    await _send(id == null ? 'POST' : 'PUT', id == null ? '/me/vehicles' : '/me/vehicles/$id', body: body)
        as Map<String, dynamic>,
  );

  Future<void> deleteVehicle(String id) => _send('DELETE', '/me/vehicles/$id');

  Future<void> setDefaultVehicle(String id) => _send('POST', '/me/vehicles/$id/default');

  Future<List<Address>> addresses() async => _items(await _send('GET', '/me/addresses')).map(Address.fromJson).toList();

  Future<Address> saveAddress(String? id, Map<String, Object?> body) async => Address.fromJson(
    await _send(id == null ? 'POST' : 'PUT', id == null ? '/me/addresses' : '/me/addresses/$id', body: body)
        as Map<String, dynamic>,
  );

  Future<void> deleteAddress(String id) => _send('DELETE', '/me/addresses/$id');

  Future<void> setDefaultAddress(String id) => _send('POST', '/me/addresses/$id/default');

  // ---- booking ----

  /// Start times for one vehicle's service at a location on a day (`yyyy-MM-dd`, Amman).
  Future<Availability> availability({
    required String date,
    required double latitude,
    required double longitude,
    required String vehicleCategoryId,
    required String packageId,
    List<String> extraIds = const [],
  }) async {
    final uri = _uri('/availability', {
      'date': date,
      'latitude': '$latitude',
      'longitude': '$longitude',
      'vehicleCategoryId': vehicleCategoryId,
      'packageId': packageId,
    });
    // extraIds repeats, which a plain map cannot express.
    final full = extraIds.isEmpty
        ? uri
        : uri.replace(query: [uri.query, for (final id in extraIds) 'extraIds=$id'].join('&'));
    final response = await _guard(() => _http.get(full, headers: _headers(auth: false)));
    return Availability.fromJson(jsonDecode(utf8.decode(response.bodyBytes)) as Map<String, dynamic>);
  }

  Future<Quote> quote(List<BookingItem> items, String? couponCode) async => Quote.fromJson(
    await _send(
      'POST',
      '/bookings/quote',
      body: {
        'items': [for (final i in items) i.toQuoteJson()],
        'couponCode': couponCode,
      },
    ) as Map<String, dynamic>,
  );

  /// Books every item or nothing. Reuse [idempotencyKey] when retrying the same checkout.
  Future<List<Booking>> book({
    required BookingLocation location,
    required List<BookingItem> items,
    String? notes,
    String? couponCode,
    required String idempotencyKey,
  }) async {
    final json = await _send(
      'POST',
      '/bookings',
      body: {
        'location': location.toJson(),
        'items': [for (final i in items) i.toJson()],
        'notes': notes,
        'couponCode': couponCode,
      },
      headers: {'Idempotency-Key': idempotencyKey},
    ) as Map<String, dynamic>;
    return _items(json['bookings']).map(Booking.fromJson).toList();
  }

  Future<List<Booking>> bookings({bool past = false}) async =>
      _items(await _send('GET', '/me/bookings', query: {'scope': past ? 'past' : 'upcoming'}))
          .map(Booking.fromJson)
          .toList();

  Future<Booking> booking(String id) async =>
      Booking.fromJson(await _send('GET', '/me/bookings/$id') as Map<String, dynamic>);

  Future<Booking> cancel(String id, String? reason) async => Booking.fromJson(
    await _send('POST', '/me/bookings/$id/cancel', body: {'reason': reason}) as Map<String, dynamic>,
  );

  Future<Booking> reschedule(String id, DateTime startsAt) async => Booking.fromJson(
    await _send('POST', '/me/bookings/$id/reschedule', body: {'startsAt': startsAt.toUtc().toIso8601String()})
        as Map<String, dynamic>,
  );

  Future<List<Photo>> photos(String id) async =>
      _items(await _send('GET', '/me/bookings/$id/photos')).map(Photo.fromJson).toList();

  /// The receipt, or null until the booking is paid.
  Future<Receipt?> receipt(String id) async {
    try {
      return Receipt.fromJson(await _send('GET', '/me/bookings/$id/receipt') as Map<String, dynamic>);
    } on ApiException catch (e) {
      if (e.status == 404) return null;
      rethrow;
    }
  }

  /// The customer's rating, or null if not rated yet.
  Future<Rating?> rating(String id) async {
    try {
      return Rating.fromJson(await _send('GET', '/me/bookings/$id/rating') as Map<String, dynamic>);
    } on ApiException catch (e) {
      if (e.code == 'bookings.rating_not_found') return null;
      rethrow;
    }
  }

  Future<Rating> rate(String id, int score, String? comment) async => Rating.fromJson(
    await _send('POST', '/me/bookings/$id/rating', body: {'score': score, 'comment': comment}) as Map<String, dynamic>,
  );

  // ---- notifications ----

  Future<NotificationPage> notifications() async => NotificationPage.fromJson(
    await _send('GET', '/me/notifications', query: {'pageSize': '50'}) as Map<String, dynamic>,
  );

  Future<void> markNotificationRead(String id) => _send('POST', '/me/notifications/$id/read');

  Future<void> markAllNotificationsRead() => _send('POST', '/me/notifications/read-all');

  static String newIdempotencyKey() => const Uuid().v4();

  static List<Map<String, dynamic>> _items(Object? json) => (json as List).cast<Map<String, dynamic>>();

  // ---- plumbing ----

  Map<String, String> _headers({bool json = true, bool auth = true}) => {
    'Accept': 'application/json',
    'Accept-Language': language,
    if (json) 'Content-Type': 'application/json',
    if (auth && _session != null) 'Authorization': 'Bearer ${_session!.accessToken}',
  };

  /// Public branding (no sign-in needed).
  Future<Branding> branding() async =>
      Branding.fromJson(await _send('GET', '/branding', auth: false) as Map<String, dynamic>);

  Future<Object?> _send(
    String method,
    String path, {
    Object? body,
    Map<String, String?>? query,
    Map<String, String>? headers,
    bool auth = true,
  }) async {
    Future<http.Response> call() {
      final request = http.Request(method, _uri(path, query))..headers.addAll(_headers(auth: auth));
      if (headers != null) request.headers.addAll(headers);
      if (body != null) request.body = jsonEncode(body);
      return _http.send(request).then(http.Response.fromStream);
    }

    final response = auth ? await _authorized(call) : await _guard(call);
    return response.body.isEmpty ? null : jsonDecode(utf8.decode(response.bodyBytes));
  }

  Future<http.Response> _authorized(Future<http.Response> Function() call) async {
    var response = await _guard(call, throwOnError: false);
    if (response.statusCode == 401 && _session != null && await _refresh()) {
      response = await _guard(call, throwOnError: false);
    }
    _throwIfError(response);
    return response;
  }

  Future<http.Response> _guard(Future<http.Response> Function() call, {bool throwOnError = true}) async {
    final http.Response response;
    try {
      response = await call().timeout(const Duration(seconds: 60));
    } on TimeoutException {
      throw OfflineException();
    } on http.ClientException {
      throw OfflineException();
    }
    if (throwOnError) _throwIfError(response);
    return response;
  }

  void _throwIfError(http.Response response) {
    if (response.statusCode < 400) return;
    String? code;
    var title = 'Error ${response.statusCode}';
    try {
      final json = jsonDecode(utf8.decode(response.bodyBytes)) as Map<String, dynamic>;
      code = json['code'] as String?;
      title = (json['title'] as String?) ?? title;
    } catch (_) {
      // Not ProblemDetails.
    }
    throw ApiException(response.statusCode, code, title);
  }
}
