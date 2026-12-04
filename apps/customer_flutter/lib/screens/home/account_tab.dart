import 'package:flutter/foundation.dart' show kDebugMode;
import 'package:material_ui/material_ui.dart';

import '../../api/models.dart';
import '../../app_state.dart';
import '../../config.dart';
import '../../l10n/strings.dart';
import '../../widgets/feedback.dart';
import '../../widgets/language_switch.dart';
import '../../widgets/ui/ui.dart';
import '../addresses_screen.dart';
import '../contact_screen.dart';
import '../gallery_screen.dart';
import '../sign_in_flow.dart';
import '../vehicles_screen.dart';

/// Profile, the customer's cars and places, settings and sign-out.
/// For a guest: a sign-in card, language, Contact Us and the version, without anything under /me.
class AccountTab extends StatefulWidget {
  const AccountTab({super.key, this.guest = false});

  final bool guest;

  @override
  State<AccountTab> createState() => _AccountTabState();
}

class _AccountTabState extends State<AccountTab> {
  Future<Profile>? _me;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (!widget.guest) _me ??= AppScope.of(context).api.me();
  }

  Future<void> _editProfile(Profile me) async {
    final s = S.of(context);
    final name = TextEditingController(text: me.fullName ?? '');
    final email = TextEditingController(text: me.email ?? '');
    final ok = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(s.profile),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            TextField(
              controller: name,
              maxLength: 100,
              decoration: InputDecoration(labelText: s.fullName),
            ),
            const SizedBox(height: Space.s),
            TextField(
              controller: email,
              keyboardType: TextInputType.emailAddress,
              textDirection: TextDirection.ltr,
              decoration: InputDecoration(labelText: s.email),
            ),
          ],
        ),
        actions: [
          TextButton(onPressed: () => Navigator.of(context).pop(false), child: Text(s.cancel)),
          FilledButton(onPressed: () => Navigator.of(context).pop(true), child: Text(s.save)),
        ],
      ),
    );
    final values = (name.text.trim(), email.text.trim());
    name.dispose();
    email.dispose();
    if (ok != true || !mounted) return;
    try {
      final updated = AppScope.of(context).api.updateMe(fullName: values.$1, email: values.$2);
      await updated;
      if (!mounted) return;
      setState(() {
        _me = updated;
      });
      showMessage(context, s.saved);
    } catch (e) {
      if (mounted) showError(context, e);
    }
  }

  void _push(Widget screen) => Navigator.of(context).push(MaterialPageRoute(builder: (_) => screen));

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final state = AppScope.of(context);
    final settings = SettingsGroup(
      title: s.settingsAndHelp,
      children: [
        SettingsRow(icon: Icons.translate, title: s.language, trailing: const LanguageSwitch()),
        SettingsRow(icon: Icons.support_agent, title: s.contactUs, onTap: () => _push(const ContactScreen())),
      ],
    );
    final version = VersionText(onLongPress: kDebugMode ? () => _push(const GalleryScreen()) : null);
    if (widget.guest) {
      return Scaffold(
        appBar: AppBar(title: Text(s.account)),
        body: ListView(
          padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, Space.xl),
          children: [const _GuestCard(), settings, version],
        ),
      );
    }
    return Scaffold(
      appBar: AppBar(title: Text(s.account)),
      body: ListView(
        padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, Space.xl),
        children: [
          FutureBuilder(
            future: _me,
            builder: (context, snapshot) => ProfileHeader(
              profile: snapshot.data,
              onEdit: snapshot.data == null ? null : () => _editProfile(snapshot.data!),
            ),
          ),
          SettingsGroup(
            title: s.myCarsAndPlaces,
            children: [
              SettingsRow(
                icon: Icons.directions_car_outlined,
                title: s.myVehicles,
                onTap: () => _push(const VehiclesScreen()),
              ),
              SettingsRow(
                icon: Icons.place_outlined,
                title: s.myAddresses,
                onTap: () => _push(const AddressesScreen()),
              ),
            ],
          ),
          settings,
          const SizedBox(height: Space.l),
          SettingsGroup(
            children: [SettingsRow(icon: Icons.logout, title: s.signOut, destructive: true, onTap: state.signOut)],
          ),
          version,
        ],
      ),
    );
  }
}

/// The guest's account card: why to sign in, and the button.
class _GuestCard extends StatelessWidget {
  const _GuestCard();

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final palette = context.palette;
    return SurfaceCard(
      gradient: palette.hero,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Container(
                width: 56,
                height: 56,
                decoration: BoxDecoration(color: palette.gold, shape: BoxShape.circle),
                child: Icon(Icons.person_outline, color: palette.onGold),
              ),
              const SizedBox(width: Space.m),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(s.guestAccountTitle, style: context.text.titleLarge!.copyWith(color: Colors.white)),
                    Text(
                      s.guestAccountHint,
                      style: context.text.bodyMedium!.copyWith(color: Colors.white.withValues(alpha: 0.85)),
                    ),
                  ],
                ),
              ),
            ],
          ),
          const SizedBox(height: Space.l),
          PrimaryButton(
            key: const Key('accountSignIn'),
            label: s.signIn,
            icon: Icons.login,
            tone: ButtonTone.gold,
            onPressed: () => requireSignIn(context),
          ),
        ],
      ),
    );
  }
}

/// Avatar with the name's first letter, the name and mobile, and an edit button.
class ProfileHeader extends StatelessWidget {
  const ProfileHeader({super.key, required this.profile, this.onEdit});

  final Profile? profile;
  final VoidCallback? onEdit;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final palette = context.palette;
    final name = profile?.fullName;
    final initial = name == null || name.trim().isEmpty ? null : name.trim().characters.first.toUpperCase();
    return SurfaceCard(
      gradient: palette.hero,
      onTap: onEdit,
      child: Row(
        children: [
          Container(
            width: 56,
            height: 56,
            alignment: Alignment.center,
            decoration: BoxDecoration(color: palette.gold, shape: BoxShape.circle),
            child: initial == null
                ? Icon(Icons.person, color: palette.onGold)
                : Text(initial, style: context.text.headlineSmall!.copyWith(color: palette.onGold)),
          ),
          const SizedBox(width: Space.m),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  name ?? (profile == null ? '…' : s.fullName),
                  style: context.text.titleLarge!.copyWith(color: Colors.white),
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
                if (profile != null)
                  Text(
                    profile!.mobile,
                    textDirection: TextDirection.ltr,
                    textAlign: TextAlign.start,
                    style: context.text.bodyMedium!.copyWith(
                      color: Colors.white.withValues(alpha: 0.85),
                      fontFeatures: tabular,
                    ),
                  ),
              ],
            ),
          ),
          if (onEdit != null)
            IconButton(
              tooltip: s.editProfile,
              onPressed: onEdit,
              icon: const Icon(Icons.edit_outlined, color: Colors.white),
            ),
        ],
      ),
    );
  }
}

/// A titled card of settings rows.
class SettingsGroup extends StatelessWidget {
  const SettingsGroup({super.key, this.title, required this.children});

  final String? title;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      if (title != null)
        Padding(
          padding: const EdgeInsetsDirectional.fromSTEB(Space.xs, Space.xl, Space.xs, Space.s),
          child: Text(title!, style: context.text.labelLarge!.copyWith(color: context.palette.textSecondary)),
        ),
      SurfaceCard(
        padding: const EdgeInsets.symmetric(vertical: Space.xs),
        child: Column(
          children: [
            for (var i = 0; i < children.length; i++) ...[
              if (i > 0) Divider(indent: 64, endIndent: Space.l, color: context.palette.border),
              children[i],
            ],
          ],
        ),
      ),
    ],
  );
}

class SettingsRow extends StatelessWidget {
  const SettingsRow({
    super.key,
    required this.icon,
    required this.title,
    this.onTap,
    this.trailing,
    this.destructive = false,
  });

  final IconData icon;
  final String title;
  final VoidCallback? onTap;
  final Widget? trailing;
  final bool destructive;

  @override
  Widget build(BuildContext context) {
    final color = destructive ? context.colors.error : context.colors.primary;
    return ListTile(
      onTap: onTap,
      leading: IconBadge(icon: icon, color: color, size: 38),
      title: Text(title, style: context.text.titleSmall!.copyWith(color: destructive ? context.colors.error : null)),
      trailing:
          trailing ??
          (onTap == null || destructive
              ? null
              : Icon(Icons.adaptive.arrow_forward, size: 18, color: context.palette.textMuted)),
    );
  }
}

/// The app version; a long press opens the component gallery in debug builds.
class VersionText extends StatelessWidget {
  const VersionText({super.key, this.onLongPress});

  final VoidCallback? onLongPress;

  @override
  Widget build(BuildContext context) => GestureDetector(
    onLongPress: onLongPress,
    child: Padding(
      padding: const EdgeInsets.all(Space.xl),
      child: Text(
        S.of(context).version(AppConfig.version),
        key: const Key('version'),
        textAlign: TextAlign.center,
        style: context.text.labelSmall,
      ),
    ),
  );
}
