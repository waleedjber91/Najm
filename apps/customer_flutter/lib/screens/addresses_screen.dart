import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/map.dart';
import '../widgets/ui/ui.dart';

/// The customer's saved addresses: add, edit, remove, default.
class AddressesScreen extends StatefulWidget {
  const AddressesScreen({super.key});

  @override
  State<AddressesScreen> createState() => _AddressesScreenState();
}

class _AddressesScreenState extends State<AddressesScreen> {
  late Future<List<Address>> _addresses;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _addresses = AppScope.of(context).api.addresses();
  }

  Future<void> _refresh() async {
    final next = AppScope.of(context).api.addresses();
    setState(() {
      _addresses = next;
    });
    await next.then((_) {}, onError: (_) {});
  }

  Future<void> _edit([Address? address]) async {
    final saved = await Navigator.of(context)
        .push<Address>(MaterialPageRoute(builder: (_) => AddressForm(address: address)));
    if (saved != null && mounted) await _refresh();
  }

  Future<void> _act(Future<void> Function() action) async {
    try {
      await action();
      if (mounted) await _refresh();
    } catch (e) {
      if (mounted) showError(context, e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final api = AppScope.of(context).api;
    return Scaffold(
      appBar: AppBar(title: Text(s.myAddresses)),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: _edit,
        icon: const Icon(Icons.add_location_alt_outlined),
        label: Text(s.addAddress),
      ),
      body: FutureBuilder(
        future: _addresses,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: _refresh,
          loading: const Padding(
            padding: EdgeInsets.only(top: Space.s),
            child: SkeletonList(count: 2, itemHeight: 76),
          ),
          builder: (addresses) => RefreshIndicator(
            onRefresh: _refresh,
            child: ListView(
              padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, 96),
              children: [
                if (addresses.isEmpty) EmptyState(icon: Icons.place_outlined, title: s.noAddresses),
                for (final a in addresses)
                  Padding(
                    padding: const EdgeInsets.only(bottom: Space.m),
                    child: SurfaceCard(
                      onTap: () => _edit(a),
                      padding: const EdgeInsetsDirectional.fromSTEB(Space.m, Space.m, Space.xs, Space.m),
                      child: AddressTile.address(
                        a,
                        trailing: PopupMenuButton<String>(
                          tooltip: s.more,
                          itemBuilder: (_) => [
                            PopupMenuItem(value: 'edit', child: Text(s.edit)),
                            if (!a.isDefault) PopupMenuItem(value: 'default', child: Text(s.makeDefault)),
                            PopupMenuItem(value: 'delete', child: Text(s.delete)),
                          ],
                          onSelected: (action) async {
                            switch (action) {
                              case 'edit':
                                await _edit(a);
                              case 'default':
                                await _act(() => api.setDefaultAddress(a.id));
                              case 'delete':
                                if (await confirm(context, s.confirmDelete)) await _act(() => api.deleteAddress(a.id));
                            }
                          },
                        ),
                      ),
                    ),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// Add or edit an address: a map pin plus details for the team. Pops the saved [Address].
class AddressForm extends StatefulWidget {
  const AddressForm({super.key, this.address, this.initialPoint});

  final Address? address;

  /// For a new address whose pin is already known (e.g. chosen while booking).
  final LatLng? initialPoint;

  @override
  State<AddressForm> createState() => _AddressFormState();
}

class _AddressFormState extends State<AddressForm> {
  late LatLng? _point = widget.address != null
      ? LatLng(widget.address!.latitude, widget.address!.longitude)
      : widget.initialPoint;
  late final Map<String, TextEditingController> _fields = {
    'label': TextEditingController(text: widget.address?.label ?? ''),
    'street': TextEditingController(text: widget.address?.street ?? ''),
    'buildingNumber': TextEditingController(text: widget.address?.buildingNumber ?? ''),
    'floor': TextEditingController(text: widget.address?.floor ?? ''),
    'apartment': TextEditingController(text: widget.address?.apartment ?? ''),
    'landmark': TextEditingController(text: widget.address?.landmark ?? ''),
    'accessInstructions': TextEditingController(text: widget.address?.accessInstructions ?? ''),
    'gateCode': TextEditingController(text: widget.address?.gateCode ?? ''),
    'parkingDetails': TextEditingController(text: widget.address?.parkingDetails ?? ''),
  };
  bool _busy = false;

  @override
  void dispose() {
    for (final c in _fields.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _pick() async {
    final point = await Navigator.of(context)
        .push<LatLng>(MaterialPageRoute(builder: (_) => MapPickerScreen(initial: _point)));
    if (point != null) {
      setState(() {
        _point = point;
      });
    }
  }

  Future<void> _save() async {
    final s = S.of(context);
    if (_point == null || _fields['label']!.text.trim().isEmpty) {
      showMessage(context, s.required);
      return;
    }
    setState(() {
      _busy = true;
    });
    try {
      String? value(String key) {
        final text = _fields[key]!.text.trim();
        return text.isEmpty ? null : text;
      }

      final saved = await AppScope.of(context).api.saveAddress(widget.address?.id, {
        'label': value('label'),
        'latitude': _point!.latitude,
        'longitude': _point!.longitude,
        for (final key in _fields.keys.where((k) => k != 'label')) key: value(key),
      });
      if (mounted) Navigator.of(context).pop(saved);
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

  Widget _field(String key, String label, {String? hint, int maxLength = 100, int maxLines = 1, bool ltr = false}) =>
      Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: TextField(
          key: Key(key),
          controller: _fields[key],
          maxLength: maxLength,
          maxLines: maxLines,
          textDirection: ltr ? TextDirection.ltr : null,
          decoration: InputDecoration(labelText: label, hintText: hint, counterText: ''),
        ),
      );

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final label = _fields['label']!;
    return Scaffold(
      appBar: AppBar(title: Text(widget.address == null ? s.addAddress : s.editAddress)),
      bottomNavigationBar: StickyCtaBar(
        button: PrimaryButton(label: s.save, loading: _busy, onPressed: _save),
      ),
      body: ListView(
        padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, Space.xl),
        children: [
          if (_point == null)
            SurfaceCard(
              key: const Key('pickOnMap'),
              onTap: _pick,
              child: AddressTile(
                label: s.pickOnMap,
                summary: s.pinLocationHint,
                icon: Icons.map_outlined,
                trailing: Icon(Icons.adaptive.arrow_forward, size: 18, color: context.palette.textMuted),
              ),
            )
          else
            SurfaceCard(
              padding: EdgeInsets.zero,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  MapPreview(latitude: _point!.latitude, longitude: _point!.longitude, height: 150),
                  TextButton.icon(
                    onPressed: _pick,
                    icon: const Icon(Icons.edit_location_alt_outlined),
                    label: Text(s.changeLocation),
                  ),
                ],
              ),
            ),
          SectionHeader(
            title: s.label,
            padding: const EdgeInsetsDirectional.only(top: Space.xl, bottom: Space.m),
          ),
          ListenableBuilder(
            listenable: label,
            builder: (context, _) => Wrap(
              spacing: Space.s,
              children: [
                for (final (kind, name) in [
                  (AddressKind.home, s.placeHome),
                  (AddressKind.work, s.work),
                  (AddressKind.other, s.other),
                ])
                  ChoiceChip(
                    avatar: Icon(addressIcon(kind), size: 18),
                    label: Text(name),
                    showCheckmark: false,
                    selected: label.text.trim().isNotEmpty && addressKind(label.text) == kind && label.text == name,
                    onSelected: (_) => label.text = name,
                  ),
              ],
            ),
          ),
          const SizedBox(height: Space.m),
          _field('label', s.label, hint: s.labelHint, maxLength: 50),
          SectionHeader(
            title: s.placeDetails,
            padding: const EdgeInsetsDirectional.only(top: Space.m, bottom: Space.m),
          ),
          _field('street', s.street),
          Row(
            children: [
              Expanded(child: _field('buildingNumber', s.building)),
              const SizedBox(width: Space.s),
              Expanded(child: _field('floor', s.floor)),
              const SizedBox(width: Space.s),
              Expanded(child: _field('apartment', s.apartment)),
            ],
          ),
          _field('landmark', s.landmark),
          SectionHeader(
            title: s.forTheTeam,
            padding: const EdgeInsetsDirectional.only(top: Space.m, bottom: Space.m),
          ),
          _field('accessInstructions', s.accessInstructions, maxLength: 500, maxLines: 3),
          Row(
            children: [
              Expanded(child: _field('gateCode', s.gateCode, ltr: true)),
              const SizedBox(width: Space.s),
              Expanded(child: _field('parkingDetails', s.parking)),
            ],
          ),
        ],
      ),
    );
  }
}
