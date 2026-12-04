import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:material_ui/material_ui.dart';
import 'package:najm_customer/api/branding.dart';
import 'package:najm_customer/api/models.dart';
import 'package:najm_customer/design/app_theme.dart';
import 'package:najm_customer/format.dart';
import 'package:najm_customer/widgets/ui/ui.dart';

Widget harness(String language, Widget child, {Brightness brightness = Brightness.light}) => MaterialApp(
  locale: Locale(language),
  supportedLocales: const [Locale('ar'), Locale('en')],
  localizationsDelegates: GlobalMaterialLocalizations.delegates,
  theme: buildTheme(Branding.defaults, brightness),
  home: Scaffold(body: ListView(children: [child])),
);

final day = DateTime.utc(2026, 12, 5);

Booking booking(BookingStatus status, {DateTime? onTheWayAt, DateTime? arrivedAt}) => Booking(
  id: 'b1',
  reference: 'K7M2Q9XA',
  groupId: 'g1',
  status: status,
  isPaid: false,
  startsAt: DateTime.utc(2026, 12, 5, 7),
  endsAt: DateTime.utc(2026, 12, 5, 7, 45),
  durationMinutes: 45,
  totalPrice: 8.5,
  subtotal: 8.5,
  discount: 0,
  vehicleId: 'v1',
  vehicle: 'Toyota Corolla',
  plateNumber: '12-34567',
  serviceArea: 'Abdoun',
  latitude: 31.95,
  longitude: 35.87,
  lines: const [],
  canChange: true,
  changeDeadline: DateTime.utc(2026, 12, 5, 5),
  onTheWayAt: onTheWayAt,
  arrivedAt: arrivedAt,
);

final package = ServicePackage(
  id: 'p1',
  categoryId: 'c1',
  name: 'Express Wash',
  description: 'Outside wash',
  features: const ['Foam', 'Rims'],
  prices: [
    Price(vehicleCategoryId: 'sedan', price: 7.5, durationMinutes: 40),
    Price(vehicleCategoryId: 'suv', price: 9, durationMinutes: 50),
  ],
);

void main() {
  setUpAll(() async => initializeDateFormatting());

  for (final (language, today, tomorrow) in [('ar', 'اليوم', 'غداً'), ('en', 'Today', 'Tomorrow')]) {
    group(language, () {
      testWidgets('DayStrip labels today and tomorrow and selects a day by key', (tester) async {
        DateTime? picked;
        await tester.pumpWidget(
          harness(language, DayStrip(first: day, count: 14, selected: day, onSelected: (d) => picked = d)),
        );
        expect(find.text(today), findsOneWidget);
        expect(find.text(tomorrow), findsOneWidget);
        expect(find.text('5'), findsOneWidget);
        await tester.tap(find.byKey(const Key('day-1')));
        expect(picked, DateTime.utc(2026, 12, 6));
        expect(tester.getSemantics(find.byKey(const Key('day-0'))), isSemantics(isSelected: true));
      });

      testWidgets('SlotGrid shows Amman times and reports the tapped slot by key', (tester) async {
        final slots = [
          Slot(DateTime.utc(2026, 12, 5, 7), DateTime.utc(2026, 12, 5, 7, 45)),
          Slot(DateTime.utc(2026, 12, 5, 8), DateTime.utc(2026, 12, 5, 8, 45)),
        ];
        Slot? picked;
        await tester.pumpWidget(
          harness(
            language,
            SlotGrid(
              slots: slots,
              selected: slots.first.startsAt,
              onSelected: (s) => picked = s,
              keyPrefix: 'slot-v1-',
            ),
          ),
        );
        expect(find.text(formatTime(slots.first.startsAt, language)), findsOneWidget); // 10:00 in Amman
        await tester.tap(find.byKey(Key('slot-v1-${slots[1].startsAt.toIso8601String()}')));
        expect(picked, slots[1]);
      });

      testWidgets('StatusTracker shows the steps, times and a banner for missed visits', (tester) async {
        await tester.pumpWidget(
          harness(
            language,
            StatusTracker(
              booking: booking(
                BookingStatus.arrived,
                onTheWayAt: DateTime.utc(2026, 12, 5, 6, 40),
                arrivedAt: DateTime.utc(2026, 12, 5, 7),
              ),
            ),
          ),
        );
        expect(find.text(language == 'en' ? 'On the way' : 'في الطريق'), findsOneWidget);
        expect(find.text(formatTime(DateTime.utc(2026, 12, 5, 6, 40), language)), findsOneWidget);
        expect(find.byIcon(Icons.check), findsNWidgets(2)); // confirmed and on the way are done

        await tester.pumpWidget(harness(language, StatusTracker(booking: booking(BookingStatus.customerUnavailable))));
        expect(find.text(language == 'en' ? 'We couldn’t reach you' : 'لم نتمكن من الوصول إليك'), findsOneWidget);
        expect(find.byIcon(Icons.error_outline), findsOneWidget);
      });

      testWidgets('PackageCard shows price, duration and features without an image', (tester) async {
        var tapped = 0;
        await tester.pumpWidget(
          harness(
            language,
            Center(
              child: PackageCard(package: package, onTap: () => tapped++),
            ),
          ),
        );
        expect(find.text('Express Wash'), findsOneWidget);
        expect(find.text(language == 'en' ? 'From 7.500 JOD' : 'ابتداءً من 7.500 دينار'), findsOneWidget);
        expect(find.text(language == 'en' ? '40–50 min' : '40–50 دقيقة'), findsOneWidget);
        expect(find.text(language == 'en' ? '2 features' : 'ميزتان'), findsOneWidget);
        expect(find.byIcon(Icons.local_car_wash), findsOneWidget); // the gradient placeholder
        await tester.tap(find.text('Express Wash'));
        expect(tapped, 1);

        await tester.pumpWidget(
          harness(
            language,
            PackageCard(package: package, onTap: () {}, variant: PackageCardVariant.list),
            brightness: Brightness.dark,
          ),
        );
        expect(find.text('Express Wash'), findsOneWidget);
      });

      testWidgets('components fit at 1.3x text', (tester) async {
        tester.view.physicalSize = const Size(1125, 2436);
        tester.view.devicePixelRatio = 3;
        addTearDown(tester.view.reset);
        await tester.pumpWidget(
          MediaQuery(
            data: const MediaQueryData(textScaler: TextScaler.linear(1.3)),
            child: harness(
              language,
              Column(
                children: [
                  Center(
                    child: PackageCard(package: package, onTap: () {}),
                  ),
                  ServiceRow(package: package, onTap: () {}),
                  DayStrip(first: day, count: 5, selected: day, onSelected: (_) {}),
                  StatusTracker(booking: booking(BookingStatus.confirmed)),
                ],
              ),
            ),
          ),
        );
        expect(tester.takeException(), isNull);
      });
    });
  }
}
