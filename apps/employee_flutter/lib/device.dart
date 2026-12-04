import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:geolocator/geolocator.dart';
import 'package:image_picker/image_picker.dart';
import 'package:url_launcher/url_launcher.dart';

import 'api/models.dart';
import 'l10n/strings.dart';
import 'widgets/feedback.dart';

/// GPS, camera and other apps.
class Device {
  Device._();

  /// A fresh high-accuracy fix. Throws [UserMessage] when location is off or denied.
  static Future<GpsFix> location(S s) async {
    if (!await Geolocator.isLocationServiceEnabled()) throw UserMessage(s.locationOff);
    var permission = await Geolocator.checkPermission();
    if (permission == LocationPermission.denied) permission = await Geolocator.requestPermission();
    if (permission == LocationPermission.denied || permission == LocationPermission.deniedForever) {
      throw UserMessage(s.locationDenied);
    }
    final position = await Geolocator.getCurrentPosition(
      locationSettings: const LocationSettings(accuracy: LocationAccuracy.best, timeLimit: Duration(seconds: 30)),
    );
    return GpsFix(position.latitude, position.longitude, position.accuracy);
  }

  /// Location for a photo, or null if it cannot be read (photos never wait on GPS).
  static Future<GpsFix?> tryLocation(S s) async {
    try {
      return await location(s);
    } catch (_) {
      return null;
    }
  }

  static final _picker = ImagePicker();

  /// Opens the camera; the gallery is deliberately not offered so photos are taken on site.
  /// Debug builds on a device without a camera (simulators) fall back to the photo library.
  static Future<List<int>?> takePhoto(S s) async {
    Future<XFile?> pick(ImageSource source) => _picker.pickImage(
          source: source,
          maxWidth: 2048,
          maxHeight: 2048,
          imageQuality: 80,
          requestFullMetadata: false,
        );
    XFile? file;
    try {
      if (!_picker.supportsImageSource(ImageSource.camera)) throw PlatformException(code: 'no_available_camera');
      file = await pick(ImageSource.camera);
    } on PlatformException catch (e) {
      if (e.code == 'camera_access_denied') throw UserMessage(s.cameraDenied);
      if (e.code.contains('camera') && kDebugMode) {
        file = await pick(ImageSource.gallery);
      } else if (e.code.contains('camera')) {
        throw UserMessage(s.cameraUnavailable);
      } else {
        rethrow;
      }
    }
    return file?.readAsBytes();
  }

  static Future<void> navigateTo(double latitude, double longitude) => launchUrl(
        Uri.parse('https://www.google.com/maps/dir/?api=1&destination=$latitude,$longitude'),
        mode: LaunchMode.externalApplication,
      );

  static Future<void> call(String mobile) => launchUrl(Uri(scheme: 'tel', path: mobile));

  static Future<void> whatsapp(String mobile) => launchUrl(
        Uri.parse('https://wa.me/${mobile.replaceAll(RegExp(r'[^0-9]'), '')}'),
        mode: LaunchMode.externalApplication,
      );
}
