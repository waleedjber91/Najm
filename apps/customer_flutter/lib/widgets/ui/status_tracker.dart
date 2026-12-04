import 'package:material_ui/material_ui.dart';

import '../../api/models.dart';
import '../../design/tokens.dart';
import '../../format.dart';
import '../../l10n/strings.dart';

/// The visit steps as a horizontal icon stepper: Confirmed → On the way → Arrived → Washing → Completed, with the
/// time under each step that happened. A cancelled visit or one where the team couldn't reach the customer is a
/// banner instead.
class StatusTracker extends StatelessWidget {
  const StatusTracker({super.key, required this.booking, this.compact = false});

  final Booking booking;

  /// Without times (small cards).
  final bool compact;

  static const _steps = [
    (BookingStatus.confirmed, Icons.event_available),
    (BookingStatus.onTheWay, Icons.directions_car_filled_outlined),
    (BookingStatus.arrived, Icons.place_outlined),
    (BookingStatus.serviceStarted, Icons.local_car_wash),
    (BookingStatus.completed, Icons.verified_outlined),
  ];

  DateTime? _at(BookingStatus status) => switch (status) {
    BookingStatus.onTheWay => booking.onTheWayAt,
    BookingStatus.arrived => booking.arrivedAt,
    BookingStatus.serviceStarted => booking.serviceStartedAt,
    BookingStatus.completed => booking.completedAt,
    _ => null,
  };

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final b = booking;
    if (b.status == BookingStatus.cancelled || b.status == BookingStatus.customerUnavailable) {
      final color = b.status == BookingStatus.cancelled ? context.palette.textSecondary : context.colors.error;
      return _Banner(
        icon: b.status == BookingStatus.cancelled ? Icons.event_busy : Icons.error_outline,
        color: color,
        title: s.status(b.status),
        message: b.status == BookingStatus.cancelled ? s.cancelledHint : s.unavailableHint,
      );
    }
    final locale = Localizations.localeOf(context).languageCode;
    // The last step reached; earlier steps count as done even if their time is missing.
    var reached = 0;
    for (var i = 0; i < _steps.length; i++) {
      if (i == 0 || _at(_steps[i].$1) != null || _steps[i].$1 == b.status) reached = i;
    }
    return Semantics(
      label: s.trackerLabel(s.status(b.status), reached + 1, _steps.length),
      excludeSemantics: true,
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          for (var i = 0; i < _steps.length; i++)
            Expanded(
              child: _Step(
                icon: _steps[i].$2,
                label: s.stepShort(_steps[i].$1),
                time: compact || _at(_steps[i].$1) == null ? null : formatTime(_at(_steps[i].$1)!, locale),
                done: i < reached || (i == reached && b.status == BookingStatus.completed),
                current: i == reached && b.status != BookingStatus.completed,
                first: i == 0,
                last: i == _steps.length - 1,
                lineDone: i <= reached,
                nextLineDone: i < reached,
                compact: compact,
              ),
            ),
        ],
      ),
    );
  }
}

class _Step extends StatelessWidget {
  const _Step({
    required this.icon,
    required this.label,
    required this.time,
    required this.done,
    required this.current,
    required this.first,
    required this.last,
    required this.lineDone,
    required this.nextLineDone,
    required this.compact,
  });

  final IconData icon;
  final String label;
  final String? time;
  final bool done;
  final bool current;
  final bool first;
  final bool last;
  final bool lineDone;
  final bool nextLineDone;
  final bool compact;

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final palette = context.palette;
    final size = compact ? 30.0 : 38.0;
    final active = done || current;
    final fill = done ? palette.success : (current ? palette.gold : colors.surface);
    final iconColor = done ? Colors.white : (current ? palette.onGold : palette.textMuted);
    Widget line(bool on) => Expanded(child: Container(height: 3, color: on ? palette.success : palette.border));
    return Column(
      children: [
        SizedBox(
          height: size,
          child: Row(
            children: [
              first ? const Spacer() : line(lineDone),
              AnimatedContainer(
                duration: Motion.of(context, Motion.slow),
                width: size,
                height: size,
                decoration: BoxDecoration(
                  color: fill,
                  shape: BoxShape.circle,
                  border: active ? null : Border.all(color: palette.border, width: 1.5),
                  boxShadow: current
                      ? [BoxShadow(color: palette.gold.withValues(alpha: 0.45), blurRadius: 10, spreadRadius: 1)]
                      : null,
                ),
                child: Icon(done ? Icons.check : icon, size: size * 0.52, color: iconColor),
              ),
              last ? const Spacer() : line(nextLineDone),
            ],
          ),
        ),
        const SizedBox(height: Space.xs),
        Text(
          label,
          textAlign: TextAlign.center,
          maxLines: 2,
          overflow: TextOverflow.ellipsis,
          style: context.text.labelSmall!.copyWith(
            color: active ? colors.onSurface : palette.textMuted,
            fontWeight: current ? FontWeight.w700 : FontWeight.w500,
          ),
        ),
        if (time != null)
          Text(
            time!,
            maxLines: 1,
            style: context.text.labelSmall!.copyWith(color: palette.textMuted, fontFeatures: tabular, fontSize: 10),
          ),
      ],
    );
  }
}

class _Banner extends StatelessWidget {
  const _Banner({required this.icon, required this.color, required this.title, required this.message});

  final IconData icon;
  final Color color;
  final String title;
  final String message;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(Space.m),
    decoration: BoxDecoration(color: color.withValues(alpha: 0.1), borderRadius: Radii.controlAll),
    child: Row(
      children: [
        Icon(icon, color: color),
        const SizedBox(width: Space.m),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(title, style: context.text.titleSmall!.copyWith(color: color)),
              Text(message, style: context.text.bodySmall),
            ],
          ),
        ),
      ],
    ),
  );
}
