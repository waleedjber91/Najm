import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../device.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';

/// Contact Us, as configured by admins (empty fields are hidden).
class ContactScreen extends StatefulWidget {
  const ContactScreen({super.key});

  @override
  State<ContactScreen> createState() => _ContactScreenState();
}

class _ContactScreenState extends State<ContactScreen> {
  Future<ContactInfo>? _contact;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _contact ??= AppScope.of(context).api.contact();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(s.contactUs)),
      body: FutureBuilder(
        future: _contact,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: () => setState(() {
            _contact = AppScope.of(context).api.contact();
          }),
          builder: (c) => c.isEmpty
              ? Center(child: Text(s.noContact))
              : ListView(
                  padding: const EdgeInsets.symmetric(vertical: 8),
                  children: [
                    if (c.message != null) Padding(padding: const EdgeInsets.all(16), child: Text(c.message!)),
                    if (c.whatsApp != null)
                      _tile(
                        Icons.chat_outlined,
                        s.whatsapp,
                        c.whatsApp!,
                        () => Device.whatsapp(c.whatsApp!),
                        ltr: true,
                      ),
                    if (c.phone != null)
                      _tile(Icons.phone_outlined, s.call, c.phone!, () => Device.call(c.phone!), ltr: true),
                    if (c.email != null)
                      _tile(Icons.mail_outline, s.email, c.email!, () => Device.email(c.email!), ltr: true),
                    if (c.website != null)
                      _tile(Icons.language, s.website, c.website!, () => Device.open(c.website!), ltr: true),
                    if (c.address != null) _tile(Icons.place_outlined, s.address, c.address!, null),
                    if (c.workingHours != null) _tile(Icons.schedule, s.workingHours, c.workingHours!, null),
                  ],
                ),
        ),
      ),
    );
  }

  Widget _tile(IconData icon, String title, String value, VoidCallback? onTap, {bool ltr = false}) => ListTile(
    leading: Icon(icon),
    title: Text(title),
    subtitle: Text(value, textDirection: ltr ? TextDirection.ltr : null, textAlign: TextAlign.start),
    trailing: onTap == null ? null : const Icon(Icons.open_in_new, size: 18),
    onTap: onTap,
  );
}
