import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/map.dart';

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
          builder: (addresses) => RefreshIndicator(
            onRefresh: _refresh,
            child: ListView(
              padding: const EdgeInsets.only(bottom: 96),
              children: [
                if (addresses.isEmpty)
                  Padding(
                    padding: const EdgeInsets.all(48),
                    child: Center(child: Text(s.noAddresses)),
                  ),
                for (final a in addresses)
                  ListTile(
                    leading: const CircleAvatar(child: Icon(Icons.place_outlined)),
                    title: Text(a.label),
                    subtitle: a.summary.isEmpty ? null : Text(a.summary),
                    onTap: () => _edit(a),
                    trailing: PopupMenuButton<String>(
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
                      child: a.isDefault
                          ? Chip(label: Text(s.defaultLabel), visualDensity: VisualDensity.compact)
                          : const Icon(Icons.more_vert),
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
    return Scaffold(
      appBar: AppBar(title: Text(widget.address == null ? s.addAddress : s.editAddress)),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          if (_point == null)
            OutlinedButton.icon(
              key: const Key('pickOnMap'),
              onPressed: _pick,
              icon: const Icon(Icons.map_outlined),
              label: Text(s.pickOnMap),
            )
          else ...[
            MapPreview(latitude: _point!.latitude, longitude: _point!.longitude),
            TextButton.icon(
              onPressed: _pick,
              icon: const Icon(Icons.edit_location_alt_outlined),
              label: Text(s.changeLocation),
            ),
          ],
          const SizedBox(height: 12),
          _field('label', s.label, hint: s.labelHint, maxLength: 50),
          _field('street', s.street),
          Row(
            children: [
              Expanded(child: _field('buildingNumber', s.building)),
              const SizedBox(width: 8),
              Expanded(child: _field('floor', s.floor)),
              const SizedBox(width: 8),
              Expanded(child: _field('apartment', s.apartment)),
            ],
          ),
          _field('landmark', s.landmark),
          _field('accessInstructions', s.accessInstructions, maxLength: 500, maxLines: 3),
          Row(
            children: [
              Expanded(child: _field('gateCode', s.gateCode, ltr: true)),
              const SizedBox(width: 8),
              Expanded(child: _field('parkingDetails', s.parking)),
            ],
          ),
          const SizedBox(height: 12),
          FilledButton(onPressed: _busy ? null : _save, child: Text(s.save)),
        ],
      ),
    );
  }
}
