import 'package:flutter/foundation.dart' show kDebugMode;
import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../config.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/language_switch.dart';
import 'addresses_screen.dart';
import 'book_screen.dart';
import 'booking_success_screen.dart';
import 'booking_screen.dart';
import 'contact_screen.dart';
import 'gallery_screen.dart';
import 'home/booking_changes.dart';
import 'home/bookings_tab.dart';
import 'home/home_tab.dart';
import 'vehicles_screen.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _tab = 0;
  int _unread = 0;
  final _changes = BookingChanges();
  final _notifications = GlobalKey<_NotificationsTabState>();

  @override
  void dispose() {
    _changes.dispose();
    super.dispose();
  }

  void _select(int i) {
    setState(() {
      _tab = i;
    });
    if (i == 2) _notifications.currentState?.refresh();
  }

  /// Runs the checkout, then shows the new booking.
  Future<void> _book([String? packageId]) async {
    final bookings = await Navigator.of(context)
        .push<List<Booking>>(MaterialPageRoute(builder: (_) => BookScreen(packageId: packageId)));
    if (bookings == null || bookings.isEmpty || !mounted) return;
    _changes.changed();
    final view = await Navigator.of(
      context,
    ).push<bool>(MaterialPageRoute(fullscreenDialog: true, builder: (_) => BookingSuccessScreen(bookings: bookings)));
    if (!mounted || view != true) return;
    if (bookings.length == 1) {
      await _open(bookings.first.id);
    } else {
      setState(() {
        _tab = 1;
      });
    }
  }

  Future<void> _open(String bookingId) async {
    await Navigator.of(context).push(MaterialPageRoute(builder: (_) => BookingScreen(bookingId: bookingId)));
    _changes.changed();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      body: IndexedStack(
        index: _tab,
        children: [
          HomeTab(changes: _changes, onBook: _book, onOpen: _open),
          BookingsTab(changes: _changes, onOpen: _open, onBook: _book),
          _NotificationsTab(
            key: _notifications,
            onOpen: _open,
            onUnreadChanged: (n) => setState(() {
              _unread = n;
            }),
          ),
          const _AccountTab(),
        ],
      ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tab,
        onDestinationSelected: _select,
        destinations: [
          NavigationDestination(
            icon: const Icon(Icons.home_outlined),
            selectedIcon: const Icon(Icons.home),
            label: s.home,
          ),
          NavigationDestination(icon: const Icon(Icons.event_note_outlined), label: s.bookings),
          NavigationDestination(
            icon: Badge(
              isLabelVisible: _unread > 0,
              label: Text(_unread > 99 ? '99+' : '$_unread'),
              child: const Icon(Icons.notifications_outlined),
            ),
            label: s.notifications,
          ),
          NavigationDestination(icon: const Icon(Icons.person_outline), label: s.account),
        ],
      ),
    );
  }
}

// ---------- notifications ----------

class _NotificationsTab extends StatefulWidget {
  const _NotificationsTab({super.key, required this.onOpen, required this.onUnreadChanged});

  final Future<void> Function(String bookingId) onOpen;
  final ValueChanged<int> onUnreadChanged;

  @override
  State<_NotificationsTab> createState() => _NotificationsTabState();
}

class _NotificationsTabState extends State<_NotificationsTab> {
  Future<NotificationPage>? _page;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _page ??= _fetch();
  }

  Future<NotificationPage> _fetch() async {
    final page = await AppScope.of(context).api.notifications();
    widget.onUnreadChanged(page.unread);
    return page;
  }

  Future<void> refresh() async {
    final next = _fetch();
    setState(() {
      _page = next;
    });
    await next.then((_) {}, onError: (_) {});
  }

  Future<void> _open(AppNotification n) async {
    final api = AppScope.of(context).api;
    if (!n.isRead) {
      try {
        await api.markNotificationRead(n.id);
      } catch (_) {
        // Read state is cosmetic.
      }
    }
    if (n.bookingId != null) await widget.onOpen(n.bookingId!);
    if (mounted) await refresh();
  }

  Future<void> _markAll() async {
    try {
      await AppScope.of(context).api.markAllNotificationsRead();
    } catch (e) {
      if (mounted) showError(context, e);
      return;
    }
    if (mounted) await refresh();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    return Scaffold(
      appBar: AppBar(
        title: Text(s.notifications),
        actions: [IconButton(tooltip: s.markAllRead, icon: const Icon(Icons.done_all), onPressed: _markAll)],
      ),
      body: FutureBuilder(
        future: _page,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: refresh,
          builder: (page) => RefreshIndicator(
            onRefresh: refresh,
            child: page.items.isEmpty
                ? ListView(
                    children: [
                      Padding(
                        padding: const EdgeInsets.all(48),
                        child: Center(child: Text(s.noNotifications)),
                      ),
                    ],
                  )
                : ListView.separated(
                    itemCount: page.items.length,
                    separatorBuilder: (_, _) => const Divider(height: 1),
                    itemBuilder: (context, i) {
                      final n = page.items[i];
                      return ListTile(
                        leading: Icon(
                          _icon(n.event),
                          color: n.isRead ? Colors.grey : Theme.of(context).colorScheme.primary,
                        ),
                        title: Text(
                          n.title,
                          style: TextStyle(fontWeight: n.isRead ? FontWeight.normal : FontWeight.bold),
                        ),
                        subtitle: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(n.body),
                            const SizedBox(height: 2),
                            Text(formatDateTime(n.createdAt, locale), style: Theme.of(context).textTheme.bodySmall),
                          ],
                        ),
                        isThreeLine: true,
                        trailing: n.isRead ? null : const Icon(Icons.circle, size: 10, color: Colors.blue),
                        onTap: () => _open(n),
                      );
                    },
                  ),
          ),
        ),
      ),
    );
  }

  static IconData _icon(String event) => switch (event) {
    'booking.confirmed' => Icons.event_available,
    'booking.rescheduled' => Icons.update,
    'booking.cancelled' => Icons.event_busy,
    'booking.reminder' => Icons.alarm,
    'visit.on_the_way' => Icons.directions_car,
    'visit.arrived' => Icons.place,
    'visit.started' => Icons.local_car_wash,
    'visit.completed' => Icons.star_outline,
    'payment.received' => Icons.receipt_long,
    _ => Icons.notifications_outlined,
  };
}

// ---------- account ----------

class _AccountTab extends StatefulWidget {
  const _AccountTab();

  @override
  State<_AccountTab> createState() => _AccountTabState();
}

class _AccountTabState extends State<_AccountTab> {
  Future<Profile>? _me;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _me ??= AppScope.of(context).api.me();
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
    return Scaffold(
      appBar: AppBar(title: Text(s.account)),
      body: ListView(
        children: [
          FutureBuilder(
            future: _me,
            builder: (context, snapshot) => ListTile(
              leading: const CircleAvatar(child: Icon(Icons.person)),
              title: Text(snapshot.data?.fullName ?? (snapshot.hasData ? s.fullName : '…')),
              subtitle: snapshot.data == null
                  ? null
                  : Text(snapshot.data!.mobile, textDirection: TextDirection.ltr, textAlign: TextAlign.start),
              trailing: snapshot.data == null ? null : const Icon(Icons.edit_outlined),
              onTap: snapshot.data == null ? null : () => _editProfile(snapshot.data!),
            ),
          ),
          const Divider(),
          ListTile(
            leading: const Icon(Icons.directions_car_outlined),
            title: Text(s.myVehicles),
            onTap: () => _push(const VehiclesScreen()),
          ),
          ListTile(
            leading: const Icon(Icons.place_outlined),
            title: Text(s.myAddresses),
            onTap: () => _push(const AddressesScreen()),
          ),
          ListTile(
            leading: const Icon(Icons.support_agent),
            title: Text(s.contactUs),
            onTap: () => _push(const ContactScreen()),
          ),
          ListTile(leading: const Icon(Icons.language), title: Text(s.language), trailing: const LanguageSwitch()),
          const Divider(),
          ListTile(leading: const Icon(Icons.logout), title: Text(s.signOut), onTap: state.signOut),
          GestureDetector(
            onLongPress: kDebugMode ? () => _push(const GalleryScreen()) : null,
            child: Padding(
              padding: const EdgeInsets.all(24),
              child: Text(s.version(AppConfig.version), key: const Key('version'), textAlign: TextAlign.center),
            ),
          ),
        ],
      ),
    );
  }
}
