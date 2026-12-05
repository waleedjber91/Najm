// Response shapes of the customer endpoints (see docs/api/*.md). Names arrive in the requested language.

DateTime _date(Object? v) => DateTime.parse(v as String);
DateTime? _dateOrNull(Object? v) => v == null ? null : DateTime.parse(v as String);
double _double(Object? v) => (v as num).toDouble();
List<Map<String, dynamic>> _list(Object? v) => (v as List? ?? const []).cast<Map<String, dynamic>>();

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

class Profile {
  Profile({required this.id, required this.mobile, this.fullName, this.email, required this.preferredLanguage});

  factory Profile.fromJson(Map<String, dynamic> j) => Profile(
    id: j['id'] as String,
    mobile: j['mobile'] as String? ?? '',
    fullName: j['fullName'] as String?,
    email: j['email'] as String?,
    preferredLanguage: j['preferredLanguage'] as String? ?? 'ar',
  );

  final String id;
  final String mobile;
  final String? fullName;
  final String? email;
  final String preferredLanguage;
}

/// An id and a display name (lookups such as makes and colors).
class Named {
  const Named(this.id, this.name, {this.logoUrl});

  factory Named.fromJson(Map<String, dynamic> j) =>
      Named(j['id'] as String, j['name'] as String, logoUrl: j['logoUrl'] as String?);

  final String id;
  final String name;

  /// Vehicle makes only: the logo's path on the API (null when none was uploaded).
  final String? logoUrl;
}

class Price {
  Price({required this.vehicleCategoryId, required this.price, required this.durationMinutes});

  factory Price.fromJson(Map<String, dynamic> j) => Price(
    vehicleCategoryId: j['vehicleCategoryId'] as String,
    price: _double(j['price']),
    durationMinutes: j['durationMinutes'] as int,
  );

  final String vehicleCategoryId;
  final double price;
  final int durationMinutes;
}

class ServicePackage {
  ServicePackage({
    required this.id,
    required this.categoryId,
    required this.name,
    this.description,
    this.imageUrl,
    required this.features,
    required this.prices,
  });

  factory ServicePackage.fromJson(Map<String, dynamic> j) => ServicePackage(
    id: j['id'] as String,
    categoryId: j['categoryId'] as String,
    name: j['name'] as String,
    description: j['description'] as String?,
    imageUrl: j['imageUrl'] as String?,
    features: (j['features'] as List? ?? const []).cast<String>(),
    prices: _list(j['prices']).map(Price.fromJson).toList(),
  );

  final String id;
  final String categoryId;
  final String name;
  final String? description;
  final String? imageUrl;
  final List<String> features;
  final List<Price> prices;

  Price? priceFor(String vehicleCategoryId) =>
      prices.where((p) => p.vehicleCategoryId == vehicleCategoryId).firstOrNull;

  /// Lowest price, for "from 5.000 JOD" before a vehicle is chosen.
  double? get fromPrice => prices.isEmpty ? null : prices.map((p) => p.price).reduce((a, b) => a < b ? a : b);
}

class Extra {
  Extra({required this.id, required this.name, this.description, required this.prices});

  factory Extra.fromJson(Map<String, dynamic> j) => Extra(
    id: j['id'] as String,
    name: j['name'] as String,
    description: j['description'] as String?,
    prices: _list(j['prices']).map(Price.fromJson).toList(),
  );

  final String id;
  final String name;
  final String? description;
  final List<Price> prices;

  Price? priceFor(String vehicleCategoryId) =>
      prices.where((p) => p.vehicleCategoryId == vehicleCategoryId).firstOrNull;
}

class Vehicle {
  Vehicle({
    required this.id,
    required this.category,
    required this.make,
    required this.model,
    required this.color,
    required this.year,
    required this.plateNumber,
    required this.isDefault,
  });

  factory Vehicle.fromJson(Map<String, dynamic> j) => Vehicle(
    id: j['id'] as String,
    category: Named.fromJson(j['vehicleCategory'] as Map<String, dynamic>),
    make: Named.fromJson(j['make'] as Map<String, dynamic>),
    model: Named.fromJson(j['model'] as Map<String, dynamic>),
    color: Named.fromJson(j['color'] as Map<String, dynamic>),
    year: j['year'] as int,
    plateNumber: j['plateNumber'] as String,
    isDefault: j['isDefault'] as bool? ?? false,
  );

  final String id;
  final Named category;
  final Named make;
  final Named model;
  final Named color;
  final int year;
  final String plateNumber;
  final bool isDefault;

  String get title => '${make.name} ${model.name}';
}

class Address {
  Address({
    required this.id,
    required this.label,
    required this.latitude,
    required this.longitude,
    this.street,
    this.buildingNumber,
    this.floor,
    this.apartment,
    this.landmark,
    this.accessInstructions,
    this.gateCode,
    this.parkingDetails,
    required this.isDefault,
  });

  factory Address.fromJson(Map<String, dynamic> j) => Address(
    id: j['id'] as String,
    label: j['label'] as String,
    latitude: _double(j['latitude']),
    longitude: _double(j['longitude']),
    street: j['street'] as String?,
    buildingNumber: j['buildingNumber'] as String?,
    floor: j['floor'] as String?,
    apartment: j['apartment'] as String?,
    landmark: j['landmark'] as String?,
    accessInstructions: j['accessInstructions'] as String?,
    gateCode: j['gateCode'] as String?,
    parkingDetails: j['parkingDetails'] as String?,
    isDefault: j['isDefault'] as bool? ?? false,
  );

  final String id;
  final String label;
  final double latitude;
  final double longitude;
  final String? street;
  final String? buildingNumber;
  final String? floor;
  final String? apartment;
  final String? landmark;
  final String? accessInstructions;
  final String? gateCode;
  final String? parkingDetails;
  final bool isDefault;

  String get summary => [street, buildingNumber, landmark].whereType<String>().where((s) => s.isNotEmpty).join(' · ');
}

class Coverage {
  Coverage({required this.isCovered, this.areaName});

  factory Coverage.fromJson(Map<String, dynamic> j) => Coverage(
    isCovered: j['isCovered'] as bool,
    areaName: (j['serviceArea'] as Map<String, dynamic>?)?['name'] as String?,
  );

  final bool isCovered;
  final String? areaName;
}

class Slot {
  Slot(this.startsAt, this.endsAt);

  factory Slot.fromJson(Map<String, dynamic> j) => Slot(_date(j['startsAt']), _date(j['endsAt']));

  final DateTime startsAt;
  final DateTime endsAt;
}

class Availability {
  Availability({required this.durationMinutes, required this.totalPrice, required this.slots});

  factory Availability.fromJson(Map<String, dynamic> j) => Availability(
    durationMinutes: j['durationMinutes'] as int,
    totalPrice: _double(j['totalPrice']),
    slots: _list(j['slots']).map(Slot.fromJson).toList(),
  );

  final int durationMinutes;
  final double totalPrice;
  final List<Slot> slots;
}

class Quote {
  Quote({required this.subtotal, required this.discount, required this.total, this.couponCode});

  factory Quote.fromJson(Map<String, dynamic> j) => Quote(
    subtotal: _double(j['subtotal']),
    discount: _double(j['discount']),
    total: _double(j['total']),
    couponCode: j['couponCode'] as String?,
  );

  final double subtotal;
  final double discount;
  final double total;
  final String? couponCode;
}

enum BookingStatus {
  confirmed('Confirmed'),
  onTheWay('OnTheWay'),
  arrived('Arrived'),
  serviceStarted('ServiceStarted'),
  completed('Completed'),
  cancelled('Cancelled'),
  customerUnavailable('CustomerUnavailable');

  const BookingStatus(this.wire);
  final String wire;

  static BookingStatus parse(Object? v) => values.firstWhere((s) => s.wire == v, orElse: () => confirmed);

  bool get isFinished => this == completed || this == cancelled || this == customerUnavailable;
}

class BookingLine {
  BookingLine({required this.isExtra, required this.itemId, required this.name, required this.price});

  factory BookingLine.fromJson(Map<String, dynamic> j) => BookingLine(
    isExtra: j['kind'] == 'Extra',
    itemId: j['itemId'] as String,
    name: j['name'] as String,
    price: _double(j['price']),
  );

  final bool isExtra;
  final String itemId;
  final String name;
  final double price;
}

class Booking {
  Booking({
    required this.id,
    required this.reference,
    required this.groupId,
    required this.status,
    required this.isPaid,
    required this.startsAt,
    required this.endsAt,
    required this.durationMinutes,
    required this.totalPrice,
    required this.subtotal,
    required this.discount,
    this.couponCode,
    required this.vehicleId,
    this.makeId,
    required this.vehicle,
    required this.plateNumber,
    required this.serviceArea,
    this.addressLabel,
    required this.latitude,
    required this.longitude,
    required this.lines,
    this.notes,
    required this.canChange,
    required this.changeDeadline,
    this.onTheWayAt,
    this.arrivedAt,
    this.serviceStartedAt,
    this.completedAt,
    this.cancelledAt,
  });

  factory Booking.fromJson(Map<String, dynamic> j) {
    final vehicle = j['vehicle'] as Map<String, dynamic>;
    final location = j['location'] as Map<String, dynamic>;
    return Booking(
      id: j['id'] as String,
      reference: j['reference'] as String,
      groupId: j['groupId'] as String,
      status: BookingStatus.parse(j['status']),
      isPaid: j['paymentStatus'] == 'Paid',
      startsAt: _date(j['startsAt']),
      endsAt: _date(j['endsAt']),
      durationMinutes: j['durationMinutes'] as int,
      totalPrice: _double(j['totalPrice']),
      subtotal: _double(j['subtotal'] ?? j['totalPrice']),
      discount: _double(j['discount'] ?? 0),
      couponCode: j['couponCode'] as String?,
      vehicleId: vehicle['id'] as String,
      makeId: vehicle['makeId'] as String?,
      vehicle: '${vehicle['make']} ${vehicle['model']}',
      plateNumber: vehicle['plateNumber'] as String,
      serviceArea: location['serviceArea'] as String,
      addressLabel: location['label'] as String?,
      latitude: _double(location['latitude']),
      longitude: _double(location['longitude']),
      lines: _list(j['lines']).map(BookingLine.fromJson).toList(),
      notes: j['notes'] as String?,
      canChange: j['canChange'] as bool? ?? false,
      changeDeadline: _date(j['changeDeadline']),
      onTheWayAt: _dateOrNull(j['onTheWayAt']),
      arrivedAt: _dateOrNull(j['arrivedAt']),
      serviceStartedAt: _dateOrNull(j['serviceStartedAt']),
      completedAt: _dateOrNull(j['completedAt']),
      cancelledAt: _dateOrNull(j['cancelledAt']),
    );
  }

  final String id;
  final String reference;
  final String groupId;
  final BookingStatus status;
  final bool isPaid;
  final DateTime startsAt;
  final DateTime endsAt;
  final int durationMinutes;
  final double totalPrice;
  final double subtotal;
  final double discount;
  final String? couponCode;
  final String vehicleId;

  /// For the make's logo; null on bookings made before the server kept it.
  final String? makeId;
  final String vehicle;
  final String plateNumber;
  final String serviceArea;
  final String? addressLabel;
  final double latitude;
  final double longitude;
  final List<BookingLine> lines;
  final String? notes;
  final bool canChange;
  final DateTime changeDeadline;
  final DateTime? onTheWayAt;
  final DateTime? arrivedAt;
  final DateTime? serviceStartedAt;
  final DateTime? completedAt;
  final DateTime? cancelledAt;

  String get packageName => lines.where((l) => !l.isExtra).map((l) => l.name).firstOrNull ?? '';

  String? get packageId => lines.where((l) => !l.isExtra).map((l) => l.itemId).firstOrNull;

  List<String> get extraIds => [
    for (final l in lines)
      if (l.isExtra) l.itemId,
  ];

  /// Ratings are accepted for 30 days after completion.
  bool canRateAt(DateTime now) =>
      status == BookingStatus.completed &&
      completedAt != null &&
      now.difference(completedAt!) < const Duration(days: 30);
}

class Photo {
  Photo({required this.id, required this.isAfter, required this.url, required this.capturedAt});

  factory Photo.fromJson(Map<String, dynamic> j) => Photo(
    id: j['id'] as String,
    isAfter: j['kind'] == 'After',
    url: j['url'] as String,
    capturedAt: _date(j['capturedAt']),
  );

  final String id;
  final bool isAfter;

  /// Signed path relative to the API origin; it expires, so load the booking's photos again for fresh links.
  final String url;
  final DateTime capturedAt;
}

class ReceiptLine {
  ReceiptLine(this.name, this.price);

  final String name;
  final double price;
}

class Receipt {
  Receipt({
    required this.number,
    required this.bookingReference,
    required this.amount,
    required this.currency,
    required this.paidAt,
    required this.lines,
    this.collectedBy,
    required this.voided,
  });

  factory Receipt.fromJson(Map<String, dynamic> j) => Receipt(
    number: j['receiptNumber'] as String,
    bookingReference: j['bookingReference'] as String,
    amount: _double(j['amount']),
    currency: j['currency'] as String,
    paidAt: _date(j['paidAt']),
    lines: _list(j['lines']).map((l) => ReceiptLine(l['name'] as String, _double(l['price']))).toList(),
    collectedBy: j['collectedBy'] as String?,
    voided: j['voided'] as bool? ?? false,
  );

  final String number;
  final String bookingReference;
  final double amount;
  final String currency;
  final DateTime paidAt;
  final List<ReceiptLine> lines;
  final String? collectedBy;
  final bool voided;
}

class Rating {
  Rating({required this.score, this.comment, required this.createdAt});

  factory Rating.fromJson(Map<String, dynamic> j) =>
      Rating(score: j['score'] as int, comment: j['comment'] as String?, createdAt: _date(j['createdAt']));

  final int score;
  final String? comment;
  final DateTime createdAt;
}

class AppNotification {
  AppNotification({
    required this.id,
    required this.event,
    required this.title,
    required this.body,
    this.bookingId,
    required this.createdAt,
    this.readAt,
  });

  factory AppNotification.fromJson(Map<String, dynamic> j) => AppNotification(
    id: j['id'] as String,
    event: j['event'] as String,
    title: j['title'] as String,
    body: j['body'] as String,
    bookingId: j['bookingId'] as String?,
    createdAt: _date(j['createdAt']),
    readAt: _dateOrNull(j['readAt']),
  );

  final String id;
  final String event;
  final String title;
  final String body;
  final String? bookingId;
  final DateTime createdAt;
  final DateTime? readAt;

  bool get isRead => readAt != null;
}

class NotificationPage {
  NotificationPage({required this.items, required this.unread});

  factory NotificationPage.fromJson(Map<String, dynamic> j) =>
      NotificationPage(items: _list(j['items']).map(AppNotification.fromJson).toList(), unread: j['unread'] as int);

  final List<AppNotification> items;
  final int unread;
}

class ContactInfo {
  ContactInfo({this.whatsApp, this.phone, this.email, this.website, this.address, this.workingHours, this.message});

  factory ContactInfo.fromJson(Map<String, dynamic> j) => ContactInfo(
    whatsApp: j['whatsApp'] as String?,
    phone: j['phone'] as String?,
    email: j['email'] as String?,
    website: j['website'] as String?,
    address: j['address'] as String?,
    workingHours: j['workingHours'] as String?,
    message: j['message'] as String?,
  );

  final String? whatsApp;
  final String? phone;
  final String? email;
  final String? website;
  final String? address;
  final String? workingHours;
  final String? message;

  bool get isEmpty => [whatsApp, phone, email, website, address, workingHours, message].every((v) => v == null);
}

/// What the customer picked for one vehicle in a checkout.
class BookingItem {
  BookingItem({required this.vehicle, required this.package, required this.extras, required this.slot});

  final Vehicle vehicle;
  final ServicePackage package;
  final List<Extra> extras;
  final Slot slot;

  Map<String, Object?> toJson() => {
    'vehicleId': vehicle.id,
    'packageId': package.id,
    'extraIds': [for (final e in extras) e.id],
    'startsAt': slot.startsAt.toUtc().toIso8601String(),
  };

  Map<String, Object?> toQuoteJson() => {
    'vehicleId': vehicle.id,
    'packageId': package.id,
    'extraIds': [for (final e in extras) e.id],
  };
}

/// A booking location: a saved address, or a pin with optional notes.
class BookingLocation {
  BookingLocation.address(Address this.address) : latitude = address.latitude, longitude = address.longitude;

  BookingLocation.pin(this.latitude, this.longitude) : address = null;

  final Address? address;
  final double latitude;
  final double longitude;

  Map<String, Object?> toJson() =>
      address != null ? {'addressId': address!.id} : {'latitude': latitude, 'longitude': longitude};
}
