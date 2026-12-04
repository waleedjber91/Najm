import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/map.dart';
import 'book_screen.dart' show bookingDays;
import 'contact_screen.dart';

Color statusColor(BookingStatus status) => switch (status) {
  BookingStatus.confirmed => Colors.blue,
  BookingStatus.onTheWay => Colors.indigo,
  BookingStatus.arrived => Colors.teal,
  BookingStatus.serviceStarted => Colors.orange.shade800,
  BookingStatus.completed => Colors.green.shade700,
  BookingStatus.cancelled => Colors.grey,
  BookingStatus.customerUnavailable => Colors.red,
};

/// Everything about one booking. Refreshes itself while the visit is under way.
class BookingScreen extends StatefulWidget {
  const BookingScreen({super.key, required this.bookingId});

  final String bookingId;

  @override
  State<BookingScreen> createState() => _BookingScreenState();
}

class _Details {
  _Details(this.booking, this.photos, this.receipt, this.rating);

  final Booking booking;
  final List<Photo> photos;
  final Receipt? receipt;
  final Rating? rating;
}

class _BookingScreenState extends State<BookingScreen> {
  Future<_Details>? _details;
  Timer? _timer;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _details ??= _load();
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  Future<_Details> _load() async {
    final api = AppScope.of(context).api;
    final booking = await api.booking(widget.bookingId);
    final started = booking.arrivedAt != null;
    final results = await Future.wait<Object?>([
      started ? api.photos(booking.id) : Future.value(const <Photo>[]),
      booking.isPaid ? api.receipt(booking.id) : Future.value(null),
      booking.status == BookingStatus.completed ? api.rating(booking.id) : Future.value(null),
    ]);
    // Live progress: poll while the team is on the way or working.
    final live = !booking.status.isFinished && booking.status != BookingStatus.confirmed;
    _timer?.cancel();
    if (live) _timer = Timer(const Duration(seconds: 30), _refresh);
    return _Details(booking, results[0] as List<Photo>, results[1] as Receipt?, results[2] as Rating?);
  }

  Future<void> _refresh() async {
    if (!mounted) return;
    final next = _load();
    setState(() {
      _details = next;
    });
    await next.then((_) {}, onError: (_) {});
  }

  Future<void> _cancel(Booking booking) async {
    final s = S.of(context);
    final reason = TextEditingController();
    final ok = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(s.cancelConfirm),
        content: TextField(
          controller: reason,
          maxLength: 500,
          decoration: InputDecoration(labelText: s.cancelReason),
        ),
        actions: [
          TextButton(onPressed: () => Navigator.of(context).pop(false), child: Text(s.keepBooking)),
          FilledButton(
            style: FilledButton.styleFrom(backgroundColor: Theme.of(context).colorScheme.error),
            onPressed: () => Navigator.of(context).pop(true),
            child: Text(s.cancelBooking),
          ),
        ],
      ),
    );
    final text = reason.text.trim();
    reason.dispose();
    if (ok != true || !mounted) return;
    try {
      await AppScope.of(context).api.cancel(booking.id, text.isEmpty ? null : text);
      if (!mounted) return;
      showMessage(context, s.cancelled);
      await _refresh();
    } catch (e) {
      if (mounted) showError(context, e);
    }
  }

  Future<void> _reschedule(Booking booking) async {
    final s = S.of(context);
    final api = AppScope.of(context).api;
    // Availability needs the car type; it comes from the customer's saved car.
    final vehicle = (await api.vehicles().catchError((_) => <Vehicle>[]))
        .where((v) => v.id == booking.vehicleId)
        .firstOrNull;
    if (!mounted) return;
    if (vehicle == null || booking.packageId == null) {
      showMessage(context, s.rescheduleUnavailable);
      return;
    }
    final changed = await Navigator.of(context).push<bool>(
      MaterialPageRoute(
        builder: (_) => RescheduleScreen(booking: booking, vehicleCategoryId: vehicle.category.id),
      ),
    );
    if (changed == true && mounted) {
      showMessage(context, s.rescheduled);
      await _refresh();
    }
  }

  Future<void> _rate(Booking booking) async {
    final rated = await showModalBottomSheet<bool>(
      context: context,
      isScrollControlled: true,
      builder: (_) => RatingSheet(bookingId: booking.id),
    );
    if (rated == true && mounted) {
      showMessage(context, S.of(context).thanksForRating);
      await _refresh();
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(s.details)),
      body: FutureBuilder(
        future: _details,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: _refresh,
          builder: (d) => RefreshIndicator(onRefresh: _refresh, child: _body(s, d)),
        ),
      ),
    );
  }

  Widget _body(S s, _Details d) {
    final b = d.booking;
    final locale = Localizations.localeOf(context).languageCode;
    final text = Theme.of(context).textTheme;
    return ListView(
      padding: const EdgeInsets.symmetric(vertical: 8),
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 8, 16, 8),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(child: Text(b.packageName, style: text.titleLarge)),
                  StatusChip(label: s.status(b.status), color: statusColor(b.status)),
                ],
              ),
              const SizedBox(height: 4),
              Text(
                '${formatDay(businessTime(b.startsAt), locale)} · ${formatTime(b.startsAt, locale)} – ${formatTime(b.endsAt, locale)}',
                style: text.titleMedium,
              ),
              Text(s.reference(b.reference), style: text.bodySmall),
            ],
          ),
        ),
        if (b.canRateAt(DateTime.now()) && d.rating == null)
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
            child: FilledButton.icon(
              key: const Key('rate'),
              onPressed: () => _rate(b),
              icon: const Icon(Icons.star_outline),
              label: Text(s.rate),
            ),
          ),
        if (b.status != BookingStatus.cancelled)
          Section(
            title: s.progress,
            child: _Progress(booking: b),
          ),
        if (d.rating != null)
          Section(
            title: s.yourRating,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Stars(score: d.rating!.score),
                if (d.rating!.comment != null)
                  Padding(padding: const EdgeInsets.only(top: 4), child: Text(d.rating!.comment!)),
              ],
            ),
          ),
        if (d.photos.isNotEmpty)
          Section(
            title: s.photos,
            child: _Photos(photos: d.photos),
          ),
        Section(
          title: s.services,
          child: Column(
            children: [
              Row(
                children: [
                  const Icon(Icons.directions_car_outlined, size: 18),
                  const SizedBox(width: 6),
                  Expanded(child: Text('${b.vehicle} · ${b.plateNumber}')),
                ],
              ),
              const Divider(),
              for (final line in b.lines) _row(line.name, line.price),
              if (b.discount > 0) ...[
                _row(s.subtotal, b.subtotal),
                _row(
                  '${s.discount}${b.couponCode == null ? '' : ' (${b.couponCode})'}',
                  -b.discount,
                  color: Colors.green.shade700,
                ),
              ],
              const Divider(),
              _row(s.total, b.totalPrice, bold: true),
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: StatusChip(
                  label: b.isPaid ? s.paid : s.unpaid,
                  color: b.isPaid ? Colors.green.shade700 : Colors.grey,
                ),
              ),
            ],
          ),
        ),
        if (d.receipt != null)
          Section(
            title: s.receipt,
            child: _ReceiptView(receipt: d.receipt!),
          ),
        Section(
          title: s.location,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text([?b.addressLabel, b.serviceArea].join(' · ')),
              const SizedBox(height: 8),
              MapPreview(latitude: b.latitude, longitude: b.longitude, height: 120),
            ],
          ),
        ),
        if (b.status == BookingStatus.confirmed)
          Padding(
            padding: const EdgeInsets.all(12),
            child: b.canChange
                ? Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Text(s.changeUntil(formatDateTime(b.changeDeadline, locale)), style: text.bodySmall),
                      const SizedBox(height: 8),
                      Row(
                        children: [
                          Expanded(
                            child: OutlinedButton.icon(
                              key: const Key('reschedule'),
                              onPressed: () => _reschedule(b),
                              icon: const Icon(Icons.edit_calendar_outlined),
                              label: Text(s.reschedule),
                            ),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: OutlinedButton.icon(
                              key: const Key('cancel'),
                              style: OutlinedButton.styleFrom(foregroundColor: Theme.of(context).colorScheme.error),
                              onPressed: () => _cancel(b),
                              icon: const Icon(Icons.close),
                              label: Text(s.cancelBooking),
                            ),
                          ),
                        ],
                      ),
                    ],
                  )
                : TextButton.icon(
                    onPressed: () =>
                        Navigator.of(context).push(MaterialPageRoute(builder: (_) => const ContactScreen())),
                    icon: const Icon(Icons.support_agent),
                    label: Text(s.changeClosed),
                  ),
          ),
      ],
    );
  }

  Widget _row(String label, double amount, {bool bold = false, Color? color}) {
    final style = TextStyle(fontWeight: bold ? FontWeight.bold : null, color: color);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 2),
      child: Row(
        children: [
          Expanded(child: Text(label, style: style)),
          Text('${amount < 0 ? '−' : ''}${formatMoney(amount.abs())} ${S.of(context).jod}', style: style),
        ],
      ),
    );
  }
}

/// Visit steps with the time each one happened.
class _Progress extends StatelessWidget {
  const _Progress({required this.booking});

  final Booking booking;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final b = booking;
    final steps = <(BookingStatus, DateTime?)>[
      (BookingStatus.confirmed, null),
      (BookingStatus.onTheWay, b.onTheWayAt),
      (BookingStatus.arrived, b.arrivedAt),
      (BookingStatus.serviceStarted, b.serviceStartedAt),
      (BookingStatus.completed, b.completedAt),
    ];
    if (b.status == BookingStatus.customerUnavailable) {
      return Row(
        children: [
          Icon(Icons.error_outline, color: statusColor(b.status)),
          const SizedBox(width: 8),
          Expanded(child: Text(s.status(b.status))),
        ],
      );
    }
    return Column(
      children: [
        for (final (status, at) in steps)
          Builder(
            builder: (context) {
              final done = status == BookingStatus.confirmed || at != null;
              final current = status == b.status;
              return ListTile(
                dense: true,
                contentPadding: EdgeInsets.zero,
                leading: Icon(
                  done ? Icons.check_circle : Icons.radio_button_unchecked,
                  color: done ? statusColor(status) : Colors.grey.shade400,
                ),
                title: Text(s.status(status), style: TextStyle(fontWeight: current ? FontWeight.bold : null)),
                trailing: at == null ? null : Text(formatTime(at, locale)),
              );
            },
          ),
      ],
    );
  }
}

class _Photos extends StatelessWidget {
  const _Photos({required this.photos});

  final List<Photo> photos;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final api = AppScope.of(context).api;
    Widget group(String title, List<Photo> list) => list.isEmpty
        ? const SizedBox.shrink()
        : Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(title, style: Theme.of(context).textTheme.labelLarge),
              const SizedBox(height: 6),
              SizedBox(
                height: 96,
                child: ListView.separated(
                  scrollDirection: Axis.horizontal,
                  itemCount: list.length,
                  separatorBuilder: (_, _) => const SizedBox(width: 8),
                  itemBuilder: (context, i) => GestureDetector(
                    onTap: () => showDialog<void>(
                      context: context,
                      builder: (_) => Dialog(child: InteractiveViewer(child: Image.network(api.absolute(list[i].url)))),
                    ),
                    child: ClipRRect(
                      borderRadius: BorderRadius.circular(8),
                      child: Image.network(api.absolute(list[i].url), width: 96, height: 96, fit: BoxFit.cover),
                    ),
                  ),
                ),
              ),
              const SizedBox(height: 8),
            ],
          );
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        group(s.before, photos.where((p) => !p.isAfter).toList()),
        group(s.after, photos.where((p) => p.isAfter).toList()),
      ],
    );
  }
}

class _ReceiptView extends StatelessWidget {
  const _ReceiptView({required this.receipt});

  final Receipt receipt;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final r = receipt;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: Text(s.receiptNumber(r.number), textDirection: TextDirection.ltr, textAlign: TextAlign.start),
            ),
            if (r.voided) StatusChip(label: s.voided, color: Colors.red),
          ],
        ),
        Text(formatDateTime(r.paidAt, locale), style: Theme.of(context).textTheme.bodySmall),
        const Divider(),
        for (final line in r.lines)
          Row(
            children: [
              Expanded(child: Text(line.name)),
              Text('${line.price < 0 ? '−' : ''}${formatMoney(line.price.abs())}'),
            ],
          ),
        const Divider(),
        Row(
          children: [
            Expanded(
              child: Text(s.total, style: const TextStyle(fontWeight: FontWeight.bold)),
            ),
            Text('${formatMoney(r.amount)} ${r.currency}', style: const TextStyle(fontWeight: FontWeight.bold)),
          ],
        ),
        if (r.collectedBy != null) Text(s.collectedBy(r.collectedBy!), style: Theme.of(context).textTheme.bodySmall),
      ],
    );
  }
}

/// Read-only star row.
class Stars extends StatelessWidget {
  const Stars({super.key, required this.score, this.size = 22});

  final int score;
  final double size;

  @override
  Widget build(BuildContext context) => Row(
    mainAxisSize: MainAxisSize.min,
    children: [
      for (var i = 1; i <= 5; i++)
        Icon(i <= score ? Icons.star : Icons.star_border, color: Colors.amber.shade700, size: size),
    ],
  );
}

/// 1–5 stars and an optional comment. Pops `true` when sent.
class RatingSheet extends StatefulWidget {
  const RatingSheet({super.key, required this.bookingId});

  final String bookingId;

  @override
  State<RatingSheet> createState() => _RatingSheetState();
}

class _RatingSheetState extends State<RatingSheet> {
  int _score = 0;
  final _comment = TextEditingController();
  bool _busy = false;

  @override
  void dispose() {
    _comment.dispose();
    super.dispose();
  }

  Future<void> _send() async {
    setState(() {
      _busy = true;
    });
    try {
      final comment = _comment.text.trim();
      await AppScope.of(context).api.rate(widget.bookingId, _score, comment.isEmpty ? null : comment);
      if (mounted) Navigator.of(context).pop(true);
    } catch (e) {
      if (mounted) showError(context, e);
    } finally {
      if (mounted) {
        setState(() {
          _busy = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Padding(
      padding: EdgeInsets.fromLTRB(16, 16, 16, 16 + MediaQuery.viewInsetsOf(context).bottom),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(s.rateHint, style: Theme.of(context).textTheme.titleLarge, textAlign: TextAlign.center),
          const SizedBox(height: 12),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              for (var i = 1; i <= 5; i++)
                IconButton(
                  key: Key('star-$i'),
                  tooltip: S.of(context).stars(i),
                  iconSize: 40,
                  onPressed: () => setState(() {
                    _score = i;
                  }),
                  icon: Icon(i <= _score ? Icons.star : Icons.star_border, color: Colors.amber.shade700),
                ),
            ],
          ),
          const SizedBox(height: 12),
          TextField(
            controller: _comment,
            maxLength: 500,
            maxLines: 3,
            decoration: InputDecoration(labelText: s.comment),
          ),
          const SizedBox(height: 8),
          FilledButton(onPressed: _score == 0 || _busy ? null : _send, child: Text(s.send)),
        ],
      ),
    );
  }
}

/// New time for a confirmed booking, from the same availability the booking flow uses.
class RescheduleScreen extends StatefulWidget {
  const RescheduleScreen({super.key, required this.booking, required this.vehicleCategoryId});

  final Booking booking;
  final String vehicleCategoryId;

  @override
  State<RescheduleScreen> createState() => _RescheduleScreenState();
}

class _RescheduleScreenState extends State<RescheduleScreen> {
  late DateTime _day = DateTime.utc(
    businessTime(widget.booking.startsAt).year,
    businessTime(widget.booking.startsAt).month,
    businessTime(widget.booking.startsAt).day,
  );
  Future<Availability>? _availability;
  Slot? _slot;
  bool _busy = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _availability ??= _load();
  }

  Future<Availability> _load() => AppScope.of(context).api.availability(
    date: isoDate(_day),
    latitude: widget.booking.latitude,
    longitude: widget.booking.longitude,
    vehicleCategoryId: widget.vehicleCategoryId,
    packageId: widget.booking.packageId!,
    extraIds: widget.booking.extraIds,
  );

  Future<void> _save() async {
    setState(() {
      _busy = true;
    });
    try {
      await AppScope.of(context).api.reschedule(widget.booking.id, _slot!.startsAt);
      if (mounted) Navigator.of(context).pop(true);
    } catch (e) {
      if (mounted) {
        showError(context, e);
        setState(() {
          _slot = null;
          _availability = _load();
        });
      }
    } finally {
      if (mounted) {
        setState(() {
          _busy = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final now = businessNow();
    final today = DateTime.utc(now.year, now.month, now.day);
    return Scaffold(
      appBar: AppBar(title: Text(s.reschedule)),
      bottomNavigationBar: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(12),
          child: FilledButton(
            onPressed: _slot == null || _busy ? null : _save,
            style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(48)),
            child: Text(s.save),
          ),
        ),
      ),
      body: ListView(
        padding: const EdgeInsets.symmetric(vertical: 12),
        children: [
          SizedBox(
            height: 64,
            child: ListView.separated(
              padding: const EdgeInsets.symmetric(horizontal: 12),
              scrollDirection: Axis.horizontal,
              itemCount: bookingDays,
              separatorBuilder: (_, _) => const SizedBox(width: 8),
              itemBuilder: (context, i) {
                final day = today.add(Duration(days: i));
                return ChoiceChip(
                  label: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Text(
                        i == 0
                            ? s.today
                            : i == 1
                            ? s.tomorrow
                            : formatWeekday(day, locale),
                      ),
                      Text(formatShortDate(day, locale)),
                    ],
                  ),
                  selected: day == _day,
                  onSelected: (_) => setState(() {
                    _day = day;
                    _slot = null;
                    _availability = _load();
                  }),
                );
              },
            ),
          ),
          FutureBuilder(
            future: _availability,
            builder: (context, snapshot) => AsyncView(
              snapshot: snapshot,
              onRetry: () => setState(() {
                _availability = _load();
              }),
              builder: (availability) {
                final slots = availability.slots.where((x) => x.startsAt != widget.booking.startsAt).toList();
                return Section(
                  title: s.chooseTime,
                  child: slots.isEmpty
                      ? Text(s.noSlots)
                      : Wrap(
                          spacing: 8,
                          runSpacing: 8,
                          children: [
                            for (final slot in slots)
                              ChoiceChip(
                                label: Text(formatTime(slot.startsAt, locale)),
                                selected: _slot?.startsAt == slot.startsAt,
                                onSelected: (_) => setState(() {
                                  _slot = slot;
                                }),
                              ),
                          ],
                        ),
                );
              },
            ),
          ),
        ],
      ),
    );
  }
}
