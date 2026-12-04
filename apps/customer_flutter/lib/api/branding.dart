import 'package:material_ui/material_ui.dart';

/// The product's name, colour and logo, set by an admin (`GET /api/v1/branding`).
class Branding {
  const Branding({
    required this.nameEn,
    required this.nameAr,
    required this.primaryColor,
    this.logoUrl,
    this.defaultLanguage = 'ar',
  });

  /// Used until the server's branding arrives, and when it cannot be loaded. Night navy, the colour the design
  /// is tuned for (admins can set it in Branding).
  static const defaults = Branding(nameEn: 'Najm', nameAr: 'نجم', primaryColor: Color(0xFF0B1F3A));

  factory Branding.fromJson(Map<String, dynamic> j) {
    final name = j['appName'] as Map<String, dynamic>? ?? const {};
    return Branding(
      nameEn: (name['en'] as String?) ?? defaults.nameEn,
      nameAr: (name['ar'] as String?) ?? defaults.nameAr,
      primaryColor: parseColor(j['primaryColor'] as String?) ?? defaults.primaryColor,
      logoUrl: j['logoUrl'] as String?,
      defaultLanguage: j['defaultLanguage'] == 'en' ? 'en' : 'ar',
    );
  }

  final String nameEn;
  final String nameAr;
  final Color primaryColor;
  final String? logoUrl;
  final String defaultLanguage;

  String name(String languageCode) => languageCode == 'en' ? nameEn : nameAr;

  /// `#RRGGBB` → [Color]; null when the text is not a colour.
  static Color? parseColor(String? hex) {
    if (hex == null || !RegExp(r'^#[0-9a-fA-F]{6}$').hasMatch(hex)) return null;
    return Color(0xFF000000 | int.parse(hex.substring(1), radix: 16));
  }
}
