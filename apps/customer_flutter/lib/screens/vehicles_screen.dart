import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';

/// The customer's cars: add, edit, remove, default.
class VehiclesScreen extends StatefulWidget {
  const VehiclesScreen({super.key});

  @override
  State<VehiclesScreen> createState() => _VehiclesScreenState();
}

class _VehiclesScreenState extends State<VehiclesScreen> {
  late Future<List<Vehicle>> _vehicles;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _vehicles = AppScope.of(context).api.vehicles();
  }

  Future<void> _refresh() async {
    final next = AppScope.of(context).api.vehicles();
    setState(() {
      _vehicles = next;
    });
    await next.then((_) {}, onError: (_) {});
  }

  Future<void> _edit([Vehicle? vehicle]) async {
    final saved = await Navigator.of(context)
        .push<bool>(MaterialPageRoute(builder: (_) => VehicleForm(vehicle: vehicle)));
    if (saved == true && mounted) await _refresh();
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
      appBar: AppBar(title: Text(s.myVehicles)),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: _edit,
        icon: const Icon(Icons.add),
        label: Text(s.addVehicle),
      ),
      body: FutureBuilder(
        future: _vehicles,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: _refresh,
          builder: (vehicles) => RefreshIndicator(
            onRefresh: _refresh,
            child: ListView(
              padding: const EdgeInsets.only(bottom: 96),
              children: [
                if (vehicles.isEmpty)
                  Padding(
                    padding: const EdgeInsets.all(48),
                    child: Center(child: Text(s.noVehicles)),
                  ),
                for (final v in vehicles)
                  ListTile(
                    leading: const CircleAvatar(child: Icon(Icons.directions_car)),
                    title: Text('${v.title} · ${v.year}'),
                    subtitle: Text('${v.category.name} · ${v.color.name} · ${v.plateNumber}'),
                    onTap: () => _edit(v),
                    trailing: PopupMenuButton<String>(
                      itemBuilder: (_) => [
                        PopupMenuItem(value: 'edit', child: Text(s.edit)),
                        if (!v.isDefault) PopupMenuItem(value: 'default', child: Text(s.makeDefault)),
                        PopupMenuItem(value: 'delete', child: Text(s.delete)),
                      ],
                      onSelected: (action) async {
                        switch (action) {
                          case 'edit':
                            await _edit(v);
                          case 'default':
                            await _act(() => api.setDefaultVehicle(v.id));
                          case 'delete':
                            if (await confirm(context, s.confirmDelete)) await _act(() => api.deleteVehicle(v.id));
                        }
                      },
                      child: v.isDefault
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

/// Add or edit a car. Pops `true` when saved.
class VehicleForm extends StatefulWidget {
  const VehicleForm({super.key, this.vehicle});

  final Vehicle? vehicle;

  @override
  State<VehicleForm> createState() => _VehicleFormState();
}

class _VehicleFormState extends State<VehicleForm> {
  late final _year = TextEditingController(text: widget.vehicle?.year.toString() ?? '');
  late final _plate = TextEditingController(text: widget.vehicle?.plateNumber ?? '');
  late String? _categoryId = widget.vehicle?.category.id;
  late String? _makeId = widget.vehicle?.make.id;
  late String? _modelId = widget.vehicle?.model.id;
  late String? _colorId = widget.vehicle?.color.id;
  Future<(List<Named>, List<Named>, List<Named>)>? _lookups;
  Future<List<Named>>? _models;
  bool _busy = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _lookups ??= _loadLookups();
    if (_makeId != null) _models ??= AppScope.of(context).api.models(_makeId!);
  }

  Future<(List<Named>, List<Named>, List<Named>)> _loadLookups() async {
    final api = AppScope.of(context).api;
    final results = await Future.wait([api.vehicleCategories(), api.makes(), api.colors()]);
    return (results[0], results[1], results[2]);
  }

  @override
  void dispose() {
    _year.dispose();
    _plate.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    final s = S.of(context);
    final year = int.tryParse(_year.text.trim());
    if ([_categoryId, _makeId, _modelId, _colorId].contains(null) || year == null || _plate.text.trim().isEmpty) {
      showMessage(context, s.required);
      return;
    }
    setState(() {
      _busy = true;
    });
    try {
      await AppScope.of(context).api.saveVehicle(widget.vehicle?.id, {
        'vehicleCategoryId': _categoryId,
        'makeId': _makeId,
        'modelId': _modelId,
        'colorId': _colorId,
        'year': year,
        'plateNumber': _plate.text.trim(),
      });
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

  Widget _dropdown(String label, List<Named> items, String? value, ValueChanged<String?> onChanged, {Key? key}) =>
      DropdownButtonFormField<String>(
        key: key,
        initialValue: items.any((i) => i.id == value) ? value : null,
        isExpanded: true,
        decoration: InputDecoration(labelText: label),
        items: [for (final i in items) DropdownMenuItem(value: i.id, child: Text(i.name))],
        onChanged: onChanged,
      );

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(widget.vehicle == null ? s.addVehicle : s.editVehicle)),
      body: FutureBuilder(
        future: _lookups,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: () => setState(() {
            _lookups = _loadLookups();
          }),
          builder: (lookups) {
            final (categories, makes, colors) = lookups;
            return ListView(
              padding: const EdgeInsets.all(16),
              children: [
                _dropdown(
                  s.vehicleCategory,
                  categories,
                  _categoryId,
                  (v) => setState(() {
                    _categoryId = v;
                  }),
                  key: const Key('category'),
                ),
                const SizedBox(height: 12),
                _dropdown(s.make, makes, _makeId, (v) {
                  setState(() {
                    _makeId = v;
                    _modelId = null;
                    _models = v == null ? null : AppScope.of(context).api.models(v);
                  });
                }, key: const Key('make')),
                const SizedBox(height: 12),
                FutureBuilder(
                  key: ValueKey(_makeId),
                  future: _models,
                  builder: (context, models) => _dropdown(
                    s.model,
                    models.data ?? const [],
                    _modelId,
                    (v) => setState(() {
                      _modelId = v;
                    }),
                    key: const Key('model'),
                  ),
                ),
                const SizedBox(height: 12),
                _dropdown(
                  s.color,
                  colors,
                  _colorId,
                  (v) => setState(() {
                    _colorId = v;
                  }),
                  key: const Key('color'),
                ),
                const SizedBox(height: 12),
                TextField(
                  key: const Key('year'),
                  controller: _year,
                  keyboardType: TextInputType.number,
                  maxLength: 4,
                  decoration: InputDecoration(labelText: s.year, counterText: ''),
                ),
                const SizedBox(height: 12),
                TextField(
                  key: const Key('plate'),
                  controller: _plate,
                  textDirection: TextDirection.ltr,
                  decoration: InputDecoration(labelText: s.plateNumber, hintText: s.plateHint),
                ),
                const SizedBox(height: 24),
                FilledButton(onPressed: _busy ? null : _save, child: Text(s.save)),
              ],
            );
          },
        ),
      ),
    );
  }
}
