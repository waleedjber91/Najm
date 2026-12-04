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

/// Short weekday of a business-time day ("Sat" / "السبت").
String formatWeekday(DateTime day, String locale) => DateFormat.E(locale).format(day);

/// Day and month of a business-time day ("5 Dec").
String formatShortDate(DateTime day, String locale) => DateFormat.MMMd(locale).format(day);

/// Short month of a business-time day ("Dec" / "ديسمبر").
String formatMonthShort(DateTime day, String locale) => DateFormat.MMM(locale).format(day);

/// Day number of a business-time day, in Latin digits ("5").
String formatDayNumber(DateTime day) => '${day.day}';
