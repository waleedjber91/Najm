import 'package:material_ui/material_ui.dart';

import '../../api/models.dart';
import '../../app_state.dart';
import '../../format.dart';
import '../../l10n/strings.dart';
import '../../widgets/feedback.dart';
import '../../widgets/ui/ui.dart';
import 'booking_changes.dart';

/// One booking in a list: date block, service, time, car and plate, status, payment and total.
class BookingCard extends StatelessWidget {
  const BookingCard({super.key, required this.booking, required this.onTap});

  final Booking booking;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final palette = context.palette;
    final b = booking;
    final faded = b.status == BookingStatus.cancelled;
    return SurfaceCard(
      onTap: onTap,
      padding: const EdgeInsets.all(Space.m + 2),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Opacity(
                opacity: faded ? 0.5 : 1,
                child: DateBlock(at: b.startsAt),
              ),
              const SizedBox(width: Space.m),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(b.packageName, style: context.text.titleMedium, maxLines: 1, overflow: TextOverflow.ellipsis),
                    Text(
                      '${formatWeekday(businessTime(b.startsAt), locale)} · ${formatTime(b.startsAt, locale)}',
                      style: context.text.bodyMedium!.copyWith(color: palette.textSecondary, fontFeatures: tabular),
                    ),
                    const SizedBox(height: Space.xs),
                    Wrap(
                      spacing: Space.s,
                      runSpacing: Space.xs,
                      crossAxisAlignment: WrapCrossAlignment.center,
                      children: [
                        Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            MakeLogo(makeId: b.makeId, size: 22),
                            const SizedBox(width: Space.xs + 2),
                            Flexible(child: Text(b.vehicle, style: context.text.bodySmall)),
                          ],
                        ),
                        PlateBox(b.plateNumber, dense: true),
                      ],
                    ),
                  ],
                ),
              ),
              const SizedBox(width: Space.s),
              Flexible(
                child: StatusChip(label: s.status(b.status), color: statusColor(context, b.status)),
              ),
            ],
          ),
          const SizedBox(height: Space.m),
          Divider(color: palette.border),
          const SizedBox(height: Space.s),
          Row(
            children: [
              StatusChip(
                label: b.isPaid ? s.paid : s.unpaid,
                color: b.isPaid ? palette.success : palette.textSecondary,
                icon: b.isPaid ? Icons.check_circle : Icons.payments_outlined,
              ),
              const Spacer(),
              PriceText(b.totalPrice),
            ],
          ),
        ],
      ),
    );
  }
}

/// Upcoming and past bookings.
class BookingsTab extends StatefulWidget {
  const BookingsTab({super.key, required this.changes, required this.onOpen, required this.onBook});

  final BookingChanges changes;
  final Future<void> Function(String bookingId) onOpen;
  final Future<void> Function([String? packageId]) onBook;

  @override
  State<BookingsTab> createState() => _BookingsTabState();
}

class _BookingsTabState extends State<BookingsTab> {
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
          preferredSize: Size.fromHeight(60 * MediaQuery.textScalerOf(context).scale(1).clamp(1.0, 1.3)),
          child: Padding(
            padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.m),
            child: SizedBox(
              width: double.infinity,
              child: SegmentedButton<bool>(
                showSelectedIcon: false,
                segments: [
                  ButtonSegment(value: false, label: Text(s.upcoming), icon: const Icon(Icons.event_outlined)),
                  ButtonSegment(value: true, label: Text(s.past), icon: const Icon(Icons.history)),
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
      ),
      body: FutureBuilder(
        future: _bookings,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: _refresh,
          loading: const Padding(
            padding: EdgeInsets.only(top: Space.s),
            child: SkeletonList(count: 3, itemHeight: 132),
          ),
          builder: (bookings) => RefreshIndicator(
            onRefresh: _refresh,
            child: bookings.isEmpty
                ? ListView(
                    children: [
                      EmptyState(
                        icon: _past ? Icons.history : Icons.event_available_outlined,
                        title: _past ? s.noPast : s.noUpcoming,
                        message: _past ? s.noPastHint : s.noUpcomingHint,
                        actionLabel: _past ? null : s.bookNow,
                        onAction: _past ? null : widget.onBook,
                      ),
                    ],
                  )
                : ListView.separated(
                    padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, Space.xl),
                    itemCount: bookings.length,
                    separatorBuilder: (_, _) => const SizedBox(height: Space.m),
                    itemBuilder: (context, i) =>
                        BookingCard(booking: bookings[i], onTap: () => widget.onOpen(bookings[i].id)),
                  ),
          ),
        ),
      ),
    );
  }
}
