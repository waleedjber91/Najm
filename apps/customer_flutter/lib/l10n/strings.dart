import 'package:material_ui/material_ui.dart';

import '../api/models.dart';

/// App texts in Arabic (default) and English. Server errors and catalog names arrive already translated.
class S {
  const S(this.ar);

  final bool ar;

  static S of(BuildContext context) => S(Localizations.localeOf(context).languageCode == 'ar');

  String _(String arabic, String english) => ar ? arabic : english;

  String get tagline => _('غسيل سيارتك أينما كنت', 'Your car washed wherever you are');

  // common
  String get retry => _('إعادة المحاولة', 'Retry');
  String get save => _('حفظ', 'Save');
  String get cancel => _('إلغاء', 'Cancel');
  String get delete => _('حذف', 'Delete');
  String get edit => _('تعديل', 'Edit');
  String get next => _('التالي', 'Next');
  String get back => _('رجوع', 'Back');
  String get done => _('تم', 'Done');
  String get close => _('إغلاق', 'Close');
  String get optional => _('اختياري', 'Optional');
  String get required => _('مطلوب', 'Required');
  String get jod => _('دينار', 'JOD');
  String get minutes => _('دقيقة', 'min');
  String get makeDefault => _('تعيين كافتراضي', 'Make default');
  String get defaultLabel => _('افتراضي', 'Default');
  String get confirmDelete => _('هل تريد الحذف؟', 'Delete this?');
  String get offline => _('تعذر الاتصال بالخادم. تحقق من الإنترنت', 'Cannot reach the server. Check your connection');
  String get somethingWrong => _('حدث خطأ غير متوقع', 'Something went wrong');
  String get locationOff => _('فعّل خدمات الموقع للمتابعة', 'Turn on location services to continue');
  String get locationDenied => _('اسمح للتطبيق بالوصول إلى الموقع من الإعدادات', 'Allow location access in Settings');

  // sign-in
  String get signInTitle => _('تسجيل الدخول', 'Sign in');
  String get mobile => _('رقم الموبايل', 'Mobile number');
  String get mobileHint => _('07XXXXXXXX', '07XXXXXXXX');
  String get sendCode => _('إرسال الرمز عبر واتساب', 'Send code via WhatsApp');
  String codeSentTo(String mobile) =>
      _('أرسلنا رمز التحقق عبر واتساب إلى $mobile', 'We sent a code on WhatsApp to $mobile');
  String get code => _('رمز التحقق', 'Verification code');
  String get verify => _('دخول', 'Sign in');
  String get changeNumber => _('تغيير الرقم', 'Change number');
  String get signOut => _('تسجيل الخروج', 'Sign out');
  String get mobileLocalHint => _('7X XXX XXXX', '7X XXX XXXX');
  String get whatsappNote => _('سنرسل لك رمزاً من 6 أرقام عبر واتساب', 'We’ll send you a 6-digit code on WhatsApp');
  String get enterCode => _('أدخل رمز التحقق', 'Enter the code');
  String get resend => _('إعادة إرسال الرمز', 'Resend code');
  String resendIn(int seconds) => _('إعادة الإرسال بعد $seconds ث', 'Resend in ${seconds}s');
  String get codeResent => _('أرسلنا رمزاً جديداً', 'We sent a new code');

  // profile setup
  String get welcome => _('أهلاً بك!', 'Welcome!');
  String get welcomeHint => _('كيف نناديك؟', 'What should we call you?');
  String get fullName => _('الاسم', 'Name');
  String get email => _('البريد الإلكتروني', 'Email');
  String get continueLabel => _('متابعة', 'Continue');
  String get skip => _('تخطي', 'Skip');

  // navigation
  String get home => _('الرئيسية', 'Home');
  String get bookings => _('حجوزاتي', 'My bookings');
  String get notifications => _('الإشعارات', 'Notifications');
  String get account => _('حسابي', 'Account');

  // home
  String get bookNow => _('احجز غسيل', 'Book a wash');
  String get ourServices => _('خدماتنا', 'Our services');
  String fromPrice(String price) => _('ابتداءً من $price دينار', 'From $price JOD');
  String get extras => _('إضافات', 'Extras');
  String get noServices => _('لا توجد خدمات متاحة حالياً', 'No services available right now');
  String get nextBooking => _('حجزك القادم', 'Your next booking');
  String greeting(int hour, String? name) {
    final morning = hour < 12;
    if (name == null || name.trim().isEmpty) {
      return morning ? _('صباح الخير', 'Good morning') : _('مساء الخير', 'Good evening');
    }
    final first = name.trim().split(' ').first;
    return morning ? _('صباح الخير، $first', 'Good morning, $first') : _('مساء الخير، $first', 'Good evening, $first');
  }

  String get heroSubtitle =>
      _('نأتي إلى سيارتك أينما كانت، وتدفع نقداً بعد الخدمة', 'We come to your car. Pay cash after the service');
  String get servicesHint => _('اختر الباقة المناسبة لسيارتك', 'Pick the right package for your car');
  String get allServices => _('كل الخدمات', 'All services');
  String get whyUs => _('لماذا نحن؟', 'Why us?');
  String get whyComeToYou => _('نأتي إليك', 'We come to you');
  String get whyComeToYouHint => _('في البيت أو العمل', 'At home or at work');
  String get whyCash => _('الدفع بعد الخدمة', 'Pay after the service');
  String get whyCashHint => _('نقداً عند الانتهاء', 'In cash when it’s done');
  String get whyTeam => _('فريق مدرّب', 'Trained team');
  String get whyTeamHint => _('عناية بكل التفاصيل', 'Care for every detail');
  String get whyEco => _('منتجات آمنة', 'Safe products');
  String get whyEcoHint => _('لطيفة على سيارتك والبيئة', 'Gentle on your car and the planet');

  // vehicles
  String get myVehicles => _('سياراتي', 'My cars');
  String get addVehicle => _('إضافة سيارة', 'Add car');
  String get editVehicle => _('تعديل السيارة', 'Edit car');
  String get noVehicles => _('أضف سيارتك لتتمكن من الحجز', 'Add your car to start booking');
  String get vehicleCategory => _('نوع السيارة', 'Car type');
  String get make => _('الشركة المصنعة', 'Make');
  String get model => _('الموديل', 'Model');
  String get color => _('اللون', 'Color');
  String get year => _('سنة الصنع', 'Year');
  String get plateNumber => _('رقم اللوحة', 'Plate number');
  String get plateHint => _('مثال: 12-34567', 'e.g. 12-34567');
  String get carDetails => _('بيانات السيارة', 'Car details');
  String get more => _('المزيد', 'More');
  String get placeHome => _('المنزل', 'Home');
  String get work => _('العمل', 'Work');
  String get other => _('أخرى', 'Other');
  String get placeDetails => _('تفاصيل المكان', 'Place details');
  String get forTheTeam => _('للفريق', 'For the team');
  String get contactHint => _('نحن هنا للمساعدة', 'We’re here to help');
  String get emailUs => _('راسلنا', 'Email');

  // addresses
  String get myAddresses => _('عناويني', 'My addresses');
  String get addAddress => _('إضافة عنوان', 'Add address');
  String get editAddress => _('تعديل العنوان', 'Edit address');
  String get noAddresses => _('لا توجد عناوين محفوظة', 'No saved addresses');
  String get label => _('اسم العنوان', 'Label');
  String get labelHint => _('مثال: المنزل، العمل', 'e.g. Home, Work');
  String get street => _('الشارع', 'Street');
  String get building => _('رقم البناية', 'Building');
  String get floor => _('الطابق', 'Floor');
  String get apartment => _('الشقة', 'Apartment');
  String get landmark => _('علامة مميزة', 'Landmark');
  String get accessInstructions => _('تعليمات الوصول', 'Access instructions');
  String get gateCode => _('رمز البوابة', 'Gate code');
  String get parking => _('تفاصيل المواقف', 'Parking details');
  String get pickOnMap => _('حدد الموقع على الخريطة', 'Set the location on the map');
  String get moveMapHint =>
      _('حرّك الخريطة لوضع الدبوس على مكان السيارة', 'Move the map to put the pin where the car is');
  String get myLocation => _('موقعي الحالي', 'My location');
  String get useThisLocation => _('استخدم هذا الموقع', 'Use this location');
  String get checkingCoverage => _('جارٍ التحقق من التغطية…', 'Checking coverage…');
  String covered(String area) => _('ضمن منطقة الخدمة: $area', 'We serve this area: $area');
  String get notCovered => _('هذا الموقع خارج مناطق الخدمة حالياً', 'We don’t serve this location yet');
  String get locationSet => _('تم تحديد الموقع', 'Location set');
  String get changeLocation => _('تغيير الموقع', 'Change location');

  // booking flow
  String get whereStep => _('أين السيارة؟', 'Where is the car?');
  String get whatStep => _('السيارات والخدمة', 'Cars and service');
  String get whenStep => _('الموعد', 'Date and time');
  String get reviewStep => _('مراجعة وتأكيد', 'Review and confirm');
  String get savedAddresses => _('العناوين المحفوظة', 'Saved addresses');
  String get pinLocation => _('موقع على الخريطة', 'A location on the map');
  String get chooseCars => _('اختر السيارات', 'Choose the cars');
  String get choosePackage => _('اختر الخدمة', 'Choose a service');
  String get noPackagesForVehicle => _('لا توجد خدمات لهذا النوع من السيارات', 'No services for this car type');
  String get chooseDay => _('اختر اليوم', 'Choose a day');
  String get chooseTime => _('اختر الوقت', 'Choose a time');
  String get noSlots =>
      _('لا توجد مواعيد متاحة في هذا اليوم. جرّب يوماً آخر', 'No times left on this day. Try another day');
  String get sameTimeForAll => _('نفس الوقت لجميع السيارات', 'Same time for all cars');
  String get coupon => _('كود الخصم', 'Coupon code');
  String get apply => _('تطبيق', 'Apply');
  String get remove => _('إزالة', 'Remove');
  String couponApplied(String amount) => _('تم تطبيق خصم $amount دينار', 'Discount of $amount JOD applied');
  String get notes => _('ملاحظات للفريق', 'Notes for the team');
  String get subtotal => _('المجموع', 'Subtotal');
  String get discount => _('الخصم', 'Discount');
  String get total => _('الإجمالي', 'Total');
  String get payCash => _('الدفع نقداً عند انتهاء الخدمة', 'Pay in cash when the service is done');
  String confirmBooking(int count) =>
      count == 1 ? _('تأكيد الحجز', 'Confirm booking') : _('تأكيد حجز $count سيارات', 'Book $count cars');
  String get booked => _('تم الحجز!', 'Booked!');
  String bookedHint(String ref) =>
      _('رقم الحجز $ref. سنرسل لك تذكيراً قبل الموعد.', 'Booking $ref. We’ll remind you before the visit.');
  String get viewBooking => _('عرض الحجز', 'View booking');
  String get stepWhere => _('الموقع', 'Place');
  String get stepWhat => _('الخدمة', 'Service');
  String get stepWhen => _('الموعد', 'Time');
  String get stepReview => _('التأكيد', 'Confirm');
  String stepOf(int step, int total, String name) => _('الخطوة $step من $total: $name', 'Step $step of $total: $name');
  String carsSelected(int n) => ar
      ? (n == 1
            ? 'سيارة واحدة'
            : n == 2
            ? 'سيارتان'
            : '$n سيارات')
      : (n == 1 ? '1 car' : '$n cars');
  String get noLocationYet => _('لم يتم اختيار موقع', 'No location yet');
  String get noTimeYet => _('اختر وقتاً', 'Pick a time');
  String get otherPlace => _('مكان آخر', 'Somewhere else');
  String get pinLocationHint => _('حرّك الخريطة إلى مكان السيارة', 'Move the map to where the car is');
  String get addAddressHint => _('احفظه لحجوزاتك القادمة', 'Save it for next time');
  String get tryAnotherDay => _('جرّب يوماً آخر من الأعلى', 'Try another day above');
  String plusMinutes(int n) => _('+$n د', '+$n min');
  String get cashNote => _('💵 ادفع نقداً للفريق بعد انتهاء الخدمة', '💵 Pay cash to the team after the service');
  String get changeNote => _(
    'يمكنك تغيير الموعد أو الإلغاء مجاناً من صفحة الحجز حتى الموعد المحدد فيها',
    'You can reschedule or cancel for free from the booking page, until the time shown there',
  );
  String get bookingSummary => _('ملخص الحجز', 'Booking summary');
  String get bookedTitle => _('تم تأكيد حجزك', 'Your booking is confirmed');
  String bookedReferences(int n) => n == 1 ? _('رقم الحجز', 'Booking number') : _('أرقام الحجوزات', 'Booking numbers');
  String get backHome => _('العودة للرئيسية', 'Back to home');
  String get today => _('اليوم', 'Today');
  String get tomorrow => _('غداً', 'Tomorrow');

  // bookings
  String get upcoming => _('القادمة', 'Upcoming');
  String get past => _('السابقة', 'Past');
  String get noUpcoming => _('لا توجد حجوزات قادمة', 'No upcoming bookings');
  String get noPast => _('لا توجد حجوزات سابقة', 'No past bookings');
  String get noUpcomingHint => _(
    'احجز غسيلاً وسنأتي إلى سيارتك في الموعد الذي تختاره',
    'Book a wash and we’ll come to your car at the time you choose',
  );
  String get noPastHint =>
      _('ستظهر هنا زياراتك المكتملة وإيصالاتها', 'Your finished visits and receipts will show here');
  String reference(String ref) => _('رقم الحجز $ref', 'Booking $ref');
  String get paid => _('مدفوع', 'Paid');
  String get unpaid => _('الدفع نقداً', 'Cash on completion');
  String get progress => _('حالة الزيارة', 'Visit progress');
  String get details => _('التفاصيل', 'Details');
  String get location => _('الموقع', 'Location');
  String get vehicle => _('السيارة', 'Car');
  String get services => _('الخدمات', 'Services');
  String get photos => _('صور قبل وبعد', 'Before and after');
  String get before => _('قبل', 'Before');
  String get after => _('بعد', 'After');
  String get receipt => _('الإيصال', 'Receipt');
  String receiptNumber(String n) => _('إيصال رقم $n', 'Receipt $n');
  String collectedBy(String name) => _('استلمها $name', 'Collected by $name');
  String get voided => _('ملغى', 'Voided');
  String get cancelBooking => _('إلغاء الحجز', 'Cancel booking');
  String get cancelConfirm => _('هل تريد إلغاء هذا الحجز؟', 'Cancel this booking?');
  String get cancelReason => _('السبب (اختياري)', 'Reason (optional)');
  String get keepBooking => _('إبقاء الحجز', 'Keep booking');
  String get cancelled => _('تم إلغاء الحجز', 'Booking cancelled');
  String get reschedule => _('تغيير الموعد', 'Reschedule');
  String get rescheduled => _('تم تغيير الموعد', 'Booking rescheduled');
  String changeUntil(String at) => _('يمكنك التعديل أو الإلغاء حتى $at', 'You can change or cancel until $at');
  String get changeClosed => _('لتعديل هذا الحجز تواصل معنا', 'To change this booking, contact us');
  String get rescheduleUnavailable =>
      _('تعذر تغيير الموعد من التطبيق. تواصل معنا', 'This booking can’t be rescheduled in the app. Contact us');

  String status(BookingStatus s) => switch (s) {
    BookingStatus.confirmed => _('مؤكد', 'Confirmed'),
    BookingStatus.onTheWay => _('الفريق في الطريق', 'On the way'),
    BookingStatus.arrived => _('وصل الفريق', 'Arrived'),
    BookingStatus.serviceStarted => _('جارٍ الغسيل', 'Washing'),
    BookingStatus.completed => _('مكتمل', 'Completed'),
    BookingStatus.cancelled => _('ملغى', 'Cancelled'),
    BookingStatus.customerUnavailable => _('لم نتمكن من الوصول إليك', 'We couldn’t reach you'),
  };

  // rating
  String get rate => _('قيّم الخدمة', 'Rate the service');
  String stars(int n) => _('$n من 5', '$n out of 5');
  String get rateHint => _('كيف كانت تجربتك؟', 'How was your experience?');
  String get comment => _('تعليق (اختياري)', 'Comment (optional)');
  String get send => _('إرسال', 'Send');
  String get thanksForRating => _('شكراً لتقييمك!', 'Thanks for your rating!');
  String get yourRating => _('تقييمك', 'Your rating');
  String ratingWord(int n) => switch (n) {
    1 => _('سيئة', 'Poor'),
    2 => _('مقبولة', 'Fair'),
    3 => _('جيدة', 'Good'),
    4 => _('جيدة جداً', 'Very good'),
    5 => _('ممتازة!', 'Excellent!'),
    _ => '',
  };
  String photoOf(int n, int total) => _('صورة $n من $total', 'Photo $n of $total');
  String get cash => _('نقداً', 'Cash');
  String get paidOn => _('تاريخ الدفع', 'Paid on');
  String get changeClosedHint => _(
    'انتهى وقت التعديل من التطبيق، وفريقنا جاهز للمساعدة',
    'It’s too late to change this in the app. Our team can help',
  );
  String get bookingDate => _('موعد الزيارة', 'Visit time');

  // notifications
  String get noNotifications => _('لا توجد إشعارات', 'No notifications yet');
  String get markAllRead => _('تعليم الكل كمقروء', 'Mark all as read');
  String get earlier => _('سابقاً', 'Earlier');
  String get noNotificationsHint => _('سنخبرك هنا بكل جديد عن زياراتك', 'We’ll let you know here about your visits');
  String get unread => _('غير مقروء', 'Unread');

  // account
  String get profile => _('الملف الشخصي', 'Profile');
  String get editProfile => _('تعديل الملف الشخصي', 'Edit profile');
  String get myCarsAndPlaces => _('سياراتي وعناويني', 'My cars and places');
  String get settingsAndHelp => _('الإعدادات والمساعدة', 'Settings and help');
  String get language => _('اللغة', 'Language');
  String get contactUs => _('تواصل معنا', 'Contact us');
  String get call => _('اتصال', 'Call');
  String get whatsapp => _('واتساب', 'WhatsApp');
  String get website => _('الموقع الإلكتروني', 'Website');
  String get address => _('العنوان', 'Address');
  String get workingHours => _('ساعات العمل', 'Working hours');
  String get noContact => _('سنضيف بيانات التواصل قريباً', 'Contact details coming soon');
  String get saved => _('تم الحفظ', 'Saved');

  // guests
  String get chooseLanguage => _('اختر لغتك', 'Choose your language');
  String get browseServices => _('تصفّح الخدمات', 'Browse services');
  String get slideComeTitle => _('نأتي إلى سيارتك', 'We come to your car');
  String get slideComeBody => _(
    'في البيت أو العمل، اختر المكان والوقت ونحن نصل إليك',
    'At home or at work: pick the place and time and we come to you',
  );
  String get slideCashTitle => _('ادفع بعد الخدمة', 'Pay after the service');
  String get slideCashBody => _(
    'لا دفع مسبق. ادفع نقداً للفريق بعد أن ترى النتيجة',
    'Nothing to pay upfront. Pay the team in cash once you see the result',
  );
  String get slideTeamTitle => _('فريق مدرّب', 'A trained team');
  String get slideTeamBody => _(
    'فريقنا يعتني بسيارتك بمنتجات آمنة، ويرسل لك صور قبل وبعد',
    'Our team cares for your car with safe products and sends before and after photos',
  );
  String get signInToBook => _('سجّل الدخول لتحجز وتتابع غسيلاتك', 'Sign in to book and track your washes');
  String get checkCoverage => _('هل نخدم منطقتك؟', 'Do we serve your area?');
  String get checkCoverageHint => _('ضع الدبوس على الخريطة لتعرف', 'Drop a pin on the map to find out');
  String get bookThisPackage => _('احجز هذه الباقة', 'Book this package');
  String get whatsIncluded => _('ماذا تشمل؟', 'What’s included');
  String get yourCarType => _('نوع سيارتك', 'Your car type');
  String get notForThisCar => _('غير متوفرة لهذا النوع من السيارات', 'Not available for this car type');
  String get sessionExpired =>
      _('انتهت جلستك. سجّل الدخول مرة أخرى للحجز', 'You were signed out. Sign in again to book');
  String get guestAccountTitle => _('سجّل الدخول إلى حسابك', 'Sign in to your account');
  String get guestAccountHint =>
      _('لحجز الغسيل ومتابعة زياراتك وإيصالاتك', 'To book washes and follow your visits and receipts');
  String get signIn => _('تسجيل الدخول', 'Sign in');

  // design system
  String get bookThis => _('احجز', 'Book');
  String get from => _('ابتداءً من', 'From');
  String get seeAll => _('عرض الكل', 'See all');
  String minutesRange(int from, int to) =>
      from == to ? _('$from دقيقة', '$from min') : _('$from–$to دقيقة', '$from–$to min');
  String featuresCount(int n) => ar
      ? (n == 1
            ? 'ميزة واحدة'
            : n == 2
            ? 'ميزتان'
            : n <= 10
            ? '$n مزايا'
            : '$n ميزة')
      : (n == 1 ? '1 feature' : '$n features');
  String stepShort(BookingStatus s) => switch (s) {
    BookingStatus.confirmed => _('مؤكد', 'Confirmed'),
    BookingStatus.onTheWay => _('في الطريق', 'On the way'),
    BookingStatus.arrived => _('وصل', 'Arrived'),
    BookingStatus.serviceStarted => _('جارٍ الغسيل', 'Washing'),
    BookingStatus.completed => _('اكتمل', 'Done'),
    _ => status(s),
  };
  String trackerLabel(String status, int step, int total) =>
      _('الحالة: $status، الخطوة $step من $total', 'Status: $status, step $step of $total');
  String get cancelledHint => _('لن تتم الزيارة في هذا الموعد', 'This visit will not take place');
  String get unavailableHint => _(
    'حاولنا الوصول إليك في الموعد. تواصل معنا لترتيب زيارة جديدة',
    'We tried to reach you at the visit time. Contact us to arrange a new visit',
  );
  String get componentGallery => _('معرض المكونات', 'Component gallery');
  String get darkMode => _('الوضع الداكن', 'Dark mode');
  String version(String v) => _('الإصدار $v', 'Version $v');
}
