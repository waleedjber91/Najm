import 'package:material_ui/material_ui.dart';

import '../../api/models.dart';
import '../../app_state.dart';
import '../../format.dart';
import '../../l10n/strings.dart';
import '../../widgets/brand_logo.dart';
import '../../widgets/feedback.dart';
import '../../widgets/ui/ui.dart';
import '../package_details_screen.dart';
import 'booking_changes.dart';

/// Home: greeting, the "Book a wash" hero, the next visit, the services and why customers choose us.
class HomeTab extends StatefulWidget {
  const HomeTab({
    super.key,
    this.guest = false,
    required this.changes,
    required this.onBook,
    required this.onDetails,
    required this.onOpen,
  });

  /// Signed out: no name, no bookings (nothing under /me is called), and a sign-in banner instead.
  final bool guest;
  final BookingChanges changes;
  final Future<void> Function(ServicePackage package) onDetails;
  final Future<void> Function([String? packageId]) onBook;
  final Future<void> Function(String bookingId) onOpen;

  @override
  State<HomeTab> createState() => _HomeTabState();
}

class _HomeTabState extends State<HomeTab> {
  Future<List<ServicePackage>>? _packages;
  Future<List<Booking>>? _upcoming;
  Future<Profile>? _me;

  @override
  void initState() {
    super.initState();
    widget.changes.addListener(_reloadBookings);
  }

  @override
  void dispose() {
    widget.changes.removeListener(_reloadBookings);
    super.dispose();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    // Reload on language change too (names come translated from the server).
    final api = AppScope.of(context).api;
    _packages = api.packages();
    if (widget.guest) return;
    _upcoming ??= api.bookings();
    _me ??= api.me();
  }

  void _reloadBookings() {
    if (widget.guest) return;
    setState(() {
      _upcoming = AppScope.of(context).api.bookings();
    });
  }

  Future<void> _refresh() async {
    final api = AppScope.of(context).api;
    setState(() {
      _packages = api.packages();
      if (!widget.guest) {
        _upcoming = api.bookings();
        _me = api.me();
      }
    });
    await Future.wait([_packages!, ?_upcoming, AppScope.of(context).loadMakeLogos()]).then((_) {}, onError: (_) {});
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      body: RefreshIndicator(
        onRefresh: _refresh,
        child: CustomScrollView(
          slivers: [
            SliverSafeArea(
              bottom: false,
              sliver: SliverToBoxAdapter(
                child: widget.guest
                    ? const _Greeting(name: null)
                    : FutureBuilder(
                        future: _me,
                        builder: (context, me) => _Greeting(name: me.data?.fullName),
                      ),
              ),
            ),
            if (widget.guest)
              SliverToBoxAdapter(
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.s),
                  child: _SignInBanner(onTap: () => widget.onBook()),
                ),
              ),
            SliverToBoxAdapter(
              child: Padding(
                padding: const EdgeInsets.fromLTRB(Space.gutter, Space.s, Space.gutter, 0),
                child: _BookHero(onTap: widget.onBook),
              ),
            ),
            SliverToBoxAdapter(
              child: FutureBuilder(
                future: _upcoming,
                builder: (context, snapshot) {
                  final next = snapshot.data?.firstOrNull;
                  return AnimatedSize(
                    duration: Motion.of(context, Motion.medium),
                    curve: Motion.curve,
                    alignment: AlignmentDirectional.topStart,
                    child: next == null
                        ? const SizedBox(width: double.infinity)
                        : Column(
                            crossAxisAlignment: CrossAxisAlignment.stretch,
                            children: [
                              SectionHeader(title: s.nextBooking),
                              Padding(
                                padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
                                child: TrackingCard(booking: next, onTap: () => widget.onOpen(next.id)),
                              ),
                            ],
                          ),
                  );
                },
              ),
            ),
            SliverToBoxAdapter(
              child: FutureBuilder(
                future: _packages,
                builder: (context, snapshot) => AsyncView(
                  snapshot: snapshot,
                  onRetry: _refresh,
                  loading: Column(
                    children: [
                      SectionHeader(title: s.ourServices, subtitle: s.servicesHint),
                      SkeletonList(count: 2, horizontal: true, itemHeight: packageCarouselHeight(context)),
                    ],
                  ),
                  builder: (packages) => _Services(packages: packages, onDetails: widget.onDetails),
                ),
              ),
            ),
            const SliverToBoxAdapter(child: WhyUs()),
            if (widget.guest)
              const SliverToBoxAdapter(
                child: Padding(
                  padding: EdgeInsets.fromLTRB(Space.gutter, Space.section, Space.gutter, 0),
                  child: CoverageCheckCard(),
                ),
              ),
            const SliverToBoxAdapter(child: SizedBox(height: Space.xl)),
          ],
        ),
      ),
    );
  }
}

class _Greeting extends StatelessWidget {
  const _Greeting({required this.name});

  final String? name;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final state = AppScope.of(context);
    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.gutter, Space.l, Space.gutter, Space.m),
      child: Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  s.greeting(businessNow().hour, name),
                  style: context.text.headlineSmall,
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                ),
                const SizedBox(height: Space.xxs),
                Text(s.tagline, style: context.text.bodyMedium!.copyWith(color: context.palette.textSecondary)),
              ],
            ),
          ),
          const SizedBox(width: Space.m),
          Semantics(
            label: state.appName,
            image: true,
            excludeSemantics: true,
            child: Container(
              padding: const EdgeInsets.all(Space.xs),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: Radii.controlAll,
                boxShadow: context.palette.softShadow,
              ),
              child: const BrandLogo(size: 40, decorative: true),
            ),
          ),
        ],
      ),
    );
  }
}

/// Slim gold banner for guests: booking and tracking need an account.
class _SignInBanner extends StatelessWidget {
  const _SignInBanner({required this.onTap});

  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final palette = context.palette;
    return Semantics(
      button: true,
      label: s.signInToBook,
      excludeSemantics: true,
      child: SurfaceCard(
        key: const Key('signInBanner'),
        onTap: onTap,
        color: context.colors.secondaryContainer,
        padding: const EdgeInsets.symmetric(horizontal: Space.l, vertical: Space.m),
        child: Row(
          children: [
            Icon(Icons.login, color: context.colors.onSecondaryContainer),
            const SizedBox(width: Space.m),
            Expanded(
              child: Text(
                s.signInToBook,
                style: context.text.titleSmall!.copyWith(color: context.colors.onSecondaryContainer),
              ),
            ),
            const SizedBox(width: Space.s),
            Container(
              padding: const EdgeInsets.symmetric(horizontal: Space.m, vertical: Space.xs),
              decoration: BoxDecoration(color: palette.gold, borderRadius: BorderRadius.circular(40)),
              child: Text(s.signIn, style: context.text.labelMedium!.copyWith(color: palette.onGold)),
            ),
          ],
        ),
      ),
    );
  }
}

/// The big "Book a wash" card (key `bookNow`).
class _BookHero extends StatelessWidget {
  const _BookHero({required this.onTap});

  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final palette = context.palette;
    final foreground = Colors.white;
    return Semantics(
      button: true,
      label: s.bookNow,
      hint: s.heroSubtitle,
      excludeSemantics: true,
      child: SurfaceCard(
        key: const Key('bookNow'),
        onTap: onTap,
        gradient: palette.hero,
        padding: EdgeInsets.zero,
        child: Stack(
          children: [
            PositionedDirectional(
              end: -24,
              bottom: -30,
              child: Icon(Icons.local_car_wash, size: 150, color: Colors.white.withValues(alpha: 0.08)),
            ),
            Padding(
              padding: const EdgeInsets.all(Space.xl - 4),
              child: Row(
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Container(
                          padding: const EdgeInsets.symmetric(horizontal: Space.s, vertical: Space.xxs),
                          decoration: BoxDecoration(color: palette.gold, borderRadius: BorderRadius.circular(40)),
                          child: Icon(Icons.auto_awesome, size: 16, color: palette.onGold),
                        ),
                        const SizedBox(height: Space.m),
                        Text(s.bookNow, style: context.text.headlineSmall!.copyWith(color: foreground)),
                        const SizedBox(height: Space.xs),
                        Text(
                          s.heroSubtitle,
                          style: context.text.bodyMedium!.copyWith(color: foreground.withValues(alpha: 0.85)),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(width: Space.m),
                  Container(
                    width: 52,
                    height: 52,
                    decoration: BoxDecoration(color: palette.gold, shape: BoxShape.circle),
                    child: Icon(Icons.adaptive.arrow_forward, color: palette.onGold),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

/// The next visit: date, service, car and the live step tracker.
class TrackingCard extends StatelessWidget {
  const TrackingCard({super.key, required this.booking, required this.onTap});

  final Booking booking;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final b = booking;
    return SurfaceCard(
      onTap: onTap,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              DateBlock(at: b.startsAt, highlight: true),
              const SizedBox(width: Space.m),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(b.packageName, style: context.text.titleMedium, maxLines: 1, overflow: TextOverflow.ellipsis),
                    const SizedBox(height: Space.xxs),
                    Text(
                      '${formatWeekday(businessTime(b.startsAt), locale)} · ${formatTime(b.startsAt, locale)}',
                      style: context.text.bodyMedium!.copyWith(fontFeatures: tabular),
                    ),
                    const SizedBox(height: Space.xs),
                    Wrap(
                      spacing: Space.s,
                      runSpacing: Space.xs,
                      crossAxisAlignment: WrapCrossAlignment.center,
                      children: [
                        Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            MakeLogo(makeId: b.makeId, size: 22),
                            const SizedBox(width: Space.xs + 2),
                            Flexible(child: Text(b.vehicle, style: context.text.bodySmall)),
                          ],
                        ),
                        PlateBox(b.plateNumber, dense: true),
                      ],
                    ),
                  ],
                ),
              ),
              StatusChip(label: s.status(b.status), color: statusColor(context, b.status)),
            ],
          ),
          const SizedBox(height: Space.l),
          StatusTracker(booking: b),
        ],
      ),
    );
  }
}

class _Services extends StatelessWidget {
  const _Services({required this.packages, required this.onDetails});

  final List<ServicePackage> packages;
  final Future<void> Function(ServicePackage package) onDetails;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    if (packages.isEmpty) {
      return EmptyState(icon: Icons.local_car_wash_outlined, title: s.noServices, compact: true);
    }
    final featured = packages.take(5).toList();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SectionHeader(title: s.ourServices, subtitle: s.servicesHint),
        SizedBox(
          height: packageCarouselHeight(context) + Space.l,
          child: ListView.separated(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter, vertical: Space.s),
            itemCount: featured.length,
            separatorBuilder: (_, _) => const SizedBox(width: Space.m),
            itemBuilder: (context, i) => PackageCard(
              package: featured[i],
              width: packages.length == 1 ? MediaQuery.sizeOf(context).width - Space.gutter * 2 : 280,
              onTap: () => onDetails(featured[i]),
            ),
          ),
        ),
        // With one service the carousel already shows everything.
        if (packages.length > 1) ...[
          SectionHeader(title: s.allServices),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
            child: Column(
              children: [
                for (final p in packages)
                  Padding(
                    padding: const EdgeInsets.only(bottom: Space.m),
                    child: ServiceRow(package: p, onTap: () => onDetails(p)),
                  ),
              ],
            ),
          ),
        ],
      ],
    );
  }
}

/// Fixed reasons to choose the service (no data needed).
class WhyUs extends StatelessWidget {
  const WhyUs({super.key});

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final palette = context.palette;
    final items = [
      (Icons.near_me_outlined, s.whyComeToYou, s.whyComeToYouHint, palette.info),
      (Icons.payments_outlined, s.whyCash, s.whyCashHint, palette.success),
      (Icons.verified_user_outlined, s.whyTeam, s.whyTeamHint, context.colors.primary),
      (Icons.eco_outlined, s.whyEco, s.whyEcoHint, palette.warning),
    ];
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SectionHeader(title: s.whyUs),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
          child: LayoutBuilder(
            builder: (context, constraints) {
              final width = (constraints.maxWidth - Space.m) / 2;
              return Wrap(
                spacing: Space.m,
                runSpacing: Space.m,
                children: [
                  for (final (icon, title, hint, color) in items)
                    SizedBox(
                      width: width,
                      child: SurfaceCard(
                        padding: const EdgeInsets.all(Space.m + 2),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            IconBadge(icon: icon, color: color, size: 40),
                            const SizedBox(height: Space.s),
                            Text(title, style: context.text.titleSmall),
                            Text(hint, style: context.text.bodySmall),
                          ],
                        ),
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
}
