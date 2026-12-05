import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:material_ui/material_ui.dart';

import 'api/api_client.dart';
import 'api/branding.dart';
import 'api/models.dart';

/// Signed-in state and language, shared by the whole app.
class AppState extends ChangeNotifier {
  AppState(this.api) {
    // The session expired or was revoked: continue as a guest and say so once.
    api.onSignedOut = () {
      _signedIn = false;
      _needsProfile = false;
      _expiries++;
      notifyListeners();
    };
  }

  final ApiClient api;
  static const _prefs = FlutterSecureStorage();

  bool _ready = false;
  bool _signedIn = false;
  bool _needsProfile = false;
  Locale _locale = const Locale('ar');

  bool get ready => _ready;

  bool _welcomeSeen = false;
  int _expiries = 0;

  /// The first-launch welcome was shown (remembered on the device).
  bool get welcomeSeen => _welcomeSeen;

  /// How many times the session ended by itself; the shell shows a message when it goes up.
  int get expiries => _expiries;
  bool get signedIn => _signedIn;

  /// A brand-new account: ask for the customer's name once after sign-in.
  bool get needsProfile => _needsProfile;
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
      _welcomeSeen = await _prefs.read(key: 'welcomeSeen') == '1';
    }
    api.language = _locale.languageCode;
    await api.restore();
    _signedIn = api.session != null;
    _ready = true;
    notifyListeners();
    await Future.wait([loadBranding(), loadMakeLogos()]);
  }

  Map<String, String> _makeLogos = const {};

  /// Full URL of a vehicle make's logo, or null when the make has none (or the list is not loaded yet).
  String? makeLogo(String? makeId) => makeId == null ? null : _makeLogos[makeId];

  /// The logos set in the admin portal, by make id. Best effort: cars show a plain icon without them.
  Future<void> loadMakeLogos() async {
    try {
      rememberMakeLogos(await api.makes().timeout(const Duration(seconds: 8)));
    } catch (_) {
      // Keep what we had.
    }
  }

  /// Takes the logos from a freshly loaded make list (such as the car form's).
  void rememberMakeLogos(List<Named> makes) {
    _makeLogos = {
      for (final m in makes)
        if (m.logoUrl != null) m.id: api.absolute(m.logoUrl!),
    };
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
    if (_signedIn) await _syncLanguage();
  }

  /// Ends the first-launch welcome for good.
  Future<void> finishWelcome() async {
    _welcomeSeen = true;
    notifyListeners();
    if (_persist) await _prefs.write(key: 'welcomeSeen', value: '1');
  }

  void signedInNow({bool isNewUser = false}) {
    _signedIn = true;
    _needsProfile = isNewUser;
    notifyListeners();
    _syncLanguage();
  }

  void profileDone() {
    _needsProfile = false;
    notifyListeners();
  }

  /// Notifications (WhatsApp, push) are written in the language saved on the account.
  Future<void> _syncLanguage() async {
    try {
      await api.updateMe(preferredLanguage: _locale.languageCode);
    } catch (_) {
      // Best effort; the app itself already uses the new language.
    }
  }

  /// Back to browsing as a guest.
  Future<void> signOut() async {
    await api.signOut();
    _signedIn = false;
    _needsProfile = false;
    notifyListeners();
  }
}

/// Gives widgets access to [AppState].
class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child}) : super(notifier: state);

  static AppState of(BuildContext context) => context.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;
}
