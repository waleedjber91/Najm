import 'package:flutter/foundation.dart' show kDebugMode;
import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../config.dart';
import '../widgets/brand_logo.dart';
import '../design/tokens.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/language_switch.dart';
import 'addresses_screen.dart';
import 'book_screen.dart';
import 'booking_screen.dart';
import 'contact_screen.dart';
import 'gallery_screen.dart';
import 'vehicles_screen.dart';

/// Signals that bookings changed (new booking, cancel, …) so every tab reloads.
class BookingChanges extends ChangeNotifier {
  void changed() => notifyListeners();
}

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
    final s = S.of(context);
    await showDialog<void>(
      context: context,
      builder: (context) => AlertDialog(
        icon: Icon(Icons.check_circle, color: Colors.green.shade700, size: 48),
        title: Text(s.booked),
        content: Text(s.bookedHint(bookings.map((b) => b.reference).join(', '))),
        actions: [FilledButton(onPressed: () => Navigator.of(context).pop(), child: Text(s.viewBooking))],
      ),
    );
    if (!mounted) return;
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
          _HomeTab(changes: _changes, onBook: _book, onOpen: _open),
          _BookingsTab(changes: _changes, onOpen: _open, onBook: _book),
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

// ---------- home ----------

class _HomeTab extends StatefulWidget {
  const _HomeTab({required this.changes, required this.onBook, required this.onOpen});

  final BookingChanges changes;
  final Future<void> Function([String? packageId]) onBook;
  final Future<void> Function(String bookingId) onOpen;

  @override
  State<_HomeTab> createState() => _HomeTabState();
}

class _HomeTabState extends State<_HomeTab> {
  Future<List<ServicePackage>>? _packages;
  Future<List<Booking>>? _upcoming;

  @override
  void initState() {
    super.initState();
    widget.changes.addListener(_reloadBookings);
  }

  @override
  void dispose() {
    widget.changes.removeListener(_reloadBookings);
    super.dispose();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    // Reload on language change too (names come translated from the server).
    final api = AppScope.of(context).api;
    _packages = api.packages();
    _upcoming ??= api.bookings();
  }

  void _reloadBookings() => setState(() {
    _upcoming = AppScope.of(context).api.bookings();
  });

  Future<void> _refresh() async {
    final api = AppScope.of(context).api;
    setState(() {
      _packages = api.packages();
      _upcoming = api.bookings();
    });
    await Future.wait([_packages!, _upcoming!]).then((_) {}, onError: (_) {});
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final theme = Theme.of(context);
    return Scaffold(
      appBar: AppBar(
        title: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            const BrandLogo(size: 32, decorative: true),
            const SizedBox(width: 10),
            Text(AppScope.of(context).appName),
          ],
        ),
      ),
      floatingActionButton: FloatingActionButton.extended(
        key: const Key('bookNow'),
        onPressed: widget.onBook,
        icon: const Icon(Icons.local_car_wash),
        label: Text(s.bookNow),
      ),
      body: RefreshIndicator(
        onRefresh: _refresh,
        child: ListView(
          padding: const EdgeInsets.only(bottom: 96),
          children: [
            FutureBuilder(
              future: _upcoming,
              builder: (context, snapshot) {
                final next = snapshot.data?.firstOrNull;
                if (next == null) return const SizedBox.shrink();
                return Padding(
                  padding: const EdgeInsets.fromLTRB(12, 12, 12, 0),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(s.nextBooking, style: theme.textTheme.titleSmall),
                      BookingCard(booking: next, onTap: () => widget.onOpen(next.id)),
                    ],
                  ),
                );
              },
            ),
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 16, 16, 4),
              child: Text(s.ourServices, style: theme.textTheme.titleMedium),
            ),
            FutureBuilder(
              future: _packages,
              builder: (context, snapshot) => AsyncView(
                snapshot: snapshot,
                onRetry: _refresh,
                builder: (packages) => packages.isEmpty
                    ? Padding(
                        padding: const EdgeInsets.all(32),
                        child: Center(child: Text(s.noServices)),
                      )
                    : Column(
                        children: [
                          for (final p in packages) _PackageCard(package: p, onBook: () => widget.onBook(p.id)),
                        ],
                      ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _PackageCard extends StatelessWidget {
  const _PackageCard({required this.package, required this.onBook});

  final ServicePackage package;
  final VoidCallback onBook;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final text = Theme.of(context).textTheme;
    final from = package.fromPrice;
    return Card(
      margin: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onBook,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (package.imageUrl != null)
              Image.network(
                package.imageUrl!,
                height: 140,
                fit: BoxFit.cover,
                errorBuilder: (_, _, _) => const SizedBox.shrink(),
              ),
            Padding(
              padding: const EdgeInsets.all(14),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Expanded(child: Text(package.name, style: text.titleMedium)),
                      if (from != null) Text(s.fromPrice(formatMoney(from)), style: text.titleSmall),
                    ],
                  ),
                  if (package.description != null)
                    Padding(padding: const EdgeInsets.only(top: 4), child: Text(package.description!)),
                  if (package.features.isNotEmpty) ...[
                    const SizedBox(height: 6),
                    for (final f in package.features)
                      Row(
                        children: [
                          Icon(Icons.check, size: 16, color: Colors.green.shade700),
                          const SizedBox(width: 6),
                          Expanded(child: Text(f, style: text.bodySmall)),
                        ],
                      ),
                  ],
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

/// One booking in a list.
class BookingCard extends StatelessWidget {
  const BookingCard({super.key, required this.booking, required this.onTap});

  final Booking booking;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final text = Theme.of(context).textTheme;
    final b = booking;
    return Card(
      margin: const EdgeInsets.symmetric(vertical: 6),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Text(
                      '${formatDay(businessTime(b.startsAt), locale)} · ${formatTime(b.startsAt, locale)}',
                      style: text.titleMedium,
                    ),
                  ),
                  StatusChip(label: s.status(b.status), color: statusColor(context, b.status)),
                ],
              ),
              const SizedBox(height: 4),
              Text(b.packageName, style: text.bodyLarge),
              Text('${b.vehicle} · ${b.plateNumber}', style: text.bodyMedium),
              const SizedBox(height: 4),
              Row(
                children: [
                  Text('${formatMoney(b.totalPrice)} ${s.jod}', style: text.titleSmall),
                  const Spacer(),
                  Text(b.reference, style: text.bodySmall?.copyWith(fontFamily: 'monospace')),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

// ---------- bookings ----------

class _BookingsTab extends StatefulWidget {
  const _BookingsTab({required this.changes, required this.onOpen, required this.onBook});

  final BookingChanges changes;
  final Future<void> Function(String bookingId) onOpen;
  final Future<void> Function([String? packageId]) onBook;

  @override
  State<_BookingsTab> createState() => _BookingsTabState();
}

class _BookingsTabState extends State<_BookingsTab> {
  bool _past = false;
  Future<List<Booking>>? _bookings;

  @override
  void initState() {
    super.initState();
    widget.changes.addListener(_reload);
  }

  @override
  void dispose() {
    widget.changes.removeListener(_reload);
    super.dispose();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _bookings = AppScope.of(context).api.bookings(past: _past);
  }

  void _reload() => setState(() {
    _bookings = AppScope.of(context).api.bookings(past: _past);
  });

  Future<void> _refresh() async {
    _reload();
    await _bookings!.then((_) {}, onError: (_) {});
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(
        title: Text(s.bookings),
        bottom: PreferredSize(
          preferredSize: const Size.fromHeight(56),
          child: Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: SegmentedButton<bool>(
              segments: [
                ButtonSegment(value: false, label: Text(s.upcoming)),
                ButtonSegment(value: true, label: Text(s.past)),
              ],
              selected: {_past},
              onSelectionChanged: (v) {
                _past = v.first;
                _reload();
              },
            ),
          ),
        ),
      ),
      body: FutureBuilder(
        future: _bookings,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: _refresh,
          builder: (bookings) => RefreshIndicator(
            onRefresh: _refresh,
            child: bookings.isEmpty
                ? ListView(
                    children: [
                      Padding(
                        padding: const EdgeInsets.all(48),
                        child: Column(
                          children: [
                            Text(_past ? s.noPast : s.noUpcoming),
                            if (!_past) ...[
                              const SizedBox(height: 12),
                              FilledButton(onPressed: widget.onBook, child: Text(s.bookNow)),
                            ],
                          ],
                        ),
                      ),
                    ],
                  )
                : ListView(
                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
                    children: [for (final b in bookings) BookingCard(booking: b, onTap: () => widget.onOpen(b.id))],
                  ),
          ),
        ),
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
