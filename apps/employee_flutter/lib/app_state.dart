import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:material_ui/material_ui.dart';

import 'api/api_client.dart';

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

  Future<void> load({bool readPreferences = true}) async {
    if (readPreferences) {
      final language = await _prefs.read(key: 'language');
      if (language == 'en') _locale = const Locale('en');
    }
    api.language = _locale.languageCode;
    await api.restore();
    _signedIn = api.session != null;
    _ready = true;
    notifyListeners();
  }

  Future<void> setLanguage(String code) async {
    _locale = Locale(code);
    api.language = code;
    notifyListeners();
    await _prefs.write(key: 'language', value: code);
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
