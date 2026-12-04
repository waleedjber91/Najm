import 'dart:io' show Platform;

/// Build-time settings. Override with `--dart-define`, for example
/// `flutter run --dart-define=API_BASE_URL=https://api.najm.app`.
class AppConfig {
  AppConfig._();

  static const String _apiBaseUrl = String.fromEnvironment('API_BASE_URL');

  /// Server origin without `/api/v1`. In debug builds without a setting, the
  /// local API is used (the Android emulator reaches the host as 10.0.2.2).
  static String get apiBaseUrl {
    if (_apiBaseUrl.isNotEmpty) return _apiBaseUrl;
    return Platform.isAndroid ? 'http://10.0.2.2:5191' : 'http://localhost:5191';
  }

  /// Business time zone offset (Asia/Amman is UTC+3 all year).
  static const Duration businessOffset = Duration(hours: 3);

  static const String currency = 'JOD';

  /// Shown on the Account tab. Keep in step with `version:` in pubspec.yaml.
  static const String version = '0.1.0';
}
