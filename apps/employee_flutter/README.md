# Najm Employee app (Flutter)

The washer's app: sign in with a WhatsApp code, see today's jobs and upcoming shifts, run each visit
(On the way → Arrived with GPS → before photos → Start → after photos → Complete), call or WhatsApp the
customer, open directions, and record cash with an on-screen receipt. Arabic (default, right-to-left) and English.

API: [docs/api/employee-and-payments.md](../../docs/api/employee-and-payments.md).

## Run

Start the API first (see the repository README), then:

```bash
cd apps/employee_flutter
flutter pub get
flutter run                     # a booted iOS simulator or a connected device
```

Debug builds use the local API: `http://localhost:5191` on iOS and `http://10.0.2.2:5191` on the Android emulator.
For anything else pass the server origin:

```bash
flutter run --dart-define=API_BASE_URL=https://api.example.com
```

On a real phone, `localhost` is the phone itself. Use your Mac's LAN address instead, and run the API on
`0.0.0.0` (`ASPNETCORE_URLS=http://0.0.0.0:5191`).

Sign in with an employee created in the admin dashboard. In Development the code is always `123456`.

### Simulator notes

- Xcode 27 shows simulators in **DeviceHub** (`Xcode.app/Contents/Applications/DeviceHub.app`), not in a separate
  Simulator app. `xcrun simctl boot "iPhone 18 Pro"` boots one from the terminal.
- Set the simulator location to the booking's address, or arrival is refused as too far away.
- Simulators have no camera. **Debug builds only** fall back to the photo library there; release builds always
  require the camera.

## Code

```text
lib/
  main.dart            app, theme, locale, sign-in vs home
  app_state.dart       session and language (ChangeNotifier)
  config.dart          API origin, business time zone
  format.dart          Amman wall-clock times, money
  device.dart          GPS, camera, phone/WhatsApp/maps
  api/                 HTTP client (token refresh, problem details), models, token storage
  l10n/strings.dart    Arabic and English texts
  screens/             sign-in, home (jobs, shifts, notifications, account), job (visit)
  widgets/             shared widgets and error display
```

The Notifications tab lists in-app notifications (new, removed and moved jobs), with an unread badge. Push
notifications are not wired yet: they need a Firebase project (`GoogleService-Info.plist` /
`google-services.json`) and `firebase_messaging`. After that, register the token with `PUT /api/v1/me/devices`
and set `Notifications:Push:Provider` on the server once the FCM sender exists.

Tokens are kept in the Keychain / Android encrypted storage. Server error messages arrive already translated
(the app sends `Accept-Language`).

## Checks

```bash
flutter analyze
flutter test
```
