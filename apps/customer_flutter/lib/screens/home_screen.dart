import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../l10n/strings.dart';
import 'book_screen.dart';
import 'booking_success_screen.dart';
import 'booking_screen.dart';
import 'home/account_tab.dart';
import 'home/booking_changes.dart';
import 'home/bookings_tab.dart';
import 'home/home_tab.dart';
import 'home/notifications_tab.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _tab = 0;
  int _unread = 0;
  final _changes = BookingChanges();
  final _notifications = GlobalKey<NotificationsTabState>();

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
          NotificationsTab(
            key: _notifications,
            onOpen: _open,
            onUnreadChanged: (n) => setState(() {
              _unread = n;
            }),
          ),
          const AccountTab(),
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
