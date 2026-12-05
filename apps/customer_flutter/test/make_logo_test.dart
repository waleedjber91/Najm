import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:material_ui/material_ui.dart';
import 'package:najm_customer/api/branding.dart';
import 'package:najm_customer/app_state.dart';
import 'package:najm_customer/design/app_theme.dart';
import 'package:najm_customer/main.dart';
import 'package:najm_customer/widgets/map.dart';
import 'package:najm_customer/widgets/ui/tiles.dart';

import 'fake_server.dart';
import 'widget_test.dart' show signedIn;

void main() {
  setUpAll(() async {
    await initializeDateFormatting();
    mapTilesEnabled = false;
  });

  testWidgets('cars show the make logo set in the admin portal, or a car icon without one', (tester) async {
    tester.view.physicalSize = const Size(1179, 2556);
    tester.view.devicePixelRatio = 3;
    addTearDown(tester.view.reset);
    final server = FakeServer()..bookings.add(bookingJson());
    final state = await signedIn(server);
    expect(state.makeLogo('toyota'), 'http://api/api/v1/catalog/logos/toyota/logo.png');
    expect(state.makeLogo('kia'), isNull);
    expect(state.makeLogo(null), isNull);

    await tester.pumpWidget(NajmCustomerApp(state: state));
    await tester.pumpAndSettle();

    // The next booking on Home shows its make's logo.
    final logos = tester.widgetList<CachedNetworkImage>(find.byType(CachedNetworkImage)).map((i) => i.imageUrl);
    expect(logos, contains('http://api/api/v1/catalog/logos/toyota/logo.png'));

    // Without a logo the tile falls back to the car icon.
    await tester.pumpWidget(
      AppScope(
        state: state,
        child: MaterialApp(
          theme: buildTheme(Branding.defaults, Brightness.light),
          home: const Material(child: MakeLogo(makeId: 'kia')),
        ),
      ),
    );
    expect(find.byIcon(Icons.directions_car_filled_outlined), findsOneWidget);
    expect(find.byType(CachedNetworkImage), findsNothing);
  });
}
