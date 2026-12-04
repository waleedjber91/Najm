import 'package:material_ui/material_ui.dart';

import '../api/models.dart';

/// App texts in Arabic (default) and English. Server errors arrive already translated.
class S {
  const S(this.ar);

  final bool ar;

  static S of(BuildContext context) => S(Localizations.localeOf(context).languageCode == 'ar');

  String _(String arabic, String english) => ar ? arabic : english;

  String get refresh => _('تحديث', 'Refresh');
  String get previousDay => _('اليوم السابق', 'Previous day');
  String get nextDay => _('اليوم التالي', 'Next day');

  String appTitle(String name) => _('$name - الموظف', '$name Employee');

  // sign-in
  String get signInTitle => _('تسجيل دخول الموظف', 'Employee sign-in');
  String get mobile => _('رقم الموبايل', 'Mobile number');
  String get mobileHint => _('07XXXXXXXX', '07XXXXXXXX');
  String get sendCode => _('إرسال الرمز', 'Send code');
  String codeSentTo(String mobile) =>
      _('أرسلنا رمز التحقق عبر واتساب إلى $mobile', 'We sent a code on WhatsApp to $mobile');
  String get code => _('رمز التحقق', 'Verification code');
  String get verify => _('دخول', 'Sign in');
  String get changeNumber => _('تغيير الرقم', 'Change number');
  String get signOut => _('تسجيل الخروج', 'Sign out');
  String get notAnEmployee => _('هذا الحساب ليس حساب موظف', 'This account is not an employee account');

  // navigation
  String get jobs => _('المهام', 'Jobs');
  String get shifts => _('الدوام', 'Shifts');
  String get account => _('حسابي', 'Account');
  String get language => _('اللغة', 'Language');
  String get notifications => _('الإشعارات', 'Notifications');
  String get noNotifications => _('لا توجد إشعارات', 'No notifications yet');
  String get markAllRead => _('تعليم الكل كمقروء', 'Mark all as read');

  // jobs list
  String get today => _('اليوم', 'Today');
  String get noJobs => _('لا توجد مهام في هذا اليوم', 'No jobs on this day');
  String get noShifts => _('لا يوجد دوام في الأسبوعين القادمين', 'No shifts in the next two weeks');
  String get needsAttention => _('بانتظار الإدارة', 'Waiting for operations');
  String get paid => _('مدفوع', 'Paid');
  String get unpaid => _('غير مدفوع', 'Unpaid');

  String status(JobStatus s) => switch (s) {
    JobStatus.confirmed => _('مؤكد', 'Confirmed'),
    JobStatus.onTheWay => _('في الطريق', 'On the way'),
    JobStatus.arrived => _('وصل', 'Arrived'),
    JobStatus.serviceStarted => _('قيد التنفيذ', 'In service'),
    JobStatus.completed => _('مكتمل', 'Completed'),
    JobStatus.cancelled => _('ملغى', 'Cancelled'),
    JobStatus.customerUnavailable => _('العميل غير متاح', 'Customer unavailable'),
  };

  // job
  String get customer => _('العميل', 'Customer');
  String get contactLater =>
      _('تظهر بيانات العميل قبل الموعد بقليل', 'Customer contact appears shortly before the job');
  String get call => _('اتصال', 'Call');
  String get whatsapp => _('واتساب', 'WhatsApp');
  String get navigate => _('الملاحة', 'Navigate');
  String get location => _('الموقع', 'Location');
  String get vehicle => _('المركبة', 'Vehicle');
  String get services => _('الخدمات', 'Services');
  String get total => _('المجموع', 'Total');
  String get notes => _('ملاحظات', 'Notes');
  String get attentionBlocked => _(
    'هذه المهمة بانتظار قرار الإدارة ولا يمكن البدء بها الآن',
    'Operations is reviewing this job; it cannot be started now',
  );

  String addressPart(String key) => switch (key) {
    'label' => _('الاسم', 'Label'),
    'street' => _('الشارع', 'Street'),
    'buildingNumber' => _('رقم البناية', 'Building'),
    'floor' => _('الطابق', 'Floor'),
    'apartment' => _('الشقة', 'Apartment'),
    'landmark' => _('معلم قريب', 'Landmark'),
    'accessInstructions' => _('تعليمات الوصول', 'Access'),
    'gateCode' => _('رمز البوابة', 'Gate code'),
    'parkingDetails' => _('الاصطفاف', 'Parking'),
    _ => _('ملاحظات', 'Notes'),
  };

  // steps
  String get setOff => _('أنا في الطريق', "I'm on the way");
  String setOffFrom(String time) => _('يمكنك الانطلاق من الساعة $time', 'You can set off from $time');
  String get arrived => _('وصلت', "I've arrived");
  String get startService => _('بدء الخدمة', 'Start service');
  String get complete => _('إنهاء الخدمة', 'Complete service');
  String get customerUnavailable => _('العميل غير متاح', 'Customer unavailable');
  String get customerUnavailableReason => _('ما الذي حدث؟', 'What happened?');
  String get confirm => _('تأكيد', 'Confirm');
  String get cancel => _('إلغاء', 'Cancel');
  String get retry => _('إعادة المحاولة', 'Retry');
  String get gettingLocation => _('جاري تحديد موقعك…', 'Getting your location…');
  String get locationOff => _('فعّل خدمات الموقع للمتابعة', 'Turn on location services to continue');
  String get locationDenied => _('اسمح للتطبيق بالوصول إلى الموقع من الإعدادات', 'Allow location access in Settings');
  String get openSettings => _('الإعدادات', 'Settings');
  String arrivalOk(int meters) => _('تم تأكيد الوصول (على بعد $meters م)', 'Arrival confirmed ($meters m away)');
  String get arrivalOverridden => _('أكدت الإدارة الوصول', 'Arrival confirmed by operations');
  String get finished => _('انتهت هذه المهمة', 'This job has ended');

  // photos
  String get beforePhotos => _('صور قبل الخدمة', 'Before photos');
  String get afterPhotos => _('صور بعد الخدمة', 'After photos');
  String photosCount(int have, int min) => _('$have من $min على الأقل', '$have of at least $min');
  String get takePhoto => _('التقاط صورة', 'Take photo');
  String get uploading => _('جاري الرفع…', 'Uploading…');
  String get deletePhoto => _('حذف الصورة', 'Delete photo');
  String get photosNeeded => _('التقط الصور المطلوبة أولاً', 'Take the required photos first');
  String get cameraDenied => _('اسمح للتطبيق باستخدام الكاميرا من الإعدادات', 'Allow camera access in Settings');
  String get cameraUnavailable => _('الكاميرا غير متاحة على هذا الجهاز', 'The camera is not available on this device');

  // cash
  String get cash => _('الدفع نقداً', 'Cash payment');
  String get collectCash => _('استلام المبلغ نقداً', 'Collect cash');
  String amountDue(String amount) => _('المبلغ المستحق $amount دينار', 'Amount due $amount JOD');
  String confirmCash(String amount) =>
      _('هل استلمت $amount دينار نقداً من العميل؟', 'Did you receive $amount JOD in cash from the customer?');
  String get cashReceived => _('نعم، استلمت المبلغ', 'Yes, I received it');
  String get receipt => _('الإيصال', 'Receipt');
  String get receiptNumber => _('رقم الإيصال', 'Receipt number');
  String get reference => _('رقم الحجز', 'Booking reference');
  String get collectedBy => _('المستلم', 'Collected by');
  String get done => _('تم', 'Done');
  String get cashPaid => _('تم استلام المبلغ', 'Cash collected');

  String get offline => _('تعذر الاتصال بالخادم. تحقق من الإنترنت', 'Cannot reach the server. Check your connection');
  String get somethingWrong => _('حدث خطأ غير متوقع', 'Something went wrong');
  String get jod => _('دينار', 'JOD');
}
