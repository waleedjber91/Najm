import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/ui/ui.dart';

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
          loading: const Padding(
            padding: EdgeInsets.only(top: Space.s),
            child: SkeletonList(count: 2, itemHeight: 76),
          ),
          builder: (vehicles) => RefreshIndicator(
            onRefresh: _refresh,
            child: ListView(
              padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, 96),
              children: [
                if (vehicles.isEmpty) EmptyState(icon: Icons.directions_car_outlined, title: s.noVehicles),
                for (final v in vehicles)
                  Padding(
                    padding: const EdgeInsets.only(bottom: Space.m),
                    child: SurfaceCard(
                      onTap: () => _edit(v),
                      padding: const EdgeInsetsDirectional.fromSTEB(Space.m, Space.m, Space.xs, Space.m),
                      child: VehicleTile(
                        vehicle: v,
                        trailing: PopupMenuButton<String>(
                          tooltip: s.more,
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
    final state = AppScope.of(context);
    final api = state.api;
    final results = await Future.wait([api.vehicleCategories(), api.makes(), api.colors()]);
    state.rememberMakeLogos(results[1]);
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

  Widget _dropdown(
    String label,
    List<Named> items,
    String? value,
    ValueChanged<String?> onChanged, {
    Key? key,
    bool logos = false,
  }) => DropdownButtonFormField<String>(
    key: key,
    initialValue: items.any((i) => i.id == value) ? value : null,
    isExpanded: true,
    decoration: InputDecoration(labelText: label),
    items: [
      for (final i in items)
        DropdownMenuItem(
          value: i.id,
          child: Row(
            children: [
              // Only makes have logos; the make list shows each one next to its name.
              if (logos) ...[MakeLogo(makeId: i.id, size: 28), const SizedBox(width: Space.m)],
              Expanded(child: Text(i.name, overflow: TextOverflow.ellipsis)),
            ],
          ),
        ),
    ],
    onChanged: onChanged,
  );

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(widget.vehicle == null ? s.addVehicle : s.editVehicle)),
      bottomNavigationBar: StickyCtaBar(
        button: PrimaryButton(label: s.save, loading: _busy, onPressed: _save),
      ),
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
              padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, Space.xl),
              children: [
                // The plate, styled like the real one.
                Center(
                  child: Container(
                    width: 280,
                    padding: const EdgeInsets.symmetric(horizontal: Space.m, vertical: Space.xs),
                    decoration: BoxDecoration(
                      color: Colors.white,
                      borderRadius: Radii.controlAll,
                      border: Border.all(color: NajmColors.text, width: 2.5),
                      boxShadow: context.palette.softShadow,
                    ),
                    child: TextField(
                      key: const Key('plate'),
                      controller: _plate,
                      textAlign: TextAlign.center,
                      textDirection: TextDirection.ltr,
                      keyboardType: TextInputType.visiblePassword,
                      style: context.text.headlineMedium!.copyWith(
                        color: NajmColors.text,
                        fontFeatures: tabular,
                        letterSpacing: 2,
                      ),
                      decoration: InputDecoration(
                        labelText: s.plateNumber,
                        hintText: s.plateHint,
                        filled: false,
                        border: InputBorder.none,
                        enabledBorder: InputBorder.none,
                        focusedBorder: InputBorder.none,
                        floatingLabelAlignment: FloatingLabelAlignment.center,
                        labelStyle: context.text.bodySmall!.copyWith(color: NajmColors.textSecondary),
                        floatingLabelStyle: context.text.bodySmall!.copyWith(color: NajmColors.textSecondary),
                        hintStyle: context.text.titleMedium!.copyWith(color: NajmColors.textMuted),
                      ),
                    ),
                  ),
                ),
                SectionHeader(
                  title: s.carDetails,
                  padding: const EdgeInsetsDirectional.only(top: Space.xl, bottom: Space.m),
                ),
                _dropdown(
                  s.vehicleCategory,
                  categories,
                  _categoryId,
                  (v) => setState(() {
                    _categoryId = v;
                  }),
                  key: const Key('category'),
                ),
                const SizedBox(height: Space.m),
                _dropdown(
                  s.make,
                  makes,
                  _makeId,
                  (v) {
                    setState(() {
                      _makeId = v;
                      _modelId = null;
                      _models = v == null ? null : AppScope.of(context).api.models(v);
                    });
                  },
                  key: const Key('make'),
                  logos: true,
                ),
                const SizedBox(height: Space.m),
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
                const SizedBox(height: Space.m),
                TextField(
                  key: const Key('year'),
                  controller: _year,
                  keyboardType: TextInputType.number,
                  maxLength: 4,
                  decoration: InputDecoration(labelText: s.year, counterText: ''),
                ),
                SectionHeader(
                  title: s.color,
                  padding: const EdgeInsetsDirectional.only(top: Space.xl, bottom: Space.m),
                ),
                Wrap(
                  key: const Key('color'),
                  spacing: Space.s,
                  runSpacing: Space.s,
                  children: [
                    for (final c in colors)
                      ChoiceChip(
                        avatar: _Swatch(color: swatchFor(c.name)),
                        label: Text(c.name),
                        showCheckmark: false,
                        selected: _colorId == c.id,
                        onSelected: (_) => setState(() {
                          _colorId = c.id;
                        }),
                      ),
                  ],
                ),
              ],
            );
          },
        ),
      ),
    );
  }
}

/// A best guess at a colour from its name (English or Arabic); null when unknown.
Color? swatchFor(String name) {
  final n = name.toLowerCase();
  bool any(List<String> words) => words.any(n.contains);
  if (any(['white', 'أبيض', 'ابيض', 'بيضاء'])) return Colors.white;
  if (any(['black', 'أسود', 'اسود'])) return const Color(0xFF111111);
  if (any(['silver', 'فضي'])) return const Color(0xFFC0C6CC);
  if (any(['grey', 'gray', 'رمادي', 'سكني'])) return const Color(0xFF7B8794);
  if (any(['blue', 'أزرق', 'ازرق', 'كحلي', 'navy'])) return const Color(0xFF1E4FD8);
  if (any(['red', 'أحمر', 'احمر'])) return const Color(0xFFD62828);
  if (any(['green', 'أخضر', 'اخضر'])) return const Color(0xFF2E7D32);
  if (any(['gold', 'ذهبي'])) return const Color(0xFFD4AF37);
  if (any(['beige', 'بيج'])) return const Color(0xFFE3D5B8);
  if (any(['brown', 'بني'])) return const Color(0xFF6D4C41);
  if (any(['yellow', 'أصفر', 'اصفر'])) return const Color(0xFFF5C400);
  if (any(['orange', 'برتقالي'])) return const Color(0xFFF57C00);
  return null;
}

class _Swatch extends StatelessWidget {
  const _Swatch({required this.color});

  final Color? color;

  @override
  Widget build(BuildContext context) => Container(
    width: 18,
    height: 18,
    decoration: BoxDecoration(
      shape: BoxShape.circle,
      color: color,
      gradient: color == null
          ? const SweepGradient(colors: [Colors.red, Colors.yellow, Colors.green, Colors.blue, Colors.red])
          : null,
      border: Border.all(color: context.palette.border, width: 1.5),
    ),
  );
}
