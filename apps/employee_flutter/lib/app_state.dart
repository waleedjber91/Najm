import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:material_ui/material_ui.dart';

import 'api/api_client.dart';
import 'api/branding.dart';

/// Signed-in state and language, shared by the whole app.
class AppState extends ChangeNotifier {
  AppState(this.api) {
    api.onSignedOut = () {
      _signedIn = false;
      notifyListeners();
    };
  }

  final ApiClient api;
  static const _prefs = FlutterSecureStorage();

  bool _ready = false;
  bool _signedIn = false;
  Locale _locale = const Locale('ar');

  bool get ready => _ready;
  bool get signedIn => _signedIn;
  Locale get locale => _locale;

  Branding _branding = Branding.defaults;
  bool _languageChosen = false;

  /// Name, colour and logo from the server; the defaults until it answers.
  Branding get branding => _branding;

  String get appName => _branding.name(_locale.languageCode);

  /// Off in tests, where the device storage plugin is not available.
  bool _persist = true;

  Future<void> load({bool readPreferences = true}) async {
    _persist = readPreferences;
    if (readPreferences) {
      final language = await _prefs.read(key: 'language');
      if (language == 'en') _locale = const Locale('en');
      _languageChosen = language != null;
    }
    api.language = _locale.languageCode;
    await api.restore();
    _signedIn = api.session != null;
    _ready = true;
    notifyListeners();
    await Future.wait([loadBranding(), loadMakeLogos()]);
  }

  Map<String, String> _makeLogos = const {};

  /// Full URL of a vehicle make's logo (set in the admin portal), or null when it has none.
  String? makeLogo(String? makeId) => makeId == null ? null : _makeLogos[makeId];

  /// Best effort: jobs show a plain car icon without logos.
  Future<void> loadMakeLogos() async {
    try {
      final logos = await api.makeLogos().timeout(const Duration(seconds: 8));
      _makeLogos = logos.map((id, path) => MapEntry(id, api.absolute(path)));
    } catch (_) {
      return;
    }
    notifyListeners();
  }

  /// Best effort: the app works with the defaults when the server cannot be reached.
  Future<void> loadBranding() async {
    try {
      _branding = await api.branding().timeout(const Duration(seconds: 8));
    } catch (_) {
      return;
    }
    if (!_languageChosen && _branding.defaultLanguage != _locale.languageCode) {
      _locale = Locale(_branding.defaultLanguage);
      api.language = _locale.languageCode;
    }
    notifyListeners();
  }

  Future<void> setLanguage(String code) async {
    _languageChosen = true;
    _locale = Locale(code);
    api.language = code;
    notifyListeners();
    if (_persist) await _prefs.write(key: 'language', value: code);
  }

  void signedInNow() {
    _signedIn = true;
    notifyListeners();
  }

  Future<void> signOut() async {
    await api.signOut();
    _signedIn = false;
    notifyListeners();
  }
}

/// Gives widgets access to [AppState].
class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child}) : super(notifier: state);

  static AppState of(BuildContext context) => context.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;
}
