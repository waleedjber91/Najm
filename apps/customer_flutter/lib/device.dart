import 'package:geolocator/geolocator.dart';
import 'package:url_launcher/url_launcher.dart';

import 'l10n/strings.dart';
import 'widgets/feedback.dart';

/// GPS and other apps (phone, WhatsApp, browser, maps).
class Device {
  Device._();

  /// The phone's current position. Throws [UserMessage] when location is off or denied.
  static Future<({double latitude, double longitude})> location(S s) async {
    if (!await Geolocator.isLocationServiceEnabled()) throw UserMessage(s.locationOff);
    var permission = await Geolocator.checkPermission();
    if (permission == LocationPermission.denied) permission = await Geolocator.requestPermission();
    if (permission == LocationPermission.denied || permission == LocationPermission.deniedForever) {
      throw UserMessage(s.locationDenied);
    }
    final position = await Geolocator.getCurrentPosition(
      locationSettings: const LocationSettings(accuracy: LocationAccuracy.high, timeLimit: Duration(seconds: 20)),
    );
    return (latitude: position.latitude, longitude: position.longitude);
  }

  static Future<void> call(String number) => launchUrl(Uri(scheme: 'tel', path: number));

  static Future<void> whatsapp(String number) => launchUrl(
    Uri.parse('https://wa.me/${number.replaceAll(RegExp(r'[^0-9]'), '')}'),
    mode: LaunchMode.externalApplication,
  );

  static Future<void> email(String address) => launchUrl(Uri(scheme: 'mailto', path: address));

  static Future<void> open(String url) => launchUrl(Uri.parse(url), mode: LaunchMode.externalApplication);
}
