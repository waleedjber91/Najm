import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:najm_customer/api/models.dart';
import 'package:najm_customer/format.dart';

import 'fake_server.dart';

void main() {
  setUpAll(initializeDateFormatting);

  test('bookings parse prices, discount and the ids needed to reschedule', () {
    final b = Booking.fromJson(bookingJson(discount: 0.85, couponCode: 'TEN'));
    expect(b.status, BookingStatus.confirmed);
    expect(b.subtotal, 8.5);
    expect(b.totalPrice, closeTo(7.65, 1e-9));
    expect(b.couponCode, 'TEN');
    expect(b.packageName, 'Express Wash');
    expect(b.packageId, 'p1');
    expect(b.extraIds, ['e1']);
    expect(b.vehicleId, 'v1');
    expect(b.vehicle, 'Toyota Corolla');
  });

  test('completed bookings can be rated for 30 days', () {
    final b = Booking.fromJson(bookingJson(status: 'Completed', completedAt: '2026-12-05T11:00:00+03:00'));
    expect(b.canRateAt(DateTime.parse('2026-12-06T00:00:00Z')), isTrue);
    expect(b.canRateAt(DateTime.parse('2027-01-10T00:00:00Z')), isFalse);
    expect(Booking.fromJson(bookingJson()).canRateAt(DateTime.parse('2026-12-06T00:00:00Z')), isFalse);
  });

  test('packages give per-vehicle prices and the lowest "from" price', () {
    final p = ServicePackage.fromJson(packageJson);
    expect(p.priceFor('suv')!.price, 9.0);
    expect(p.priceFor('van'), isNull);
    expect(p.fromPrice, 7.5);
  });

  test('a saved address books by id, a pin by coordinates', () {
    final address = Address.fromJson(addressJson);
    expect(BookingLocation.address(address).toJson(), {'addressId': 'ad1'});
    expect(BookingLocation.pin(31.9, 35.8).toJson(), {'latitude': 31.9, 'longitude': 35.8});
    expect(address.summary, 'Abdoun Circle · 7');
  });

  test('times are shown in Amman time whatever the device zone', () {
    final starts = DateTime.parse('2026-12-05T10:00:00+03:00');
    expect(formatTime(starts, 'en').replaceAll(' ', ' '), '10:00 AM');
    expect(isoDate(DateTime.utc(2026, 12, 5)), '2026-12-05');
    expect(formatMoney(7.65), '7.650');
  });
}
