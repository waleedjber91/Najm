import 'package:intl/intl.dart';

import 'config.dart';

/// Wall-clock time in the business time zone. Stored as a UTC [DateTime] whose
/// fields are the local hours and minutes, so the device time zone never applies.
DateTime businessTime(DateTime instant) => instant.toUtc().add(AppConfig.businessOffset);

DateTime businessNow() => businessTime(DateTime.now());

/// `yyyy-MM-dd` of a business-time day.
String isoDate(DateTime day) => DateFormat('yyyy-MM-dd', 'en').format(day);

String formatTime(DateTime instant, String locale) => DateFormat.jm(locale).format(businessTime(instant));

String formatDay(DateTime day, String locale) => DateFormat.MMMEd(locale).format(day);

String formatDateTime(DateTime instant, String locale) =>
    DateFormat.MMMd(locale).add_jm().format(businessTime(instant));

String formatMoney(num amount) => NumberFormat('0.000', 'en').format(amount);
