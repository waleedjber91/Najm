import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../api/api_client.dart';
import '../api/models.dart';
import '../app_state.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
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
    return PopScope(
      canPop: _step == 0,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) setState(() => _step--);
      },
      child: Scaffold(
        appBar: AppBar(
          title: Text(titles[_step]),
          bottom: PreferredSize(
            preferredSize: const Size.fromHeight(4),
            child: LinearProgressIndicator(value: (_step + 1) / titles.length),
          ),
        ),
        body: switch (_step) {
          0 => _where(s),
          1 => _what(s),
          2 => _when(s),
          _ => _review(s),
        },
        bottomNavigationBar: SafeArea(
          child: Padding(
            padding: const EdgeInsets.all(12),
            child: FilledButton(
              key: const Key('next'),
              onPressed: _canContinue ? _next : null,
              style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(48)),
              child: _busy
                  ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2))
                  : Text(_step == 3 ? s.confirmBooking(_choices.length) : s.next),
            ),
          ),
        ),
      ),
    );
  }

  Widget _where(S s) => FutureBuilder(
    future: _addresses,
    builder: (context, snapshot) => AsyncView(
      snapshot: snapshot,
      onRetry: () => setState(() {
        _addresses = AppScope.of(context).api.addresses();
      }),
      builder: (addresses) {
        final location = _location;
        return ListView(
          padding: const EdgeInsets.all(12),
          children: [
            if (addresses.isNotEmpty) ...[
              Text(s.savedAddresses, style: Theme.of(context).textTheme.titleSmall),
              RadioGroup<String>(
                groupValue: location?.address?.id,
                onChanged: (id) => _selectAddress(addresses.firstWhere((a) => a.id == id)),
                child: Column(
                  children: [
                    for (final a in addresses)
                      RadioListTile<String>(
                        value: a.id,
                        title: Text(a.label),
                        subtitle: a.summary.isEmpty ? null : Text(a.summary),
                      ),
                  ],
                ),
              ),
            ],
            ListTile(
              key: const Key('pinOnMap'),
              leading: const Icon(Icons.map_outlined),
              title: Text(s.pinLocation),
              subtitle: location != null && location.address == null ? Text(s.locationSet) : null,
              selected: location != null && location.address == null,
              onTap: _pickOnMap,
            ),
            ListTile(
              leading: const Icon(Icons.add_location_alt_outlined),
              title: Text(s.addAddress),
              onTap: _saveNewAddress,
            ),
            if (location != null) ...[
              const SizedBox(height: 8),
              MapPreview(latitude: location.latitude, longitude: location.longitude),
              const SizedBox(height: 8),
              if (_checkingCoverage)
                Text(s.checkingCoverage)
              else if (_coverage != null)
                Row(
                  children: [
                    Icon(
                      _coverage!.isCovered ? Icons.check_circle : Icons.info_outline,
                      color: _coverage!.isCovered ? Colors.green.shade700 : Theme.of(context).colorScheme.error,
                    ),
                    const SizedBox(width: 8),
                    Expanded(child: Text(_coverage!.isCovered ? s.covered(_coverage!.areaName ?? '') : s.notCovered)),
                  ],
                ),
            ],
          ],
        );
      },
    ),
  );

  Widget _what(S s) => FutureBuilder(
    future: _vehicles,
    builder: (context, snapshot) => AsyncView(
      snapshot: snapshot,
      onRetry: () => setState(() {
        _vehicles = _loadVehicles();
      }),
      builder: (vehicles) => ListView(
        padding: const EdgeInsets.all(12),
        children: [
          if (vehicles.isEmpty) Padding(padding: const EdgeInsets.all(24), child: Text(s.noVehicles)),
          if (vehicles.length > 1) Text(s.chooseCars, style: Theme.of(context).textTheme.titleSmall),
          for (final v in vehicles) _vehicleCard(s, v, single: vehicles.length == 1),
          OutlinedButton.icon(onPressed: _addVehicle, icon: const Icon(Icons.add), label: Text(s.addVehicle)),
        ],
      ),
    ),
  );

  Widget _vehicleCard(S s, Vehicle vehicle, {required bool single}) {
    final choice = _choices[vehicle.id];
    return Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          CheckboxListTile(
            value: choice != null,
            onChanged: single && choice != null ? null : (v) => _toggleVehicle(vehicle, v ?? false),
            title: Text('${vehicle.title} · ${vehicle.plateNumber}'),
            subtitle: Text(vehicle.category.name),
          ),
          if (choice != null)
            FutureBuilder(
              future: _catalogFor(vehicle.category.id),
              builder: (context, snapshot) => Padding(
                padding: const EdgeInsets.fromLTRB(16, 0, 16, 12),
                child: AsyncView(
                  snapshot: snapshot,
                  onRetry: () => setState(() => _catalog.remove(vehicle.category.id)),
                  builder: (catalog) {
                    final (packages, extras) = catalog;
                    if (packages.isEmpty) return Text(s.noPackagesForVehicle);
                    return Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        Text(s.choosePackage, style: Theme.of(context).textTheme.labelLarge),
                        RadioGroup<String>(
                          groupValue: choice.package?.id,
                          onChanged: (id) => setState(() {
                            choice.package = packages.firstWhere((p) => p.id == id);
                            choice.slot = null;
                            _invalidateQuote();
                          }),
                          child: Column(
                            children: [
                              for (final p in packages)
                                RadioListTile<String>(
                                  key: Key('package-${vehicle.id}-${p.id}'),
                                  contentPadding: EdgeInsets.zero,
                                  value: p.id,
                                  title: Text(p.name),
                                  subtitle: Text(
                                    '${formatMoney(p.priceFor(vehicle.category.id)?.price ?? 0)} ${s.jod} · ${p.priceFor(vehicle.category.id)?.durationMinutes ?? 0} ${s.minutes}',
                                  ),
                                ),
                            ],
                          ),
                        ),
                        if (extras.isNotEmpty) ...[
                          Text(s.extras, style: Theme.of(context).textTheme.labelLarge),
                          const SizedBox(height: 4),
                          Wrap(
                            spacing: 8,
                            runSpacing: 4,
                            children: [
                              for (final e in extras)
                                FilterChip(
                                  label: Text('${e.name} +${formatMoney(e.priceFor(vehicle.category.id)?.price ?? 0)}'),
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
                  },
                ),
              ),
            ),
        ],
      ),
    );
  }

  Widget _when(S s) {
    final locale = Localizations.localeOf(context).languageCode;
    final today = _today();
    final selected = _selected;
    return ListView(
      padding: const EdgeInsets.symmetric(vertical: 12),
      children: [
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 12),
          child: Text(s.chooseDay, style: Theme.of(context).textTheme.titleSmall),
        ),
        const SizedBox(height: 8),
        SizedBox(
          height: 64,
          child: ListView.separated(
            padding: const EdgeInsets.symmetric(horizontal: 12),
            scrollDirection: Axis.horizontal,
            itemCount: bookingDays,
            separatorBuilder: (_, _) => const SizedBox(width: 8),
            itemBuilder: (context, i) {
              final day = today.add(Duration(days: i));
              final label = i == 0
                  ? s.today
                  : i == 1
                  ? s.tomorrow
                  : formatWeekday(day, locale);
              return ChoiceChip(
                key: Key('day-$i'),
                label: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [Text(label), Text(formatShortDate(day, locale))],
                ),
                selected: day == _day,
                onSelected: (_) => setState(() {
                  _day = day;
                  _clearSlots();
                }),
              );
            },
          ),
        ),
        const SizedBox(height: 8),
        FutureBuilder(
          future: Future.wait([for (final v in selected) _availabilityFor(v)]),
          builder: (context, snapshot) => AsyncView(
            snapshot: snapshot,
            onRetry: () => setState(_availability.clear),
            builder: (results) {
              final loaded = {for (var i = 0; i < selected.length; i++) selected[i].id: results[i]};
              return Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  for (final v in selected)
                    Section(
                      title: selected.length == 1 ? s.chooseTime : '${v.title} · ${v.plateNumber}',
                      child: loaded[v.id]!.slots.isEmpty
                          ? Text(s.noSlots)
                          : Wrap(
                              spacing: 8,
                              runSpacing: 8,
                              children: [
                                for (final slot in loaded[v.id]!.slots)
                                  ChoiceChip(
                                    key: Key('slot-${v.id}-${slot.startsAt.toIso8601String()}'),
                                    label: Text(formatTime(slot.startsAt, locale)),
                                    selected: _choices[v.id]!.slot?.startsAt == slot.startsAt,
                                    onSelected: (_) => _pickSlot(v, slot, loaded),
                                  ),
                              ],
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

  Widget _review(S s) {
    final locale = Localizations.localeOf(context).languageCode;
    final location = _location!;
    return ListView(
      padding: const EdgeInsets.symmetric(vertical: 8),
      children: [
        Section(title: s.location, child: Text(location.address?.label ?? (_coverage?.areaName ?? s.pinLocation))),
        for (final item in _items)
          Section(
            title: '${item.vehicle.title} · ${item.vehicle.plateNumber}',
            child: FutureBuilder(
              future: _catalogFor(item.vehicle.category.id),
              builder: (context, snapshot) {
                final extras =
                    snapshot.data?.$2.where((e) => _choices[item.vehicle.id]!.extraIds.contains(e.id)) ?? const [];
                final category = item.vehicle.category.id;
                return Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Text(
                      '${formatDay(businessTime(item.slot.startsAt), locale)} · ${formatTime(item.slot.startsAt, locale)}',
                      style: Theme.of(context).textTheme.titleSmall,
                    ),
                    const SizedBox(height: 4),
                    _priceRow(item.package.name, item.package.priceFor(category)?.price ?? 0),
                    for (final e in extras) _priceRow(e.name, e.priceFor(category)?.price ?? 0),
                  ],
                );
              },
            ),
          ),
        Section(
          title: s.coupon,
          child: _appliedCoupon == null
              ? Row(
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
                    const SizedBox(width: 8),
                    FilledButton.tonal(
                      onPressed: () {
                        final code = _coupon.text.trim();
                        if (code.isNotEmpty) _loadQuote(code);
                      },
                      child: Text(s.apply),
                    ),
                  ],
                )
              : Row(
                  children: [
                    const Icon(Icons.local_offer_outlined),
                    const SizedBox(width: 8),
                    Expanded(child: Text(_appliedCoupon!, textDirection: TextDirection.ltr)),
                    TextButton(onPressed: () => _loadQuote(null), child: Text(s.remove)),
                  ],
                ),
        ),
        Section(
          title: s.notes,
          child: TextField(
            controller: _notes,
            maxLength: 500,
            maxLines: 2,
            decoration: InputDecoration(hintText: s.optional),
          ),
        ),
        Section(
          title: s.total,
          child: FutureBuilder(
            future: _quote,
            builder: (context, snapshot) => AsyncView(
              snapshot: snapshot,
              onRetry: () => _loadQuote(_appliedCoupon),
              builder: (quote) => Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  if (quote.discount > 0) ...[
                    _priceRow(s.subtotal, quote.subtotal),
                    _priceRow('${s.discount} (${quote.couponCode})', -quote.discount, color: Colors.green.shade700),
                    const Divider(),
                  ],
                  _priceRow(s.total, quote.total, bold: true),
                  const SizedBox(height: 8),
                  Row(
                    children: [
                      const Icon(Icons.payments_outlined, size: 18),
                      const SizedBox(width: 6),
                      Expanded(child: Text(s.payCash, style: Theme.of(context).textTheme.bodySmall)),
                    ],
                  ),
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }

  Widget _priceRow(String label, double amount, {bool bold = false, Color? color}) {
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
