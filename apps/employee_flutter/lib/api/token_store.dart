import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import 'models.dart';

/// Where the session survives app restarts.
abstract class TokenStore {
  Future<Session?> read();
  Future<void> write(Session session);
  Future<void> clear();
}

/// Keychain (iOS) / encrypted shared preferences (Android).
class SecureTokenStore implements TokenStore {
  static const _storage = FlutterSecureStorage();

  @override
  Future<Session?> read() async {
    final values = await _storage.readAll();
    final access = values['accessToken'];
    final refresh = values['refreshToken'];
    if (access == null || refresh == null) return null;
    return Session(accessToken: access, refreshToken: refresh, mobile: values['mobile'] ?? '');
  }

  @override
  Future<void> write(Session session) async {
    await _storage.write(key: 'accessToken', value: session.accessToken);
    await _storage.write(key: 'refreshToken', value: session.refreshToken);
    await _storage.write(key: 'mobile', value: session.mobile);
  }

  @override
  Future<void> clear() async {
    await _storage.delete(key: 'accessToken');
    await _storage.delete(key: 'refreshToken');
  }
}

class MemoryTokenStore implements TokenStore {
  Session? session;

  @override
  Future<Session?> read() async => session;

  @override
  Future<void> write(Session session) async => this.session = session;

  @override
  Future<void> clear() async => session = null;
}
