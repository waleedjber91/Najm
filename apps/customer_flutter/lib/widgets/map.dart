import 'dart:async';

import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../device.dart';
import '../l10n/strings.dart';
import 'feedback.dart';

/// Map tiles. OpenStreetMap's public tiles are fine for development and small pilots; production needs a
/// tile provider with an agreement (or Google Maps) — see the README.
const _tileUrl = 'https://tile.openstreetmap.org/{z}/{x}/{y}.png';
const _userAgent = 'app.najm.najm_customer';

/// Amman, where the map opens when there is no better starting point.
const amman = LatLng(31.9539, 35.9106);

/// Widget tests turn tiles off (no network); the map then shows a plain background.
bool mapTilesEnabled = true;

Widget _tiles() => mapTilesEnabled
    ? TileLayer(urlTemplate: _tileUrl, userAgentPackageName: _userAgent, maxZoom: 19)
    : const ColoredBox(color: Color(0xFFE8EEF2));

Widget _attribution() => const Positioned(
  left: 4,
  bottom: 2,
  child: Directionality(
    textDirection: TextDirection.ltr,
    child: ColoredBox(
      color: Color(0xB3FFFFFF),
      child: Padding(
        padding: EdgeInsets.symmetric(horizontal: 4, vertical: 1),
        child: Text('© OpenStreetMap contributors', style: TextStyle(fontSize: 10, color: Color(0xFF333333))),
      ),
    ),
  ),
);

/// A small, non-interactive map with a pin.
class MapPreview extends StatelessWidget {
  const MapPreview({super.key, required this.latitude, required this.longitude, this.height = 140});

  final double latitude;
  final double longitude;
  final double height;

  @override
  Widget build(BuildContext context) {
    final point = LatLng(latitude, longitude);
    return ClipRRect(
      borderRadius: BorderRadius.circular(12),
      child: SizedBox(
        height: height,
        child: Stack(
          children: [
            FlutterMap(
              options: MapOptions(
                initialCenter: point,
                initialZoom: 15,
                interactionOptions: const InteractionOptions(flags: InteractiveFlag.none),
              ),
              children: [
                _tiles(),
                MarkerLayer(
                  markers: [
                    Marker(
                      point: point,
                      width: 40,
                      height: 40,
                      alignment: Alignment.topCenter,
                      child: Icon(Icons.location_on, size: 40, color: Theme.of(context).colorScheme.error),
                    ),
                  ],
                ),
              ],
            ),
            _attribution(),
          ],
        ),
      ),
    );
  }
}

/// Full-screen map with a fixed pin in the middle: the customer moves the map under it.
/// Pops with a [LatLng], or null. The service-area check is shown live; with [requireCoverage] an
/// uncovered point cannot be chosen.
class MapPickerScreen extends StatefulWidget {
  const MapPickerScreen({super.key, this.initial, this.requireCoverage = false});

  final LatLng? initial;
  final bool requireCoverage;

  @override
  State<MapPickerScreen> createState() => _MapPickerScreenState();
}

class _MapPickerScreenState extends State<MapPickerScreen> {
  final _map = MapController();
  Timer? _debounce;
  Coverage? _coverage;
  bool _checking = false;
  bool _locating = false;
  int _check = 0;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (widget.initial == null) {
        _locate(quiet: true);
      } else {
        _scheduleCheck();
      }
    });
  }

  @override
  void dispose() {
    _debounce?.cancel();
    super.dispose();
  }

  LatLng get _center => _map.camera.center;

  void _scheduleCheck() {
    _debounce?.cancel();
    setState(() {
      _checking = true;
      _coverage = null;
    });
    _debounce = Timer(const Duration(milliseconds: 500), _checkCoverage);
  }

  Future<void> _checkCoverage() async {
    final id = ++_check;
    final point = _center;
    try {
      final coverage = await AppScope.of(context).api.coverage(point.latitude, point.longitude);
      if (mounted && id == _check) {
        setState(() {
          _coverage = coverage;
        });
      }
    } catch (e) {
      if (mounted && id == _check) showError(context, e);
    } finally {
      if (mounted && id == _check) {
        setState(() {
          _checking = false;
        });
      }
    }
  }

  Future<void> _locate({bool quiet = false}) async {
    setState(() {
      _locating = true;
    });
    try {
      final here = await Device.location(S.of(context));
      _map.move(LatLng(here.latitude, here.longitude), 17);
    } catch (e) {
      if (!quiet && mounted) showError(context, e);
    } finally {
      if (mounted) {
        setState(() {
          _locating = false;
        });
        _scheduleCheck();
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final theme = Theme.of(context);
    final covered = _coverage?.isCovered ?? false;
    final canUse = !_checking && _coverage != null && (covered || !widget.requireCoverage);
    return Scaffold(
      appBar: AppBar(title: Text(s.pickOnMap)),
      body: Stack(
        children: [
          FlutterMap(
            mapController: _map,
            options: MapOptions(
              initialCenter: widget.initial ?? amman,
              initialZoom: widget.initial == null ? 12 : 17,
              onMapEvent: (event) {
                if (event is MapEventMoveEnd ||
                    event is MapEventFlingAnimationEnd ||
                    event is MapEventDoubleTapZoomEnd) {
                  _scheduleCheck();
                }
              },
            ),
            children: [_tiles()],
          ),
          // The pin's tip marks the chosen point (the map center).
          IgnorePointer(
            child: Center(
              child: Padding(
                padding: const EdgeInsets.only(bottom: 48),
                child: Icon(Icons.location_on, size: 48, color: theme.colorScheme.error),
              ),
            ),
          ),
          _attribution(),
          Positioned(
            top: 12,
            left: 12,
            right: 12,
            child: Card(
              child: Padding(padding: const EdgeInsets.all(12), child: Text(s.moveMapHint)),
            ),
          ),
          Positioned(
            right: 16,
            bottom: 170,
            child: FloatingActionButton.small(
              heroTag: 'locate',
              tooltip: s.myLocation,
              onPressed: _locating ? null : _locate,
              child: _locating
                  ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2))
                  : const Icon(Icons.my_location),
            ),
          ),
          Positioned(
            left: 0,
            right: 0,
            bottom: 0,
            child: SafeArea(
              child: Card(
                margin: const EdgeInsets.all(12),
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Row(
                        children: [
                          Icon(
                            _checking ? Icons.hourglass_empty : (covered ? Icons.check_circle : Icons.info_outline),
                            color: _checking ? null : (covered ? Colors.green.shade700 : theme.colorScheme.error),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Text(
                              _checking || _coverage == null
                                  ? s.checkingCoverage
                                  : covered
                                  ? s.covered(_coverage!.areaName ?? '')
                                  : s.notCovered,
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 12),
                      FilledButton(
                        key: const Key('useLocation'),
                        onPressed: canUse ? () => Navigator.of(context).pop(_center) : null,
                        child: Text(s.useThisLocation),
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
