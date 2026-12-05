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

/// HTTP client for `/api/v1` with bearer auth and one automatic token refresh on 401.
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
      _send('POST', '/auth/otp/request', body: {'mobile': mobile, 'app': 'Employee'}, auth: false);

  Future<void> verifyOtp(String mobile, String code) async {
    final json = await _send(
      'POST',
      '/auth/otp/verify',
      body: {'mobile': mobile, 'code': code, 'app': 'Employee'},
      auth: false,
    ) as Map<String, dynamic>;
    _session = Session.fromAuth(json);
    await tokens.write(_session!);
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

  // ---- employee ----

  Future<EmployeeProfile> me() async =>
      EmployeeProfile.fromJson(await _send('GET', '/employee/me') as Map<String, dynamic>);

  Future<List<Shift>> shifts() async =>
      (await _send('GET', '/employee/shifts') as List).cast<Map<String, dynamic>>().map(Shift.fromJson).toList();

  Future<List<JobSummary>> jobs(String date) async =>
      (await _send('GET', '/employee/bookings', query: {'date': date}) as List)
          .cast<Map<String, dynamic>>()
          .map(JobSummary.fromJson)
          .toList();

  Future<Job> job(String id) async => _job(await _send('GET', '/employee/bookings/$id'));

  // ---- notifications ----

  Future<NotificationPage> notifications({int page = 1, int pageSize = 50}) async => NotificationPage.fromJson(
    await _send('GET', '/me/notifications', query: {'page': '$page', 'pageSize': '$pageSize'}) as Map<String, dynamic>,
  );

  Future<void> markNotificationRead(String id) => _send('POST', '/me/notifications/$id/read');

  Future<void> markAllNotificationsRead() => _send('POST', '/me/notifications/read-all');

  Future<Job> setOff(String id) async => _job(await _send('POST', '/employee/bookings/$id/on-the-way'));

  Future<Job> arrive(String id, GpsFix fix) async =>
      _job(await _send('POST', '/employee/bookings/$id/arrive', body: fix.toJson()));

  Future<Job> startService(String id) async => _job(await _send('POST', '/employee/bookings/$id/start'));

  Future<Job> complete(String id) async => _job(await _send('POST', '/employee/bookings/$id/complete'));

  Future<Job> customerUnavailable(String id, String reason) async =>
      _job(await _send('POST', '/employee/bookings/$id/customer-unavailable', body: {'reason': reason}));

  Future<void> uploadPhoto(String id, PhotoKind kind, List<int> bytes, DateTime capturedAt, GpsFix? fix) async {
    final fields = {
      'kind': kind.wire,
      'capturedAt': capturedAt.toUtc().toIso8601String(),
      if (fix != null) ...{
        'latitude': fix.latitude.toString(),
        'longitude': fix.longitude.toString(),
        'accuracyMeters': fix.accuracyMeters.toString(),
      },
    };
    // A multipart request can be sent once, so build a new one for the retry after a token refresh.
    await _authorized(() async {
      final request = http.MultipartRequest('POST', _uri('/employee/bookings/$id/photos'))
        ..headers.addAll(_headers(json: false))
        ..fields.addAll(fields)
        ..files.add(http.MultipartFile.fromBytes('file', bytes, filename: 'photo.jpg'));
      return http.Response.fromStream(await _http.send(request));
    });
  }

  Future<void> deletePhoto(String id, String photoId) => _send('DELETE', '/employee/bookings/$id/photos/$photoId');

  /// Records cash received. Reuse the same [idempotencyKey] when retrying after a network error,
  /// so the payment is never recorded twice.
  Future<Receipt> recordCash(String id, double amount, String idempotencyKey) async {
    final json = await _send(
      'POST',
      '/employee/bookings/$id/cash-payment',
      body: {'amount': amount},
      headers: {'Idempotency-Key': idempotencyKey},
    ) as Map<String, dynamic>;
    return Receipt.fromJson(json['receipt'] as Map<String, dynamic>);
  }

  static String newIdempotencyKey() => const Uuid().v4();

  // ---- plumbing ----

  Job _job(Object? json) => Job.fromJson(json as Map<String, dynamic>);

  Map<String, String> _headers({bool json = true, bool auth = true}) => {
    'Accept': 'application/json',
    'Accept-Language': language,
    if (json) 'Content-Type': 'application/json',
    if (auth && _session != null) 'Authorization': 'Bearer ${_session!.accessToken}',
  };

  /// Vehicle makes with their logo paths (public catalog), as `id → logo path`; makes without a logo are left out.
  Future<Map<String, String>> makeLogos() async => {
    for (final m in (await _send('GET', '/catalog/vehicle-makes', auth: false) as List).cast<Map<String, dynamic>>())
      if (m['logoUrl'] case final String logo) m['id'] as String: logo,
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
