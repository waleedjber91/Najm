import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/ui/ui.dart';

/// Shown after a checkout: an animated check, the booking number(s) and the visit time.
/// Pops `true` for "View booking" and `false` for "Back to home".
class BookingSuccessScreen extends StatefulWidget {
  const BookingSuccessScreen({super.key, required this.bookings});

  final List<Booking> bookings;

  @override
  State<BookingSuccessScreen> createState() => _BookingSuccessScreenState();
}

class _BookingSuccessScreenState extends State<BookingSuccessScreen> with SingleTickerProviderStateMixin {
  late final _controller = AnimationController(vsync: this, duration: const Duration(milliseconds: 900));

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (MediaQuery.maybeDisableAnimationsOf(context) ?? false) {
      _controller.value = 1;
    } else if (!_controller.isAnimating && _controller.value == 0) {
      _controller.forward();
    }
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final palette = context.palette;
    final first = widget.bookings.first;
    final pop = CurvedAnimation(
      parent: _controller,
      curve: const Interval(0, 0.6, curve: Curves.elasticOut),
    );
    final fade = CurvedAnimation(
      parent: _controller,
      curve: const Interval(0.35, 1, curve: Motion.curve),
    );
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) Navigator.of(context).pop(true);
      },
      child: Scaffold(
        body: DecoratedBox(
          decoration: BoxDecoration(
            gradient: LinearGradient(
              begin: Alignment.topCenter,
              end: Alignment.bottomCenter,
              colors: [palette.success.withValues(alpha: 0.12), context.colors.surface.withValues(alpha: 0)],
              stops: const [0, 0.55],
            ),
          ),
          child: SafeArea(
            child: Padding(
              padding: const EdgeInsets.all(Space.xl),
              child: Column(
                children: [
                  const Spacer(),
                  ScaleTransition(
                    scale: pop,
                    child: Container(
                      width: 120,
                      height: 120,
                      decoration: BoxDecoration(
                        color: palette.success,
                        shape: BoxShape.circle,
                        boxShadow: [
                          BoxShadow(color: palette.success.withValues(alpha: 0.35), blurRadius: 32, spreadRadius: 4),
                        ],
                      ),
                      child: const Icon(Icons.check_rounded, color: Colors.white, size: 72),
                    ),
                  ),
                  const SizedBox(height: Space.xl),
                  FadeTransition(
                    opacity: fade,
                    child: Column(
                      children: [
                        Semantics(
                          header: true,
                          liveRegion: true,
                          child: Text(s.booked, style: context.text.headlineMedium, textAlign: TextAlign.center),
                        ),
                        const SizedBox(height: Space.xs),
                        Text(
                          s.bookedTitle,
                          style: context.text.bodyLarge!.copyWith(color: palette.textSecondary),
                          textAlign: TextAlign.center,
                        ),
                        const SizedBox(height: Space.xl),
                        SurfaceCard(
                          child: Column(
                            children: [
                              Row(
                                children: [
                                  DateBlock(at: first.startsAt, highlight: true),
                                  const SizedBox(width: Space.m),
                                  Expanded(
                                    child: Column(
                                      crossAxisAlignment: CrossAxisAlignment.start,
                                      children: [
                                        Text(first.packageName, style: context.text.titleMedium),
                                        Text(
                                          '${formatDay(businessTime(first.startsAt), locale)} · '
                                          '${formatTime(first.startsAt, locale)}',
                                          style: context.text.bodyMedium!.copyWith(fontFeatures: tabular),
                                        ),
                                      ],
                                    ),
                                  ),
                                ],
                              ),
                              const SizedBox(height: Space.m),
                              const Divider(),
                              const SizedBox(height: Space.m),
                              Row(
                                children: [
                                  Text(s.bookedReferences(widget.bookings.length), style: context.text.bodySmall),
                                  const Spacer(),
                                  Flexible(
                                    child: Text(
                                      widget.bookings.map((b) => b.reference).join(' · '),
                                      textDirection: TextDirection.ltr,
                                      textAlign: TextAlign.end,
                                      style: context.text.titleSmall!.copyWith(letterSpacing: 1, fontFeatures: tabular),
                                    ),
                                  ),
                                ],
                              ),
                            ],
                          ),
                        ),
                        const SizedBox(height: Space.l),
                        Text(
                          s.bookedHint(widget.bookings.map((b) => b.reference).join(', ')),
                          style: context.text.bodySmall,
                          textAlign: TextAlign.center,
                        ),
                      ],
                    ),
                  ),
                  const Spacer(),
                  PrimaryButton(label: s.viewBooking, onPressed: () => Navigator.of(context).pop(true)),
                  const SizedBox(height: Space.s),
                  TextButton(onPressed: () => Navigator.of(context).pop(false), child: Text(s.backHome)),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
