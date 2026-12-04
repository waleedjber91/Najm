import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/brand_logo.dart';
import '../widgets/map.dart';
import '../widgets/ui/ui.dart';
import 'book_screen.dart' show bookingDays;
import 'contact_screen.dart';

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
          loading: const Padding(
            padding: EdgeInsets.only(top: Space.s),
            child: SkeletonList(count: 4, itemHeight: 120),
          ),
          builder: (d) => RefreshIndicator(onRefresh: _refresh, child: _body(s, d)),
        ),
      ),
    );
  }

  Widget _body(S s, _Details d) {
    final b = d.booking;
    final locale = Localizations.localeOf(context).languageCode;
    final palette = context.palette;
    return ListView(
      padding: const EdgeInsets.only(top: Space.s, bottom: Space.xxl),
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.s - 2),
          child: SurfaceCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(child: Text(b.packageName, style: context.text.titleLarge)),
                    const SizedBox(width: Space.s),
                    Flexible(
                      child: StatusChip(label: s.status(b.status), color: statusColor(context, b.status)),
                    ),
                  ],
                ),
                const SizedBox(height: Space.m),
                Row(
                  children: [
                    DateBlock(at: b.startsAt, highlight: !b.status.isFinished),
                    const SizedBox(width: Space.m),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(formatDay(businessTime(b.startsAt), locale), style: context.text.titleSmall),
                          Text(
                            '${formatTime(b.startsAt, locale)} – ${formatTime(b.endsAt, locale)}',
                            style: context.text.bodyMedium!.copyWith(fontFeatures: tabular),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: Space.m),
                Text(s.reference(b.reference), style: context.text.bodySmall),
              ],
            ),
          ),
        ),
        if (b.canRateAt(DateTime.now()) && d.rating == null)
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter, vertical: Space.s - 2),
            child: PrimaryButton(
              key: const Key('rate'),
              tone: ButtonTone.gold,
              icon: Icons.star_rounded,
              label: s.rate,
              onPressed: () => _rate(b),
            ),
          ),
        Section(
          title: s.progress,
          icon: Icons.route_outlined,
          child: StatusTracker(booking: b),
        ),
        if (d.rating != null)
          Section(
            title: s.yourRating,
            icon: Icons.star_outline_rounded,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Stars(score: d.rating!.score, size: 26),
                    const SizedBox(width: Space.s),
                    Text(s.ratingWord(d.rating!.score), style: context.text.titleSmall),
                  ],
                ),
                if (d.rating!.comment != null)
                  Padding(
                    padding: const EdgeInsets.only(top: Space.s),
                    child: Text('“${d.rating!.comment!}”', style: context.text.bodyMedium),
                  ),
              ],
            ),
          ),
        if (d.photos.isNotEmpty)
          Section(
            title: s.photos,
            icon: Icons.photo_library_outlined,
            child: _Photos(photos: d.photos),
          ),
        Section(
          title: s.services,
          icon: Icons.local_car_wash_outlined,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                children: [
                  const IconBadge(icon: Icons.directions_car_filled_outlined, size: 40),
                  const SizedBox(width: Space.m),
                  Expanded(child: Text(b.vehicle, style: context.text.titleSmall)),
                  PlateBox(b.plateNumber),
                ],
              ),
              const SizedBox(height: Space.m),
              for (final line in b.lines)
                PriceRow(label: line.isExtra ? '+ ${line.name}' : line.name, amount: line.price),
              if (b.discount > 0) ...[
                PriceRow(label: s.subtotal, amount: b.subtotal),
                PriceRow(
                  label: '${s.discount}${b.couponCode == null ? '' : ' (${b.couponCode})'}',
                  amount: -b.discount,
                  color: palette.success,
                ),
              ],
              const SizedBox(height: Space.xs),
              const DashedDivider(),
              const SizedBox(height: Space.xs),
              PriceRow(label: s.total, amount: b.totalPrice, total: true),
              const SizedBox(height: Space.s),
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: StatusChip(
                  label: b.isPaid ? s.paid : s.unpaid,
                  color: b.isPaid ? palette.success : palette.textSecondary,
                  icon: b.isPaid ? Icons.check_circle : Icons.payments_outlined,
                ),
              ),
            ],
          ),
        ),
        if (d.receipt != null)
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter, vertical: Space.s - 2),
            child: _ReceiptView(receipt: d.receipt!),
          ),
        Section(
          title: s.location,
          icon: Icons.place_outlined,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              AddressTile(
                label: b.addressLabel ?? b.serviceArea,
                summary: b.addressLabel == null ? null : b.serviceArea,
              ),
              const SizedBox(height: Space.m),
              MapPreview(latitude: b.latitude, longitude: b.longitude, height: 140),
            ],
          ),
        ),
        if (b.status == BookingStatus.confirmed)
          Padding(
            padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, 0),
            child: b.canChange
                ? Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Row(
                        children: [
                          Icon(Icons.info_outline, size: 18, color: palette.textSecondary),
                          const SizedBox(width: Space.s),
                          Expanded(
                            child: Text(
                              s.changeUntil(formatDateTime(b.changeDeadline, locale)),
                              style: context.text.bodySmall,
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: Space.m),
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
                          const SizedBox(width: Space.m),
                          Expanded(
                            child: OutlinedButton.icon(
                              key: const Key('cancel'),
                              style: OutlinedButton.styleFrom(
                                foregroundColor: context.colors.error,
                                side: BorderSide(color: context.colors.error.withValues(alpha: 0.4), width: 1.5),
                              ),
                              onPressed: () => _cancel(b),
                              icon: const Icon(Icons.close),
                              label: Text(s.cancelBooking),
                            ),
                          ),
                        ],
                      ),
                    ],
                  )
                : SurfaceCard(
                    onTap: () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => const ContactScreen())),
                    child: Row(
                      children: [
                        IconBadge(icon: Icons.support_agent, color: palette.info),
                        const SizedBox(width: Space.m),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(s.changeClosed, style: context.text.titleSmall),
                              Text(s.changeClosedHint, style: context.text.bodySmall),
                            ],
                          ),
                        ),
                        Icon(Icons.adaptive.arrow_forward, size: 18, color: palette.textMuted),
                      ],
                    ),
                  ),
          ),
      ],
    );
  }
}

/// Before and after photos as a grid; tapping one opens a full-screen viewer.
class _Photos extends StatelessWidget {
  const _Photos({required this.photos});

  final List<Photo> photos;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final api = AppScope.of(context).api;
    final ordered = [...photos.where((p) => !p.isAfter), ...photos.where((p) => p.isAfter)];
    void open(int index) => Navigator.of(context).push(
      MaterialPageRoute(
        fullscreenDialog: true,
        builder: (_) => _PhotoViewer(urls: [for (final p in ordered) api.absolute(p.url)], initial: index),
      ),
    );
    Widget group(String title, bool after) {
      final list = [
        for (var i = 0; i < ordered.length; i++)
          if (ordered[i].isAfter == after) i,
      ];
      if (list.isEmpty) return const SizedBox.shrink();
      return Padding(
        padding: const EdgeInsets.only(bottom: Space.m),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            StatusChip(label: title, color: after ? context.palette.success : context.palette.textSecondary),
            const SizedBox(height: Space.s),
            GridView.count(
              crossAxisCount: 3,
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              mainAxisSpacing: Space.s,
              crossAxisSpacing: Space.s,
              children: [
                for (final i in list)
                  Semantics(
                    button: true,
                    label: s.photoOf(i + 1, ordered.length),
                    excludeSemantics: true,
                    child: GestureDetector(
                      onTap: () => open(i),
                      child: Hero(
                        tag: 'photo-${ordered[i].id}',
                        child: ClipRRect(
                          borderRadius: Radii.controlAll,
                          child: PackageImage(url: api.absolute(ordered[i].url), icon: Icons.photo_outlined),
                        ),
                      ),
                    ),
                  ),
              ],
            ),
          ],
        ),
      );
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [group(s.before, false), group(s.after, true)],
    );
  }
}

class _PhotoViewer extends StatefulWidget {
  const _PhotoViewer({required this.urls, required this.initial});

  final List<String> urls;
  final int initial;

  @override
  State<_PhotoViewer> createState() => _PhotoViewerState();
}

class _PhotoViewerState extends State<_PhotoViewer> {
  late final _pages = PageController(initialPage: widget.initial);
  late int _index = widget.initial;

  @override
  void dispose() {
    _pages.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      backgroundColor: Colors.black,
      appBar: AppBar(
        backgroundColor: Colors.black,
        foregroundColor: Colors.white,
        title: Text(s.photoOf(_index + 1, widget.urls.length), style: const TextStyle(color: Colors.white)),
      ),
      body: PageView.builder(
        controller: _pages,
        itemCount: widget.urls.length,
        onPageChanged: (i) => setState(() => _index = i),
        itemBuilder: (context, i) => InteractiveViewer(
          maxScale: 4,
          child: Center(
            child: PackageImage(url: widget.urls[i], icon: Icons.photo_outlined),
          ),
        ),
      ),
    );
  }
}

/// The cash receipt as a paper-style card: logo, number, lines, dashed rule, amount, how and when paid.
class _ReceiptView extends StatelessWidget {
  const _ReceiptView({required this.receipt});

  final Receipt receipt;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final palette = context.palette;
    final r = receipt;
    return SurfaceCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              const BrandLogo(size: 36, decorative: true),
              const SizedBox(width: Space.m),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(s.receipt, style: context.text.titleMedium),
                    Text(
                      s.receiptNumber(r.number),
                      textDirection: TextDirection.ltr,
                      textAlign: TextAlign.start,
                      style: context.text.bodySmall!.copyWith(fontFeatures: tabular),
                    ),
                  ],
                ),
              ),
              if (r.voided) StatusChip(label: s.voided, color: context.colors.error),
            ],
          ),
          const SizedBox(height: Space.m),
          const DashedDivider(),
          const SizedBox(height: Space.s),
          for (final line in r.lines) PriceRow(label: line.name, amount: line.price),
          const SizedBox(height: Space.s),
          const DashedDivider(),
          const SizedBox(height: Space.s),
          PriceRow(label: s.total, amount: r.amount, total: true),
          const SizedBox(height: Space.s),
          Wrap(
            spacing: Space.s,
            runSpacing: Space.xs,
            children: [
              StatusChip(label: s.cash, color: palette.success, icon: Icons.payments_outlined),
              StatusChip(label: formatDateTime(r.paidAt, locale), color: palette.textSecondary, icon: Icons.schedule),
              StatusChip(label: r.bookingReference, color: palette.textSecondary, icon: Icons.tag),
            ],
          ),
          if (r.collectedBy != null) ...[
            const SizedBox(height: Space.s),
            Text(s.collectedBy(r.collectedBy!), style: context.text.bodySmall),
          ],
        ],
      ),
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
        Icon(i <= score ? Icons.star_rounded : Icons.star_outline_rounded, color: context.palette.gold, size: size),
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
    final palette = context.palette;
    return Padding(
      padding: EdgeInsets.fromLTRB(Space.xl, 0, Space.xl, Space.xl + MediaQuery.viewInsetsOf(context).bottom),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(s.rateHint, style: context.text.titleLarge, textAlign: TextAlign.center),
          const SizedBox(height: Space.l),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              for (var i = 1; i <= 5; i++)
                IconButton(
                  key: Key('star-$i'),
                  tooltip: S.of(context).stars(i),
                  iconSize: 44,
                  onPressed: () => setState(() {
                    _score = i;
                  }),
                  icon: AnimatedScale(
                    scale: i <= _score ? 1.12 : 1,
                    duration: Motion.of(context, Motion.fast),
                    child: Icon(
                      i <= _score ? Icons.star_rounded : Icons.star_outline_rounded,
                      color: i <= _score ? palette.gold : palette.textMuted,
                    ),
                  ),
                ),
            ],
          ),
          SizedBox(
            height: 24,
            child: Text(
              s.ratingWord(_score),
              textAlign: TextAlign.center,
              style: context.text.titleSmall!.copyWith(color: palette.textSecondary),
            ),
          ),
          const SizedBox(height: Space.m),
          TextField(
            controller: _comment,
            maxLength: 500,
            maxLines: 3,
            decoration: InputDecoration(labelText: s.comment),
          ),
          const SizedBox(height: Space.s),
          PrimaryButton(label: s.send, loading: _busy, onPressed: _score == 0 ? null : _send),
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
      bottomNavigationBar: StickyCtaBar(
        subtitle: formatDay(_day, locale),
        title: Text(_slot == null ? s.noTimeYet : formatTime(_slot!.startsAt, locale), style: context.text.titleMedium),
        button: PrimaryButton(label: s.save, expand: false, loading: _busy, onPressed: _slot == null ? null : _save),
      ),
      body: ListView(
        padding: const EdgeInsets.only(top: Space.l, bottom: Space.xl),
        children: [
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
            child: Text(s.chooseDay, style: context.text.titleSmall),
          ),
          const SizedBox(height: Space.s),
          DayStrip(
            first: today,
            count: bookingDays,
            selected: _day,
            onSelected: (day) => setState(() {
              _day = day;
              _slot = null;
              _availability = _load();
            }),
          ),
          const SizedBox(height: Space.m),
          FutureBuilder(
            future: _availability,
            builder: (context, snapshot) => AsyncView(
              snapshot: snapshot,
              onRetry: () => setState(() {
                _availability = _load();
              }),
              loading: const SkeletonList(count: 1, itemHeight: 160),
              builder: (availability) {
                final slots = availability.slots.where((x) => x.startsAt != widget.booking.startsAt).toList();
                return Section(
                  title: s.chooseTime,
                  icon: Icons.schedule,
                  child: slots.isEmpty
                      ? EmptyState(icon: Icons.event_busy, title: s.noSlots, message: s.tryAnotherDay, compact: true)
                      : SlotGrid(
                          slots: slots,
                          selected: _slot?.startsAt,
                          keyPrefix: 'slot-${widget.booking.id}-',
                          onSelected: (slot) => setState(() {
                            _slot = slot;
                          }),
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
