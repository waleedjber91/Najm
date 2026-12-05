// Response shapes of the employee endpoints (see docs/api/employee-and-payments.md).

DateTime _date(Object? v) => DateTime.parse(v as String);
double? _double(Object? v) => (v as num?)?.toDouble();
List<Map<String, dynamic>> _list(Object? v) => (v as List? ?? const []).cast<Map<String, dynamic>>();

enum JobStatus {
  confirmed('Confirmed'),
  onTheWay('OnTheWay'),
  arrived('Arrived'),
  serviceStarted('ServiceStarted'),
  completed('Completed'),
  cancelled('Cancelled'),
  customerUnavailable('CustomerUnavailable');

  const JobStatus(this.wire);
  final String wire;

  static JobStatus parse(Object? v) => values.firstWhere((s) => s.wire == v, orElse: () => confirmed);

  bool get isActive => this == onTheWay || this == arrived || this == serviceStarted;
  bool get isFinished => this == completed || this == cancelled || this == customerUnavailable;
  bool get canCollectCash => this == arrived || this == serviceStarted || this == completed;
}

enum PhotoKind {
  before('Before'),
  after('After');

  const PhotoKind(this.wire);
  final String wire;

  static PhotoKind parse(Object? v) => v == 'After' ? after : before;
}

class Session {
  Session({required this.accessToken, required this.refreshToken, required this.mobile});

  final String accessToken;
  final String refreshToken;
  final String mobile;

  factory Session.fromAuth(Map<String, dynamic> j) => Session(
        accessToken: j['accessToken'] as String,
        refreshToken: j['refreshToken'] as String,
        mobile: (j['user'] as Map<String, dynamic>)['mobile'] as String,
      );
}

class EmployeeProfile {
  EmployeeProfile({required this.id, required this.code, required this.fullName, required this.mobile});

  final String id;
  final String code;
  final String fullName;
  final String mobile;

  factory EmployeeProfile.fromJson(Map<String, dynamic> j) => EmployeeProfile(
        id: j['id'] as String,
        code: j['employeeCode'] as String,
        fullName: j['fullName'] as String,
        mobile: j['mobile'] as String,
      );
}

class Shift {
  Shift({required this.id, required this.startsAt, required this.endsAt, this.notes});

  final String id;
  final DateTime startsAt;
  final DateTime endsAt;
  final String? notes;

  factory Shift.fromJson(Map<String, dynamic> j) => Shift(
        id: j['id'] as String,
        startsAt: _date(j['startsAt']),
        endsAt: _date(j['endsAt']),
        notes: j['notes'] as String?,
      );
}

/// A row of the day's job list.
class JobSummary {
  JobSummary({
    required this.id,
    required this.reference,
    required this.startsAt,
    required this.endsAt,
    required this.status,
    required this.isPaid,
    required this.amountDue,
    required this.plateNumber,
    required this.vehicle,
    required this.package,
    required this.serviceArea,
    required this.address,
    required this.latitude,
    required this.longitude,
    required this.needsAttention,
    this.makeId,
  });

  final String id;
  final String reference;
  final DateTime startsAt;
  final DateTime endsAt;
  final JobStatus status;
  final bool isPaid;
  final double amountDue;

  /// For the car's make logo; null on bookings made before the server kept it.
  final String? makeId;
  final String plateNumber;
  final String vehicle;
  final String package;
  final String serviceArea;
  final String? address;
  final double latitude;
  final double longitude;
  final bool needsAttention;

  factory JobSummary.fromJson(Map<String, dynamic> j) => JobSummary(
        id: j['id'] as String,
        reference: j['reference'] as String,
        startsAt: _date(j['startsAt']),
        endsAt: _date(j['endsAt']),
        status: JobStatus.parse(j['status']),
        isPaid: j['paymentStatus'] == 'Paid',
        amountDue: (j['amountDue'] as num).toDouble(),
        plateNumber: j['plateNumber'] as String,
        vehicle: j['vehicle'] as String,
        package: j['package'] as String,
        serviceArea: j['serviceArea'] as String,
        address: j['address'] as String?,
        latitude: (j['latitude'] as num).toDouble(),
        longitude: (j['longitude'] as num).toDouble(),
        needsAttention: j['needsAttention'] as bool? ?? false,
        makeId: j['makeId'] as String?,
      );
}

class JobLine {
  JobLine(this.kind, this.name, this.price);

  final String kind;
  final String name;
  final double price;
}

class JobLocation {
  JobLocation(this.j);

  final Map<String, dynamic> j;

  double get latitude => (j['latitude'] as num).toDouble();
  double get longitude => (j['longitude'] as num).toDouble();
  String get serviceArea => j['serviceArea'] as String;

  /// Non-empty address parts in display order, with their keys for labelling.
  Map<String, String> get details => {
        for (final key in const [
          'label',
          'street',
          'buildingNumber',
          'floor',
          'apartment',
          'landmark',
          'accessInstructions',
          'gateCode',
          'parkingDetails',
          'notes',
        ])
          if ((j[key] as String?)?.trim().isNotEmpty ?? false) key: (j[key] as String).trim(),
      };
}

class Photo {
  Photo({required this.id, required this.kind, required this.url, required this.capturedAt, this.distanceMeters});

  final String id;
  final PhotoKind kind;

  /// Signed, expiring path on the API server (`/api/v1/files/...`).
  final String url;
  final DateTime capturedAt;
  final double? distanceMeters;

  factory Photo.fromJson(Map<String, dynamic> j) => Photo(
        id: j['id'] as String,
        kind: PhotoKind.parse(j['kind']),
        url: j['url'] as String,
        capturedAt: _date(j['capturedAt']),
        distanceMeters: _double(j['distanceMeters']),
      );
}

class Requirements {
  Requirements({
    required this.minBeforePhotos,
    required this.minAfterPhotos,
    required this.maxPhotosPerKind,
    required this.arrivalRadiusMeters,
    required this.maxGpsAccuracyMeters,
  });

  final int minBeforePhotos;
  final int minAfterPhotos;
  final int maxPhotosPerKind;
  final int arrivalRadiusMeters;
  final int maxGpsAccuracyMeters;

  factory Requirements.fromJson(Map<String, dynamic> j) => Requirements(
        minBeforePhotos: j['minBeforePhotos'] as int,
        minAfterPhotos: j['minAfterPhotos'] as int,
        maxPhotosPerKind: j['maxPhotosPerKind'] as int,
        arrivalRadiusMeters: j['arrivalRadiusMeters'] as int,
        maxGpsAccuracyMeters: j['maxGpsAccuracyMeters'] as int,
      );
}

class Arrival {
  Arrival({this.distanceMeters, this.accuracyMeters, required this.overridden, this.overrideReason});

  final double? distanceMeters;
  final double? accuracyMeters;
  final bool overridden;
  final String? overrideReason;

  factory Arrival.fromJson(Map<String, dynamic> j) => Arrival(
        distanceMeters: _double(j['distanceMeters']),
        accuracyMeters: _double(j['accuracyMeters']),
        overridden: j['overridden'] as bool? ?? false,
        overrideReason: j['overrideReason'] as String?,
      );
}

/// One job with everything the visit screen needs.
class Job {
  Job({
    required this.id,
    required this.reference,
    required this.status,
    required this.isPaid,
    required this.startsAt,
    required this.endsAt,
    required this.totalPrice,
    required this.vehicle,
    required this.location,
    required this.lines,
    required this.notes,
    required this.customerName,
    required this.customerMobile,
    required this.needsAttention,
    required this.canSetOffFrom,
    required this.requirements,
    required this.arrival,
    required this.photos,
  });

  final String id;
  final String reference;
  final JobStatus status;
  final bool isPaid;
  final DateTime startsAt;
  final DateTime endsAt;
  final double totalPrice;
  final Map<String, dynamic> vehicle;
  final JobLocation location;
  final List<JobLine> lines;
  final String? notes;

  /// Null until shortly before the job and after it ends.
  final String? customerName;
  final String? customerMobile;
  final bool needsAttention;
  final DateTime canSetOffFrom;
  final Requirements requirements;
  final Arrival? arrival;
  final List<Photo> photos;

  String get vehicleTitle => [vehicle['make'], vehicle['model'], vehicle['color']].whereType<String>().join(' · ');
  String get plateNumber => vehicle['plateNumber'] as String;
  String? get makeId => vehicle['makeId'] as String?;

  List<Photo> photosOf(PhotoKind kind) => photos.where((p) => p.kind == kind).toList();

  factory Job.fromJson(Map<String, dynamic> j) {
    final b = j['job'] as Map<String, dynamic>;
    final customer = j['customer'] as Map<String, dynamic>?;
    final arrival = j['arrival'] as Map<String, dynamic>?;
    return Job(
      id: b['id'] as String,
      reference: b['reference'] as String,
      status: JobStatus.parse(b['status']),
      isPaid: b['paymentStatus'] == 'Paid',
      startsAt: _date(b['startsAt']),
      endsAt: _date(b['endsAt']),
      totalPrice: (b['totalPrice'] as num).toDouble(),
      vehicle: b['vehicle'] as Map<String, dynamic>,
      location: JobLocation(b['location'] as Map<String, dynamic>),
      lines: [
        for (final l in _list(b['lines'])) JobLine(l['kind'] as String, l['name'] as String, (l['price'] as num).toDouble()),
      ],
      notes: b['notes'] as String?,
      customerName: customer?['name'] as String?,
      customerMobile: customer?['mobile'] as String?,
      needsAttention: j['needsAttention'] as bool? ?? false,
      canSetOffFrom: _date(j['canSetOffFrom']),
      requirements: Requirements.fromJson(j['requirements'] as Map<String, dynamic>),
      arrival: arrival == null ? null : Arrival.fromJson(arrival),
      photos: _list(j['photos']).map(Photo.fromJson).toList(),
    );
  }
}

class Receipt {
  Receipt({
    required this.receiptNumber,
    required this.bookingReference,
    required this.amount,
    required this.currency,
    required this.paidAt,
    required this.lines,
    this.collectedBy,
  });

  final String receiptNumber;
  final String bookingReference;
  final double amount;
  final String currency;
  final DateTime paidAt;
  final List<JobLine> lines;
  final String? collectedBy;

  factory Receipt.fromJson(Map<String, dynamic> j) => Receipt(
        receiptNumber: j['receiptNumber'] as String,
        bookingReference: j['bookingReference'] as String,
        amount: (j['amount'] as num).toDouble(),
        currency: j['currency'] as String,
        paidAt: _date(j['paidAt']),
        lines: [
          for (final l in _list(j['lines'])) JobLine('', l['name'] as String, (l['price'] as num).toDouble()),
        ],
        collectedBy: j['collectedBy'] as String?,
      );
}

/// GPS reading sent with arrival and photos.
class GpsFix {
  const GpsFix(this.latitude, this.longitude, this.accuracyMeters);

  final double latitude;
  final double longitude;
  final double accuracyMeters;

  Map<String, Object> toJson() => {'latitude': latitude, 'longitude': longitude, 'accuracyMeters': accuracyMeters};
}

/// An in-app notification (texts already in the requested language).
class AppNotification {
  AppNotification({
    required this.id,
    required this.event,
    required this.title,
    required this.body,
    required this.bookingId,
    required this.createdAt,
    required this.readAt,
  });

  factory AppNotification.fromJson(Map<String, dynamic> j) => AppNotification(
        id: j['id'] as String,
        event: j['event'] as String,
        title: j['title'] as String,
        body: j['body'] as String,
        bookingId: j['bookingId'] as String?,
        createdAt: _date(j['createdAt']),
        readAt: j['readAt'] == null ? null : _date(j['readAt']),
      );

  final String id;
  final String event;
  final String title;
  final String body;
  final String? bookingId;
  final DateTime createdAt;
  final DateTime? readAt;

  bool get isRead => readAt != null;

  /// Removed jobs are no longer visible to this employee, so they do not open.
  bool get opensJob => bookingId != null && event != 'job.removed';
}

class NotificationPage {
  NotificationPage({required this.items, required this.total, required this.unread});

  factory NotificationPage.fromJson(Map<String, dynamic> j) => NotificationPage(
        items: _list(j['items']).map(AppNotification.fromJson).toList(),
        total: j['total'] as int,
        unread: j['unread'] as int,
      );

  final List<AppNotification> items;
  final int total;
  final int unread;
}
