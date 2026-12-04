import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../api/api_client.dart';
import '../api/models.dart';
import '../app_state.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/ui/ui.dart';
import '../widgets/map.dart';
import 'addresses_screen.dart';
import 'vehicles_screen.dart';

/// How many days ahead the app offers (the server's booking horizon is 14 days).
const bookingDays = 14;

/// Checkout in four steps: where → cars and service → day and time → review. Pops the created bookings.
class BookScreen extends StatefulWidget {
  const BookScreen({super.key, this.packageId});

  /// Pre-selects this service for the cars it is offered for (from the home screen).
  final String? packageId;

  @override
  State<BookScreen> createState() => _BookScreenState();
}

/// One car's choices in this checkout.
class _Choice {
  ServicePackage? package;
  final Set<String> extraIds = {};
  Slot? slot;
}

class _BookScreenState extends State<BookScreen> {
  int _step = 0;

  // where
  Future<List<Address>>? _addresses;
  BookingLocation? _location;
  Coverage? _coverage;
  bool _checkingCoverage = false;

  // what
  Future<List<Vehicle>>? _vehicles;
  final Map<String, _Choice> _choices = {}; // selected vehicle id → choices
  final Map<String, Future<(List<ServicePackage>, List<Extra>)>> _catalog = {}; // per vehicle category

  // when
  late DateTime _day = _today();
  final Map<String, Future<Availability>> _availability = {};

  // review
  final _coupon = TextEditingController();
  final _notes = TextEditingController();
  Future<Quote>? _quote;
  String? _appliedCoupon;
  String _idempotencyKey = ApiClient.newIdempotencyKey();
  bool _busy = false;

  List<Vehicle> _allVehicles = const [];

  static DateTime _today() {
    final now = businessNow();
    return DateTime.utc(now.year, now.month, now.day);
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final api = AppScope.of(context).api;
    _addresses ??= api.addresses().then((list) {
      // Start with the default address when there is one.
      if (_location == null && list.isNotEmpty) _selectAddress(list.first);
      return list;
    });
    _vehicles ??= _loadVehicles();
  }

  @override
  void dispose() {
    _coupon.dispose();
    _notes.dispose();
    super.dispose();
  }

  Future<List<Vehicle>> _loadVehicles() => AppScope.of(context).api.vehicles().then((list) {
    _allVehicles = list;
    if (_choices.isEmpty && list.isNotEmpty) {
      final preferred = list.firstWhere((v) => v.isDefault, orElse: () => list.first);
      _choices[preferred.id] = _Choice();
      _preselectPackage(preferred);
    }
    return list;
  });

  Future<(List<ServicePackage>, List<Extra>)> _catalogFor(String vehicleCategoryId) =>
      _catalog[vehicleCategoryId] ??= () async {
        final api = AppScope.of(context).api;
        final results = await Future.wait([
          api.packages(vehicleCategoryId: vehicleCategoryId),
          api.extras(vehicleCategoryId: vehicleCategoryId),
        ]);
        return (results[0] as List<ServicePackage>, results[1] as List<Extra>);
      }();

  Future<void> _preselectPackage(Vehicle vehicle) async {
    if (widget.packageId == null) return;
    final (packages, _) = await _catalogFor(vehicle.category.id);
    final match = packages.where((p) => p.id == widget.packageId).firstOrNull;
    if (match != null && mounted) {
      setState(() {
        _choices[vehicle.id]?.package ??= match;
      });
    }
  }

  // ---------- where ----------

  Future<void> _setLocation(BookingLocation location) async {
    setState(() {
      _location = location;
      _coverage = null;
      _checkingCoverage = true;
      _clearSlots();
    });
    try {
      final coverage = await AppScope.of(context).api.coverage(location.latitude, location.longitude);
      if (mounted && _location == location) {
        setState(() {
          _coverage = coverage;
        });
      }
    } catch (e) {
      if (mounted) showError(context, e);
    } finally {
      if (mounted && _location == location) {
        setState(() {
          _checkingCoverage = false;
        });
      }
    }
  }

  void _selectAddress(Address address) => _setLocation(BookingLocation.address(address));

  Future<void> _pickOnMap() async {
    final current = _location;
    final point = await Navigator.of(context).push<LatLng>(
      MaterialPageRoute(
        builder: (_) => MapPickerScreen(
          initial: current == null ? null : LatLng(current.latitude, current.longitude),
          requireCoverage: true,
        ),
      ),
    );
    if (point != null) await _setLocation(BookingLocation.pin(point.latitude, point.longitude));
  }

  Future<void> _saveNewAddress() async {
    final saved = await Navigator.of(context).push<Address>(MaterialPageRoute(builder: (_) => const AddressForm()));
    if (saved == null || !mounted) return;
    setState(() {
      _addresses = AppScope.of(context).api.addresses();
    });
    _selectAddress(saved);
  }

  // ---------- what ----------

  void _toggleVehicle(Vehicle vehicle, bool selected) {
    setState(() {
      if (selected) {
        _choices[vehicle.id] = _Choice();
        _preselectPackage(vehicle);
      } else {
        _choices.remove(vehicle.id);
      }
      _invalidateQuote();
    });
  }

  Future<void> _addVehicle() async {
    final saved = await Navigator.of(context).push<bool>(MaterialPageRoute(builder: (_) => const VehicleForm()));
    if (saved == true && mounted) {
      setState(() {
        _vehicles = _loadVehicles();
      });
    }
  }

  List<Vehicle> get _selected => [
    for (final v in _allVehicles)
      if (_choices.containsKey(v.id)) v,
  ];

  // ---------- when ----------

  void _clearSlots() {
    for (final c in _choices.values) {
      c.slot = null;
    }
    _availability.clear();
    _invalidateQuote();
  }

  Future<Availability> _availabilityFor(Vehicle vehicle) {
    final choice = _choices[vehicle.id]!;
    final key = '${vehicle.id}|${isoDate(_day)}|${choice.package!.id}|${(choice.extraIds.toList()..sort()).join(',')}';
    return _availability[key] ??= AppScope.of(context).api.availability(
      date: isoDate(_day),
      latitude: _location!.latitude,
      longitude: _location!.longitude,
      vehicleCategoryId: vehicle.category.id,
      packageId: choice.package!.id,
      extraIds: choice.extraIds.toList(),
    );
  }

  void _pickSlot(Vehicle vehicle, Slot slot, Map<String, Availability> loaded) {
    setState(() {
      _choices[vehicle.id]!.slot = slot;
      // Convenience: other cars without a time get the same start when it is free for them too.
      for (final other in _selected.where((v) => v.id != vehicle.id)) {
        final choice = _choices[other.id]!;
        final match = loaded[other.id]?.slots.where((s) => s.startsAt == slot.startsAt).firstOrNull;
        if (choice.slot == null && match != null) choice.slot = match;
      }
      _invalidateQuote();
    });
  }

  // ---------- review ----------

  List<BookingItem> get _items => [
    for (final v in _selected)
      BookingItem(vehicle: v, package: _choices[v.id]!.package!, extras: const [], slot: _choices[v.id]!.slot!),
  ];

  /// Items with their extras resolved from the catalog (for prices and the request).
  Future<List<BookingItem>> _resolvedItems() async => [
    for (final v in _selected)
      BookingItem(
        vehicle: v,
        package: _choices[v.id]!.package!,
        extras: (await _catalogFor(v.category.id)).$2.where((e) => _choices[v.id]!.extraIds.contains(e.id)).toList(),
        slot: _choices[v.id]!.slot!,
      ),
  ];

  void _invalidateQuote() {
    _quote = null;
    _appliedCoupon = null;
  }

  void _loadQuote(String? coupon) {
    final api = AppScope.of(context).api;
    final future = _resolvedItems().then((items) => api.quote(items, coupon));
    setState(() {
      _quote = future;
      _appliedCoupon = coupon;
    });
    if (coupon != null) {
      future.then(
        (_) {},
        onError: (Object e) {
          // A rejected coupon: show why and fall back to the plain price.
          if (!mounted) return;
          showError(context, e);
          _loadQuote(null);
        },
      );
    }
  }

  Future<void> _confirm() async {
    setState(() {
      _busy = true;
    });
    try {
      final items = await _resolvedItems();
      if (!mounted) return;
      final bookings = await AppScope.of(context).api.book(
        location: _location!,
        items: items,
        notes: _notes.text.trim().isEmpty ? null : _notes.text.trim(),
        couponCode: _appliedCoupon,
        idempotencyKey: _idempotencyKey,
      );
      if (mounted) Navigator.of(context).pop(bookings);
    } on ApiException catch (e) {
      // The server answered, so this checkout is settled: a changed retry needs a new key.
      _idempotencyKey = ApiClient.newIdempotencyKey();
      if (!mounted) return;
      showError(context, e);
      if (e.code == 'bookings.slot_unavailable' || e.code == 'bookings.item_unavailable') {
        setState(() {
          _clearSlots();
          _step = 2;
        });
      }
    } catch (e) {
      // Offline: keep the key, so retrying cannot book twice.
      if (mounted) showError(context, e);
    } finally {
      if (mounted) {
        setState(() {
          _busy = false;
        });
      }
    }
  }

  // ---------- layout ----------

  bool get _canContinue => switch (_step) {
    0 => _location != null && (_coverage?.isCovered ?? false),
    1 => _choices.isNotEmpty && _choices.values.every((c) => c.package != null),
    2 => _choices.values.every((c) => c.slot != null),
    _ => !_busy && _quote != null,
  };

  void _next() {
    if (_step == 3) {
      _confirm();
      return;
    }
    setState(() => _step++);
    if (_step == 3 && _quote == null) _loadQuote(null);
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final titles = [s.whereStep, s.whatStep, s.whenStep, s.reviewStep];
    final duration = Motion.of(context, Motion.medium);
    return PopScope(
      canPop: _step == 0,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) setState(() => _step--);
      },
      child: Scaffold(
        appBar: AppBar(
          title: Text(titles[_step]),
          bottom: PreferredSize(
            preferredSize: Size.fromHeight(44 * MediaQuery.textScalerOf(context).scale(1).clamp(1.0, 1.3)),
            child: _StepIndicator(step: _step, names: [s.stepWhere, s.stepWhat, s.stepWhen, s.stepReview]),
          ),
        ),
        body: AnimatedSwitcher(
          duration: duration,
          switchInCurve: Motion.curve,
          transitionBuilder: (child, animation) => FadeTransition(
            opacity: animation,
            child: SlideTransition(
              position: Tween(begin: const Offset(0, 0.02), end: Offset.zero).animate(animation),
              child: child,
            ),
          ),
          child: KeyedSubtree(
            key: ValueKey(_step),
            child: switch (_step) {
              0 => _where(s),
              1 => _what(s),
              2 => _when(s),
              _ => _review(s),
            },
          ),
        ),
        bottomNavigationBar: StickyCtaBar(
          subtitle: _summaryLabel(s),
          title: _summaryValue(s),
          button: PrimaryButton(
            key: const Key('next'),
            expand: false,
            loading: _busy,
            onPressed: _canContinue ? _next : null,
            label: _step == 3 ? s.confirmBooking(_choices.length) : s.next,
            icon: _step == 3 ? Icons.check_circle_outline : null,
          ),
        ),
      ),
    );
  }

  String _summaryLabel(S s) => switch (_step) {
    0 => s.location,
    1 => s.carsSelected(_choices.length),
    2 => formatDay(_day, Localizations.localeOf(context).languageCode),
    _ => s.total,
  };

  Widget _summaryValue(S s) {
    final style = context.text.titleMedium;
    switch (_step) {
      case 0:
        final l = _location;
        return Text(
          l == null ? s.noLocationYet : (l.address?.label ?? _coverage?.areaName ?? s.pinLocation),
          style: style,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
        );
      case 1:
        final prices = [
          for (final v in _selected)
            if (_choices[v.id]?.package != null) _choices[v.id]!.package!.priceFor(v.category.id)?.price ?? 0,
        ];
        return prices.isEmpty ? Text(s.choosePackage, style: style) : PriceText(prices.fold(0, (a, b) => a + b));
      case 2:
        final times = {
          for (final c in _choices.values)
            if (c.slot != null) formatTime(c.slot!.startsAt, Localizations.localeOf(context).languageCode),
        };
        return Text(times.isEmpty ? s.noTimeYet : times.join(' · '), style: style, maxLines: 1);
      default:
        return FutureBuilder(
          future: _quote,
          builder: (context, snapshot) => snapshot.hasData
              ? PriceText(snapshot.data!.total, style: context.text.titleLarge)
              : Text('…', style: style),
        );
    }
  }

  // ---------- where ----------

  Widget _where(S s) => FutureBuilder(
    future: _addresses,
    builder: (context, snapshot) => AsyncView(
      snapshot: snapshot,
      onRetry: () => setState(() {
        _addresses = AppScope.of(context).api.addresses();
      }),
      loading: const Padding(
        padding: EdgeInsets.only(top: Space.l),
        child: SkeletonList(count: 3, itemHeight: 76),
      ),
      builder: (addresses) {
        final location = _location;
        final pinned = location != null && location.address == null;
        return ListView(
          padding: const EdgeInsets.fromLTRB(Space.gutter, Space.l, Space.gutter, Space.xl),
          children: [
            if (addresses.isNotEmpty) ...[
              Text(s.savedAddresses, style: context.text.titleSmall),
              const SizedBox(height: Space.s),
              for (final a in addresses)
                Padding(
                  padding: const EdgeInsets.only(bottom: Space.s),
                  child: SelectableCard(
                    selected: location?.address?.id == a.id,
                    onTap: () => _selectAddress(a),
                    padding: const EdgeInsets.all(Space.m),
                    child: AddressTile.address(a),
                  ),
                ),
              const SizedBox(height: Space.m),
              Text(s.otherPlace, style: context.text.titleSmall),
              const SizedBox(height: Space.s),
            ],
            SelectableCard(
              key: const Key('pinOnMap'),
              selected: pinned,
              onTap: _pickOnMap,
              padding: const EdgeInsets.all(Space.m),
              child: AddressTile(
                label: s.pinLocation,
                summary: pinned ? s.locationSet : s.pinLocationHint,
                icon: Icons.map_outlined,
                trailing: Icon(Icons.adaptive.arrow_forward, size: 18, color: context.palette.textMuted),
              ),
            ),
            const SizedBox(height: Space.s),
            SurfaceCard(
              onTap: _saveNewAddress,
              padding: const EdgeInsets.all(Space.m),
              child: AddressTile(
                label: s.addAddress,
                summary: s.addAddressHint,
                icon: Icons.add_location_alt_outlined,
                trailing: Icon(Icons.add, color: context.colors.primary),
              ),
            ),
            if (location != null) ...[
              const SizedBox(height: Space.l),
              _CoveredMap(location: location, checking: _checkingCoverage, coverage: _coverage),
            ],
          ],
        );
      },
    ),
  );

  // ---------- what ----------

  Widget _what(S s) => FutureBuilder(
    future: _vehicles,
    builder: (context, snapshot) => AsyncView(
      snapshot: snapshot,
      onRetry: () => setState(() {
        _vehicles = _loadVehicles();
      }),
      loading: const Padding(
        padding: EdgeInsets.only(top: Space.l),
        child: SkeletonList(count: 2, itemHeight: 120),
      ),
      builder: (vehicles) => ListView(
        padding: const EdgeInsets.fromLTRB(Space.gutter, Space.l, Space.gutter, Space.xl),
        children: [
          if (vehicles.isEmpty) EmptyState(icon: Icons.directions_car_outlined, title: s.noVehicles, compact: true),
          if (vehicles.length > 1) ...[
            Text(s.chooseCars, style: context.text.titleSmall),
            const SizedBox(height: Space.s),
          ],
          for (final v in vehicles)
            Padding(
              padding: const EdgeInsets.only(bottom: Space.m),
              child: _vehicleCard(s, v, single: vehicles.length == 1),
            ),
          PrimaryButton(label: s.addVehicle, icon: Icons.add, tone: ButtonTone.outlined, onPressed: _addVehicle),
        ],
      ),
    ),
  );

  Widget _vehicleCard(S s, Vehicle vehicle, {required bool single}) {
    final choice = _choices[vehicle.id];
    return SelectableCard(
      multiple: true,
      selected: choice != null,
      onTap: single && choice != null ? null : () => _toggleVehicle(vehicle, choice == null),
      padding: const EdgeInsets.all(Space.m),
      child: AnimatedSize(
        duration: Motion.of(context, Motion.medium),
        curve: Motion.curve,
        alignment: AlignmentDirectional.topStart,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Padding(
              padding: const EdgeInsetsDirectional.only(end: Space.l),
              child: VehicleTile(vehicle: vehicle),
            ),
            if (choice != null)
              FutureBuilder(
                future: _catalogFor(vehicle.category.id),
                builder: (context, snapshot) => Padding(
                  padding: const EdgeInsets.only(top: Space.m),
                  child: AsyncView(
                    snapshot: snapshot,
                    onRetry: () => setState(() => _catalog.remove(vehicle.category.id)),
                    loading: const SkeletonShimmer(child: SkeletonBox(height: 72, radius: Radii.control)),
                    builder: (catalog) => _choicesFor(s, vehicle, choice, catalog),
                  ),
                ),
              ),
          ],
        ),
      ),
    );
  }

  Widget _choicesFor(S s, Vehicle vehicle, _Choice choice, (List<ServicePackage>, List<Extra>) catalog) {
    final (packages, extras) = catalog;
    if (packages.isEmpty) return Text(s.noPackagesForVehicle, style: context.text.bodyMedium);
    final category = vehicle.category.id;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const Divider(),
        const SizedBox(height: Space.m),
        Text(s.choosePackage, style: context.text.labelLarge),
        const SizedBox(height: Space.s),
        for (final p in packages)
          Padding(
            padding: const EdgeInsets.only(bottom: Space.s),
            child: SelectableCard(
              key: Key('package-${vehicle.id}-${p.id}'),
              selected: choice.package?.id == p.id,
              padding: const EdgeInsets.all(Space.m),
              onTap: () => setState(() {
                choice.package = p;
                choice.slot = null;
                _invalidateQuote();
              }),
              child: Row(
                children: [
                  ClipRRect(
                    borderRadius: Radii.smallAll,
                    child: PackageImage(url: p.imageUrl, width: 52, height: 52),
                  ),
                  const SizedBox(width: Space.m),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(p.name, style: context.text.titleSmall),
                        Text(
                          s.minutesRange(
                            p.priceFor(category)?.durationMinutes ?? 0,
                            p.priceFor(category)?.durationMinutes ?? 0,
                          ),
                          style: context.text.bodySmall,
                        ),
                      ],
                    ),
                  ),
                  Padding(
                    padding: const EdgeInsetsDirectional.only(end: Space.l),
                    child: PriceText(p.priceFor(category)?.price ?? 0),
                  ),
                ],
              ),
            ),
          ),
        if (extras.isNotEmpty) ...[
          const SizedBox(height: Space.s),
          Text(s.extras, style: context.text.labelLarge),
          const SizedBox(height: Space.s),
          Wrap(
            spacing: Space.s,
            runSpacing: Space.s,
            children: [
              for (final e in extras)
                FilterChip(
                  label: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Flexible(
                        child: Text(
                          '${e.name} +${formatMoney(e.priceFor(category)?.price ?? 0)}',
                          overflow: TextOverflow.ellipsis,
                        ),
                      ),
                      const SizedBox(width: Space.xs),
                      Text(s.plusMinutes(e.priceFor(category)?.durationMinutes ?? 0), style: context.text.labelSmall),
                    ],
                  ),
                  selected: choice.extraIds.contains(e.id),
                  onSelected: (on) => setState(() {
                    on ? choice.extraIds.add(e.id) : choice.extraIds.remove(e.id);
                    choice.slot = null;
                    _invalidateQuote();
                  }),
                ),
            ],
          ),
        ],
      ],
    );
  }

  // ---------- when ----------

  Widget _when(S s) {
    final selected = _selected;
    return ListView(
      padding: const EdgeInsets.only(top: Space.l, bottom: Space.xl),
      children: [
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
          child: Text(s.chooseDay, style: context.text.titleSmall),
        ),
        const SizedBox(height: Space.s),
        DayStrip(
          first: _today(),
          count: bookingDays,
          selected: _day,
          onSelected: (day) => setState(() {
            _day = day;
            _clearSlots();
          }),
        ),
        const SizedBox(height: Space.m),
        FutureBuilder(
          future: Future.wait([for (final v in selected) _availabilityFor(v)]),
          builder: (context, snapshot) => AsyncView(
            snapshot: snapshot,
            onRetry: () => setState(_availability.clear),
            loading: const Padding(
              padding: EdgeInsets.only(top: Space.s),
              child: SkeletonList(count: 1, itemHeight: 160),
            ),
            builder: (results) {
              final loaded = {for (var i = 0; i < selected.length; i++) selected[i].id: results[i]};
              return Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  for (final v in selected)
                    Section(
                      title: selected.length == 1 ? s.chooseTime : '${v.title} · ${v.plateNumber}',
                      icon: Icons.schedule,
                      child: loaded[v.id]!.slots.isEmpty
                          ? EmptyState(
                              icon: Icons.event_busy,
                              title: s.noSlots,
                              message: s.tryAnotherDay,
                              compact: true,
                            )
                          : SlotGrid(
                              slots: loaded[v.id]!.slots,
                              selected: _choices[v.id]!.slot?.startsAt,
                              keyPrefix: 'slot-${v.id}-',
                              onSelected: (slot) => _pickSlot(v, slot, loaded),
                            ),
                    ),
                ],
              );
            },
          ),
        ),
      ],
    );
  }

  // ---------- review ----------

  Widget _review(S s) {
    final locale = Localizations.localeOf(context).languageCode;
    final location = _location!;
    final palette = context.palette;
    return ListView(
      padding: const EdgeInsets.only(top: Space.s, bottom: Space.xl),
      children: [
        Section(
          title: s.location,
          icon: Icons.place_outlined,
          child: AddressTile(
            label: location.address?.label ?? s.pinLocation,
            summary: [?location.address?.summary, ?_coverage?.areaName].where((x) => x.isNotEmpty).join(' · '),
            icon: location.address == null ? Icons.map_outlined : null,
          ),
        ),
        for (final item in _items)
          Section(
            title: '${item.vehicle.title} · ${item.vehicle.plateNumber}',
            icon: Icons.directions_car_outlined,
            child: FutureBuilder(
              future: _catalogFor(item.vehicle.category.id),
              builder: (context, snapshot) {
                final extras =
                    snapshot.data?.$2.where((e) => _choices[item.vehicle.id]!.extraIds.contains(e.id)) ?? const [];
                final category = item.vehicle.category.id;
                return Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Row(
                      children: [
                        DateBlock(at: item.slot.startsAt, highlight: true),
                        const SizedBox(width: Space.m),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(formatDay(businessTime(item.slot.startsAt), locale), style: context.text.titleSmall),
                              Text(
                                '${formatTime(item.slot.startsAt, locale)} – ${formatTime(item.slot.endsAt, locale)}',
                                style: context.text.bodyMedium!.copyWith(fontFeatures: tabular),
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: Space.m),
                    PriceRow(label: item.package.name, amount: item.package.priceFor(category)?.price ?? 0),
                    for (final e in extras) PriceRow(label: '+ ${e.name}', amount: e.priceFor(category)?.price ?? 0),
                  ],
                );
              },
            ),
          ),
        Section(
          title: s.coupon,
          icon: Icons.local_offer_outlined,
          child: AnimatedSwitcher(
            duration: Motion.of(context, Motion.fast),
            child: _appliedCoupon == null
                ? Row(
                    key: const ValueKey('entry'),
                    children: [
                      Expanded(
                        child: TextField(
                          key: const Key('coupon'),
                          controller: _coupon,
                          textCapitalization: TextCapitalization.characters,
                          textDirection: TextDirection.ltr,
                          decoration: InputDecoration(hintText: s.optional, isDense: true),
                        ),
                      ),
                      const SizedBox(width: Space.s),
                      FilledButton.tonal(
                        style: FilledButton.styleFrom(minimumSize: const Size(72, 48)),
                        onPressed: () {
                          final code = _coupon.text.trim();
                          if (code.isNotEmpty) _loadQuote(code);
                        },
                        child: Text(s.apply),
                      ),
                    ],
                  )
                : Container(
                    key: const ValueKey('applied'),
                    padding: const EdgeInsetsDirectional.only(start: Space.m),
                    decoration: BoxDecoration(
                      color: palette.success.withValues(alpha: 0.1),
                      borderRadius: Radii.controlAll,
                    ),
                    child: Row(
                      children: [
                        Icon(Icons.check_circle, color: palette.success, size: 20),
                        const SizedBox(width: Space.s),
                        Expanded(
                          child: Text(
                            _appliedCoupon!,
                            textDirection: TextDirection.ltr,
                            textAlign: TextAlign.start,
                            style: context.text.titleSmall,
                          ),
                        ),
                        TextButton(onPressed: () => _loadQuote(null), child: Text(s.remove)),
                      ],
                    ),
                  ),
          ),
        ),
        Section(
          title: s.notes,
          icon: Icons.sticky_note_2_outlined,
          child: TextField(
            controller: _notes,
            maxLength: 500,
            maxLines: 2,
            decoration: InputDecoration(hintText: s.optional),
          ),
        ),
        Section(
          title: s.bookingSummary,
          icon: Icons.receipt_long_outlined,
          child: FutureBuilder(
            future: _quote,
            builder: (context, snapshot) => AsyncView(
              snapshot: snapshot,
              onRetry: () => _loadQuote(_appliedCoupon),
              builder: (quote) => Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  if (quote.discount > 0) ...[
                    PriceRow(label: s.subtotal, amount: quote.subtotal),
                    PriceRow(
                      label: '${s.discount} (${quote.couponCode})',
                      amount: -quote.discount,
                      color: palette.success,
                    ),
                    const SizedBox(height: Space.xs),
                    const _DashedDivider(),
                    const SizedBox(height: Space.xs),
                  ],
                  PriceRow(label: s.total, amount: quote.total, total: true),
                ],
              ),
            ),
          ),
        ),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: Space.gutter, vertical: Space.s - 2),
          child: Container(
            padding: const EdgeInsets.all(Space.m + 2),
            decoration: BoxDecoration(
              color: palette.gold.withValues(alpha: 0.16),
              borderRadius: Radii.controlAll,
              border: Border.all(color: palette.gold.withValues(alpha: 0.5)),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(s.cashNote, style: context.text.titleSmall),
                const SizedBox(height: Space.xs),
                Text(s.payCash, style: context.text.bodySmall),
              ],
            ),
          ),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, 0),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Icon(Icons.event_repeat, size: 18, color: palette.textSecondary),
              const SizedBox(width: Space.s),
              Expanded(child: Text(s.changeNote, style: context.text.bodySmall)),
            ],
          ),
        ),
      ],
    );
  }
}

/// The four steps as segments with their names; done and current steps are filled.
class _StepIndicator extends StatelessWidget {
  const _StepIndicator({required this.step, required this.names});

  final int step;
  final List<String> names;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final colors = context.colors;
    final palette = context.palette;
    return Semantics(
      label: s.stepOf(step + 1, names.length, names[step]),
      excludeSemantics: true,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.s),
        child: Row(
          children: [
            for (var i = 0; i < names.length; i++) ...[
              if (i > 0) const SizedBox(width: Space.s),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    AnimatedContainer(
                      duration: Motion.of(context, Motion.medium),
                      height: 4,
                      decoration: BoxDecoration(
                        color: i < step ? palette.success : (i == step ? palette.gold : palette.border),
                        borderRadius: BorderRadius.circular(4),
                      ),
                    ),
                    const SizedBox(height: Space.xs),
                    Text(
                      names[i],
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: context.text.labelSmall!.copyWith(
                        color: i <= step ? colors.onSurface : palette.textMuted,
                        fontWeight: i == step ? FontWeight.w700 : FontWeight.w500,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

/// The chosen place on a rounded map with the coverage result on top.
class _CoveredMap extends StatelessWidget {
  const _CoveredMap({required this.location, required this.checking, required this.coverage});

  final BookingLocation location;
  final bool checking;
  final Coverage? coverage;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final palette = context.palette;
    final covered = coverage?.isCovered ?? false;
    final color = checking || coverage == null
        ? palette.textSecondary
        : (covered ? palette.success : context.colors.error);
    final text = checking || coverage == null
        ? s.checkingCoverage
        : covered
        ? s.covered(coverage!.areaName ?? '')
        : s.notCovered;
    return SurfaceCard(
      padding: EdgeInsets.zero,
      child: Stack(
        children: [
          MapPreview(latitude: location.latitude, longitude: location.longitude, height: 170),
          PositionedDirectional(
            top: Space.m,
            start: Space.m,
            end: Space.m,
            child: Align(
              alignment: AlignmentDirectional.centerStart,
              child: Semantics(
                liveRegion: true,
                child: Container(
                  padding: const EdgeInsets.symmetric(horizontal: Space.m, vertical: Space.s),
                  decoration: BoxDecoration(
                    color: context.colors.surface,
                    borderRadius: BorderRadius.circular(40),
                    boxShadow: palette.softShadow,
                  ),
                  child: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      if (checking)
                        SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2, color: color))
                      else
                        Icon(covered ? Icons.check_circle : Icons.info_outline, size: 18, color: color),
                      const SizedBox(width: Space.s),
                      Flexible(
                        child: Text(text, style: context.text.labelMedium!.copyWith(color: color)),
                      ),
                    ],
                  ),
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _DashedDivider extends StatelessWidget {
  const _DashedDivider();

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, constraints) {
      final count = (constraints.maxWidth / 8).floor();
      return Row(
        children: [
          for (var i = 0; i < count; i++)
            Expanded(
              child: Container(
                height: 1.2,
                margin: const EdgeInsets.symmetric(horizontal: 2),
                color: context.palette.border,
              ),
            ),
        ],
      );
    },
  );
}
