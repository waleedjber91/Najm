import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../device.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/ui/ui.dart';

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
    final palette = context.palette;
    return Scaffold(
      appBar: AppBar(title: Text(s.contactUs)),
      body: FutureBuilder(
        future: _contact,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: () => setState(() {
            _contact = AppScope.of(context).api.contact();
          }),
          builder: (c) {
            if (c.isEmpty) return EmptyState(icon: Icons.support_agent, title: s.noContact);
            final channels = [
              if (c.whatsApp != null)
                (Icons.forum_outlined, s.whatsapp, palette.success, () => Device.whatsapp(c.whatsApp!)),
              if (c.phone != null) (Icons.call_outlined, s.call, context.colors.primary, () => Device.call(c.phone!)),
              if (c.email != null) (Icons.mail_outline, s.emailUs, palette.info, () => Device.email(c.email!)),
            ];
            return ListView(
              padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, Space.xl),
              children: [
                SurfaceCard(
                  gradient: palette.hero,
                  child: Row(
                    children: [
                      const Icon(Icons.support_agent, color: Colors.white, size: 36),
                      const SizedBox(width: Space.m),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(s.contactHint, style: context.text.titleMedium!.copyWith(color: Colors.white)),
                            if (c.message != null)
                              Text(
                                c.message!,
                                style: context.text.bodyMedium!.copyWith(color: Colors.white.withValues(alpha: 0.85)),
                              ),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
                if (channels.isNotEmpty) ...[
                  const SizedBox(height: Space.l),
                  Row(
                    children: [
                      for (var i = 0; i < channels.length; i++) ...[
                        if (i > 0) const SizedBox(width: Space.m),
                        Expanded(
                          child: SurfaceCard(
                            onTap: channels[i].$4,
                            padding: const EdgeInsets.symmetric(vertical: Space.l, horizontal: Space.s),
                            child: Column(
                              children: [
                                IconBadge(icon: channels[i].$1, color: channels[i].$3, size: 52),
                                const SizedBox(height: Space.s),
                                Text(channels[i].$2, style: context.text.titleSmall, textAlign: TextAlign.center),
                              ],
                            ),
                          ),
                        ),
                      ],
                    ],
                  ),
                ],
                const SizedBox(height: Space.l),
                SurfaceCard(
                  padding: const EdgeInsets.symmetric(vertical: Space.xs),
                  child: Column(
                    children: [
                      if (c.whatsApp != null)
                        _tile(
                          Icons.forum_outlined,
                          s.whatsapp,
                          c.whatsApp!,
                          () => Device.whatsapp(c.whatsApp!),
                          ltr: true,
                        ),
                      if (c.phone != null)
                        _tile(Icons.call_outlined, s.call, c.phone!, () => Device.call(c.phone!), ltr: true),
                      if (c.email != null)
                        _tile(Icons.mail_outline, s.email, c.email!, () => Device.email(c.email!), ltr: true),
                      if (c.website != null)
                        _tile(Icons.language, s.website, c.website!, () => Device.open(c.website!), ltr: true),
                      if (c.address != null) _tile(Icons.place_outlined, s.address, c.address!, null),
                      if (c.workingHours != null) _tile(Icons.schedule, s.workingHours, c.workingHours!, null),
                    ],
                  ),
                ),
              ],
            );
          },
        ),
      ),
    );
  }

  Widget _tile(IconData icon, String title, String value, VoidCallback? onTap, {bool ltr = false}) => ListTile(
    leading: IconBadge(icon: icon, size: 38),
    title: Text(title, style: context.text.labelMedium!.copyWith(color: context.palette.textSecondary)),
    subtitle: Text(
      value,
      textDirection: ltr ? TextDirection.ltr : null,
      textAlign: TextAlign.start,
      style: context.text.titleSmall,
    ),
    trailing: onTap == null ? null : Icon(Icons.open_in_new, size: 18, color: context.palette.textMuted),
    onTap: onTap,
  );
}
