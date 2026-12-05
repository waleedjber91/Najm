import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:najm_employee/api/models.dart';
import 'package:najm_employee/format.dart';

Map<String, dynamic> jobJson({String status = 'Arrived', Map<String, dynamic>? customer}) => {
      'job': {
        'id': 'b1',
        'reference': 'NMWBMJPZ',
        'status': status,
        'paymentStatus': 'Unpaid',
        'startsAt': '2026-12-04T16:00:00+03:00',
        'endsAt': '2026-12-04T16:45:00+03:00',
        'totalPrice': 7.5,
        'vehicle': {'plateNumber': '12-34567', 'make': 'Toyota', 'model': 'Corolla', 'color': 'White', 'makeId': 'm1'},
        'location': {
          'latitude': 31.95,
          'longitude': 35.875,
          'serviceArea': 'Abdoun',
          'street': 'Abdoun Circle',
          'floor': ' ',
          'gateCode': '1234',
        },
        'lines': [
          {'kind': 'Package', 'itemId': 'p', 'name': 'Express Wash', 'price': 7.5, 'durationMinutes': 45},
        ],
        'notes': null,
      },
      'customer': customer,
      'needsAttention': false,
      'canSetOffFrom': '2026-12-04T13:00:00+03:00',
      'requirements': {
        'minBeforePhotos': 2,
        'minAfterPhotos': 2,
        'maxPhotosPerKind': 10,
        'arrivalRadiusMeters': 100,
        'maxGpsAccuracyMeters': 50,
      },
      'arrival': {'latitude': 31.95, 'longitude': 35.875, 'accuracyMeters': 7, 'distanceMeters': 22.4, 'overridden': false},
      'photos': [
        {'id': 'f1', 'kind': 'Before', 'url': '/api/v1/files/x?sig=1', 'capturedAt': '2026-12-04T13:10:00Z', 'uploadedAt': '2026-12-04T13:10:02Z'},
        {'id': 'f2', 'kind': 'After', 'url': '/api/v1/files/y?sig=1', 'capturedAt': '2026-12-04T13:40:00Z', 'uploadedAt': '2026-12-04T13:40:02Z'},
      ],
    };

void main() {
  setUpAll(initializeDateFormatting);

  test('parses a job with photos, arrival and address details', () {
    final job = Job.fromJson(jobJson(customer: {'name': 'Rana', 'mobile': '+962791230001'}));
    expect(job.status, JobStatus.arrived);
    expect(job.status.canCollectCash, isTrue);
    expect(job.isPaid, isFalse);
    expect(job.vehicleTitle, 'Toyota · Corolla · White');
    expect(job.makeId, 'm1');
    expect(job.photosOf(PhotoKind.before).single.id, 'f1');
    expect(job.arrival!.distanceMeters, 22.4);
    expect(job.customerMobile, '+962791230001');
    expect(job.location.details, {'street': 'Abdoun Circle', 'gateCode': '1234'});
  });

  test('customer contact is optional', () {
    final job = Job.fromJson(jobJson(status: 'Confirmed'));
    expect(job.customerName, isNull);
    expect(job.status.isActive, isFalse);
  });

  test('unknown statuses fall back safely', () {
    expect(JobStatus.parse('Something'), JobStatus.confirmed);
    expect(JobStatus.parse('CustomerUnavailable').isFinished, isTrue);
  });

  test('times are shown in Amman time whatever the device zone', () {
    final starts = DateTime.parse('2026-12-04T16:00:00+03:00');
    expect(businessTime(starts).hour, 16);
    expect(formatTime(starts, 'en').replaceAll('\u202f', ' '), '4:00 PM');
    expect(isoDate(DateTime.utc(2026, 12, 4)), '2026-12-04');
    expect(formatMoney(7.5), '7.500');
  });

  test('notifications parse with read state; removed jobs do not open', () {
    final page = NotificationPage.fromJson({
      'items': [
        {
          'id': 'n1',
          'event': 'job.assigned',
          'title': 'New job',
          'body': 'K7M2Q9XA on Fri 4 Dec at 4:00 PM',
          'bookingId': 'b1',
          'createdAt': '2026-12-04T09:00:00Z',
          'readAt': null,
        },
        {
          'id': 'n2',
          'event': 'job.removed',
          'title': 'Job removed',
          'body': 'K7M2Q9XA',
          'bookingId': 'b1',
          'createdAt': '2026-12-04T08:00:00Z',
          'readAt': '2026-12-04T08:30:00Z',
        },
      ],
      'total': 2,
      'unread': 1,
      'page': 1,
      'pageSize': 50,
    });
    expect(page.unread, 1);
    expect(page.items.first.isRead, isFalse);
    expect(page.items.first.opensJob, isTrue);
    expect(page.items.last.isRead, isTrue);
    expect(page.items.last.opensJob, isFalse);
  });
}
