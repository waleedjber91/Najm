import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import 'book_screen.dart';
import 'booking_success_screen.dart';
import 'booking_screen.dart';
import 'home/account_tab.dart';
import 'home/booking_changes.dart';
import 'home/bookings_tab.dart';
import 'home/home_tab.dart';
import 'home/notifications_tab.dart';
import 'package_details_screen.dart';
import 'sign_in_flow.dart';

/// The app shell. Signed out it is the guest Home: only the Home and Account tabs, and booking asks to sign in.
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
  bool? _signedIn;
  int? _expiries;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final state = AppScope.of(context);
    if (_signedIn != null && _signedIn != state.signedIn) {
      // Signed in or out: the tabs change, so start again on Home.
      _tab = 0;
      _unread = 0;
    }
    if (_expiries != null && state.expiries > _expiries!) {
      // The session ended by itself: back to the guest Home, and say why.
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (!mounted) return;
        Navigator.of(context).popUntil((route) => route.isFirst);
        showMessage(context, S.of(context).sessionExpired);
      });
    }
    _signedIn = state.signedIn;
    _expiries = state.expiries;
  }

  @override
  void dispose() {
    _changes.dispose();
    super.dispose();
  }

  void _select(int i) {
    setState(() {
      _tab = i;
    });
    if (i == 2 && AppScope.of(context).signedIn) _notifications.currentState?.refresh();
  }

  /// Runs the checkout, then shows the new booking.
  Future<void> _book([String? packageId]) async {
    if (!await requireSignIn(context) || !mounted) return;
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

  /// The service's page; its "Book this package" continues to the checkout with it chosen.
  Future<void> _details(ServicePackage package) async {
    final book = await Navigator.of(context)
        .push<bool>(MaterialPageRoute(builder: (_) => PackageDetailsScreen(package: package)));
    if (book == true && mounted) await _book(package.id);
  }

  Future<void> _open(String bookingId) async {
    await Navigator.of(context).push(MaterialPageRoute(builder: (_) => BookingScreen(bookingId: bookingId)));
    _changes.changed();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final guest = !AppScope.of(context).signedIn;
    final home = HomeTab(
      key: ValueKey('home-$guest'),
      guest: guest,
      changes: _changes,
      onBook: _book,
      onDetails: _details,
      onOpen: _open,
    );
    final account = AccountTab(key: ValueKey('account-$guest'), guest: guest);
    final homeDestination = NavigationDestination(
      icon: const Icon(Icons.home_outlined),
      selectedIcon: const Icon(Icons.home),
      label: s.home,
    );
    final accountDestination = NavigationDestination(icon: const Icon(Icons.person_outline), label: s.account);
    if (guest) {
      // Guests have no bookings or notifications yet, so those tabs are hidden.
      return Scaffold(
        body: IndexedStack(index: _tab.clamp(0, 1), children: [home, account]),
        bottomNavigationBar: NavigationBar(
          selectedIndex: _tab.clamp(0, 1),
          onDestinationSelected: _select,
          destinations: [homeDestination, accountDestination],
        ),
      );
    }
    return Scaffold(
      body: IndexedStack(
        index: _tab,
        children: [
          home,
          BookingsTab(changes: _changes, onOpen: _open, onBook: _book),
          NotificationsTab(
            key: _notifications,
            onOpen: _open,
            onUnreadChanged: (n) => setState(() {
              _unread = n;
            }),
          ),
          account,
        ],
      ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tab,
        onDestinationSelected: _select,
        destinations: [
          homeDestination,
          NavigationDestination(icon: const Icon(Icons.event_note_outlined), label: s.bookings),
          NavigationDestination(
            icon: Badge(
              isLabelVisible: _unread > 0,
              label: Text(_unread > 99 ? '99+' : '$_unread'),
              child: const Icon(Icons.notifications_outlined),
            ),
            label: s.notifications,
          ),
          accountDestination,
        ],
      ),
    );
  }
}
