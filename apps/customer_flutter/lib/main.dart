import 'package:intl/date_symbol_data_local.dart';
import 'package:material_ui/material_ui.dart';

import 'api/api_client.dart';
import 'api/token_store.dart';
import 'app_state.dart';
import 'config.dart';
import 'screens/home_screen.dart';
import 'screens/profile_setup_screen.dart';
import 'screens/sign_in_screen.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await initializeDateFormatting();
  final state = AppState(ApiClient(baseUrl: AppConfig.apiBaseUrl, tokens: SecureTokenStore()));
  runApp(NajmCustomerApp(state: state));
  await state.load();
}

class NajmCustomerApp extends StatelessWidget {
  const NajmCustomerApp({super.key, required this.state});

  final AppState state;

  @override
  Widget build(BuildContext context) {
    return AppScope(
      state: state,
      child: ListenableBuilder(
        listenable: state,
        builder: (context, _) => MaterialApp(
          debugShowCheckedModeBanner: false,
          title: state.appName,
          locale: state.locale,
          supportedLocales: const [Locale('ar'), Locale('en')],
          localizationsDelegates: GlobalMaterialLocalizations.delegates,
          theme: ThemeData(
            colorScheme: ColorScheme.fromSeed(seedColor: state.branding.primaryColor),
            inputDecorationTheme: const InputDecorationTheme(border: OutlineInputBorder()),
          ),
          home: !state.ready
              ? const Scaffold(body: Center(child: CircularProgressIndicator()))
              : !state.signedIn
              ? const SignInScreen()
              : state.needsProfile
              ? const ProfileSetupScreen()
              : const HomeScreen(),
        ),
      ),
    );
  }
}
