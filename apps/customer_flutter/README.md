# Najm Customer app (Flutter)

The customer's app. Customers can:

- Sign in with a WhatsApp code, then give their name on the first sign-in.
- Save their cars and addresses (with a map pin).
- Book one or more cars: location, then service and extras, then day and time, then review. A coupon is optional and payment is cash.
- Follow the visit live, and see the before/after photos and the receipt.
- Cancel or reschedule while that is still allowed, and rate the service afterwards.
- Read their notifications and the Contact Us page.

The app is in Arabic (the default, right to left) and English.

APIs used: [identity.md](../../docs/api/identity.md), [catalog-coverage-customers.md](../../docs/api/catalog-coverage-customers.md),
[employees-scheduling.md](../../docs/api/employees-scheduling.md) (availability), [bookings.md](../../docs/api/bookings.md),
[employee-and-payments.md](../../docs/api/employee-and-payments.md) (photos, receipt) and
[notifications-promotions-ratings.md](../../docs/api/notifications-promotions-ratings.md).

## Run

Start the API first (see the repository README), then:

```bash
cd apps/customer_flutter
flutter pub get
flutter run                     # a booted iOS simulator or a connected device
```

Debug builds use the local API: `http://localhost:5191` on iOS and `http://10.0.2.2:5191` on the Android emulator.
For anything else, pass the server origin with `--dart-define=API_BASE_URL=https://api.example.com`.

Any Jordanian mobile number can sign in; the account is created on the first sign-in. In Development the code is
always `123456`. To book, the admin dashboard needs:

- a service area covering the location,
- an active package priced for the car's type,
- an employee with a shift on the chosen day.

On the simulator, set a location inside a service area (DeviceHub → Location) to use "My location".

## Maps

Maps use **OpenStreetMap** tiles through `flutter_map`, so no API key is needed. OpenStreetMap's public tile
servers are meant for light use only. Before launch, do one of these:

- switch to a tile provider with a usage agreement (MapTiler, Stadia, Thunderforest, or self-hosted); only `_tileUrl` in `lib/widgets/map.dart` changes,
- or move to Google Maps (`google_maps_flutter`) with restricted iOS and Android keys.

The map widgets live in `lib/widgets/map.dart`:

- `MapPickerScreen`: a fixed center pin with a live service-area check.
- `MapPreview`: a small, non-interactive map.

## Code

```text
lib/
  main.dart            app, theme, locale, sign-in → profile setup → home
  app_state.dart       session, language (also saved on the account for notifications)
  config.dart          API origin, business time zone
  format.dart          Amman wall-clock times, money
  device.dart          GPS, phone/WhatsApp/email/browser
  api/                 HTTP client (token refresh, problem details), models, token storage
  l10n/strings.dart    Arabic and English texts
  screens/             sign-in, profile setup, home (home, bookings, notifications, account), booking flow,
                       booking details (progress, photos, receipt, cancel/reschedule, rating), cars, addresses, contact
  widgets/             map picker and preview, shared widgets and error display
```

The booking request carries an `Idempotency-Key`:

- After a network failure the app retries with the **same** key, so the booking can't be made twice.
- After the server has answered, a changed checkout gets a new key.
- If a chosen time was taken meanwhile, the app goes back to the time step and loads fresh times.

Push notifications are not wired yet. They need a Firebase project and `firebase_messaging`. After that, the app
registers its token with `PUT /api/v1/me/devices`. Until then, notifications show in the app's Notifications tab.

## Checks

```bash
flutter analyze
flutter test
```

The widget test runs a complete booking against a fake API: address, car, service and extra, time, coupon,
confirm. CI runs both checks: `.github/workflows/customer-app.yml`.
