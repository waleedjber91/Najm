import 'dart:async';

import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../device.dart';
import '../l10n/strings.dart';
import '../design/tokens.dart';
import 'feedback.dart';
import 'ui/primary_button.dart';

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
      borderRadius: Radii.controlAll,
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
                      child: const _Pin(size: 40),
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
  bool _moving = false;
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
    final palette = context.palette;
    final covered = _coverage?.isCovered ?? false;
    final canUse = !_checking && _coverage != null && (covered || !widget.requireCoverage);
    final duration = Motion.of(context, Motion.fast);
    final statusColor = _checking || _coverage == null
        ? palette.textSecondary
        : (covered ? palette.success : context.colors.error);
    return Scaffold(
      extendBodyBehindAppBar: true,
      appBar: AppBar(
        backgroundColor: Colors.transparent,
        title: Text(s.pickOnMap),
        flexibleSpace: DecoratedBox(
          decoration: BoxDecoration(
            gradient: LinearGradient(
              begin: Alignment.topCenter,
              end: Alignment.bottomCenter,
              colors: [context.colors.surface, context.colors.surface.withValues(alpha: 0)],
            ),
          ),
        ),
      ),
      body: Column(
        children: [
          Expanded(
            child: Stack(
              children: [
                FlutterMap(
                  mapController: _map,
                  options: MapOptions(
                    initialCenter: widget.initial ?? amman,
                    initialZoom: widget.initial == null ? 12 : 17,
                    onMapEvent: (event) {
                      if (event is MapEventMoveStart || event is MapEventFlingAnimationStart) {
                        if (!_moving) setState(() => _moving = true);
                      }
                      if (event is MapEventMoveEnd ||
                          event is MapEventFlingAnimationEnd ||
                          event is MapEventDoubleTapZoomEnd) {
                        setState(() => _moving = false);
                        _scheduleCheck();
                      }
                    },
                  ),
                  children: [_tiles()],
                ),
                // The pin's tip marks the chosen point (the map centre); it lifts while the map moves.
                IgnorePointer(
                  child: Center(
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        AnimatedSlide(
                          duration: duration,
                          curve: Motion.curve,
                          offset: Offset(0, _moving ? -0.25 : 0),
                          child: const _Pin(size: 52),
                        ),
                        AnimatedContainer(
                          duration: duration,
                          width: _moving ? 8 : 14,
                          height: _moving ? 3 : 5,
                          decoration: BoxDecoration(
                            color: Colors.black.withValues(alpha: _moving ? 0.15 : 0.3),
                            borderRadius: BorderRadius.circular(10),
                          ),
                        ),
                        const SizedBox(height: 52),
                      ],
                    ),
                  ),
                ),
                _attribution(),
                PositionedDirectional(
                  end: Space.l,
                  bottom: Space.l,
                  child: FloatingActionButton(
                    heroTag: 'locate',
                    tooltip: s.myLocation,
                    backgroundColor: context.colors.surface,
                    foregroundColor: context.colors.primary,
                    onPressed: _locating ? null : _locate,
                    child: _locating
                        ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2))
                        : const Icon(Icons.my_location),
                  ),
                ),
              ],
            ),
          ),
          // The bottom sheet: where the pin is, whether we serve it, and one button.
          DecoratedBox(
            decoration: BoxDecoration(
              color: context.colors.surface,
              borderRadius: Radii.sheetTop,
              boxShadow: [BoxShadow(color: palette.shadow, blurRadius: 24, offset: const Offset(0, -6))],
            ),
            child: SafeArea(
              top: false,
              child: Padding(
                padding: const EdgeInsets.fromLTRB(Space.xl, Space.m, Space.xl, Space.l),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Center(
                      child: Container(
                        width: 36,
                        height: 4,
                        decoration: BoxDecoration(color: palette.border, borderRadius: BorderRadius.circular(4)),
                      ),
                    ),
                    const SizedBox(height: Space.l),
                    Text(s.moveMapHint, style: context.text.bodySmall),
                    const SizedBox(height: Space.m),
                    Semantics(
                      liveRegion: true,
                      child: AnimatedContainer(
                        duration: duration,
                        padding: const EdgeInsets.all(Space.m),
                        decoration: BoxDecoration(
                          color: statusColor.withValues(alpha: 0.1),
                          borderRadius: Radii.controlAll,
                        ),
                        child: Row(
                          children: [
                            if (_checking || _coverage == null)
                              SizedBox(
                                width: 20,
                                height: 20,
                                child: CircularProgressIndicator(strokeWidth: 2, color: statusColor),
                              )
                            else
                              Icon(covered ? Icons.check_circle : Icons.info_outline, color: statusColor),
                            const SizedBox(width: Space.m),
                            Expanded(
                              child: Text(
                                _checking || _coverage == null
                                    ? s.checkingCoverage
                                    : covered
                                    ? s.covered(_coverage!.areaName ?? '')
                                    : s.notCovered,
                                style: context.text.titleSmall!.copyWith(color: statusColor),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(height: Space.l),
                    PrimaryButton(
                      key: const Key('useLocation'),
                      label: s.useThisLocation,
                      icon: Icons.check,
                      onPressed: canUse ? () => Navigator.of(context).pop(_center) : null,
                    ),
                  ],
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

/// The location pin: a primary drop with a gold centre.
class _Pin extends StatelessWidget {
  const _Pin({required this.size});

  final double size;

  @override
  Widget build(BuildContext context) => SizedBox(
    width: size,
    height: size,
    child: Stack(
      alignment: Alignment.topCenter,
      children: [
        Icon(
          Icons.location_on,
          size: size,
          color: context.colors.primary,
          shadows: const [Shadow(color: Color(0x40000000), blurRadius: 8, offset: Offset(0, 3))],
        ),
        Positioned(
          top: size * 0.2,
          child: Container(
            width: size * 0.3,
            height: size * 0.3,
            decoration: BoxDecoration(color: context.palette.gold, shape: BoxShape.circle),
          ),
        ),
      ],
    ),
  );
}
