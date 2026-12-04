import 'package:latlong2/latlong.dart';
import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/map.dart';
import '../widgets/ui/ui.dart';

/// Opens the map so anyone (guests too) can see whether a place is served. The pin is never saved.
Future<void> checkCoverage(BuildContext context) async {
  final s = S.of(context);
  final api = AppScope.of(context).api;
  final point = await Navigator.of(context)
      .push<LatLng>(MaterialPageRoute(fullscreenDialog: true, builder: (_) => const MapPickerScreen()));
  if (point == null || !context.mounted) return;
  try {
    final coverage = await api.coverage(point.latitude, point.longitude);
    if (!context.mounted) return;
    showMessage(context, coverage.isCovered ? s.covered(coverage.areaName ?? '') : s.notCovered);
  } catch (e) {
    if (context.mounted) showError(context, e);
  }
}

/// A "Do we serve your area?" card that runs [checkCoverage].
class CoverageCheckCard extends StatelessWidget {
  const CoverageCheckCard({super.key});

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return SurfaceCard(
      key: const Key('checkCoverage'),
      onTap: () => checkCoverage(context),
      child: Row(
        children: [
          IconBadge(icon: Icons.travel_explore, color: context.palette.info, size: 40),
          const SizedBox(width: Space.m),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(s.checkCoverage, style: context.text.titleSmall),
                Text(s.checkCoverageHint, style: context.text.bodySmall),
              ],
            ),
          ),
          Icon(Icons.adaptive.arrow_forward, size: 18, color: context.palette.textMuted),
        ],
      ),
    );
  }
}

/// One service: picture, description, what it includes, the price for each car type and the extras.
/// Pops `true` when the customer taps "Book this package".
class PackageDetailsScreen extends StatefulWidget {
  const PackageDetailsScreen({super.key, required this.package});

  final ServicePackage package;

  @override
  State<PackageDetailsScreen> createState() => _PackageDetailsScreenState();
}

class _PackageDetailsScreenState extends State<PackageDetailsScreen> {
  Future<List<Named>>? _categories;
  Future<List<Extra>>? _extras;
  String? _category;

  ServicePackage get p => widget.package;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final api = AppScope.of(context).api;
    _categories = api.vehicleCategories();
    _category ??= p.prices.firstOrNull?.vehicleCategoryId;
    _loadExtras();
  }

  void _loadExtras() {
    _extras = AppScope.of(context).api.extras(vehicleCategoryId: _category);
  }

  void _pick(String id) => setState(() {
    _category = id;
    _loadExtras();
  });

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final price = _category == null ? null : p.priceFor(_category!);
    return Scaffold(
      body: CustomScrollView(
        slivers: [
          SliverAppBar(
            pinned: true,
            expandedHeight: 240,
            foregroundColor: Colors.white,
            backgroundColor: context.palette.heroStart,
            flexibleSpace: FlexibleSpaceBar(
              collapseMode: CollapseMode.pin,
              background: Hero(
                tag: packageHeroTag(p.id),
                child: PackageImage(url: p.imageUrl, height: 240 + MediaQuery.paddingOf(context).top),
              ),
            ),
          ),
          SliverPadding(
            padding: const EdgeInsets.fromLTRB(Space.gutter, Space.xl, Space.gutter, Space.xl),
            sliver: SliverList.list(
              children: [
                Text(p.name, style: context.text.headlineSmall),
                if (p.description != null && p.description!.isNotEmpty) ...[
                  const SizedBox(height: Space.s),
                  Text(p.description!, style: context.text.bodyLarge!.copyWith(color: context.palette.textSecondary)),
                ],
                if (p.features.isNotEmpty) ...[
                  const SizedBox(height: Space.xl),
                  Text(s.whatsIncluded, style: context.text.titleMedium),
                  const SizedBox(height: Space.s),
                  SurfaceCard(
                    child: Column(
                      children: [
                        for (final f in p.features)
                          Padding(
                            padding: const EdgeInsets.symmetric(vertical: Space.xs),
                            child: Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Icon(Icons.check_circle, size: 20, color: context.palette.success),
                                const SizedBox(width: Space.m),
                                Expanded(child: Text(f, style: context.text.bodyMedium)),
                              ],
                            ),
                          ),
                      ],
                    ),
                  ),
                ],
                const SizedBox(height: Space.xl),
                Text(s.yourCarType, style: context.text.titleMedium),
                const SizedBox(height: Space.s),
                FutureBuilder(
                  future: _categories,
                  builder: (context, snapshot) => AsyncView(
                    snapshot: snapshot,
                    onRetry: () => setState(() {
                      _categories = AppScope.of(context).api.vehicleCategories();
                    }),
                    loading: const SkeletonShimmer(child: SkeletonBox(height: Space.tap)),
                    builder: (categories) => Wrap(
                      spacing: Space.s,
                      runSpacing: Space.s,
                      children: [
                        for (final c in categories)
                          ChoiceChip(
                            key: Key('category-${c.id}'),
                            label: Text(c.name),
                            selected: c.id == _category,
                            onSelected: (_) => _pick(c.id),
                          ),
                      ],
                    ),
                  ),
                ),
                const SizedBox(height: Space.m),
                AnimatedSwitcher(
                  duration: Motion.of(context, Motion.fast),
                  child: price == null
                      ? Text(
                          s.notForThisCar,
                          key: const ValueKey('none'),
                          style: context.text.bodyMedium!.copyWith(color: context.colors.error),
                        )
                      : SurfaceCard(
                          key: ValueKey(_category),
                          color: context.colors.secondaryContainer,
                          child: Row(
                            children: [
                              Expanded(
                                child: PriceText(
                                  price.price,
                                  style: context.text.headlineSmall!.copyWith(
                                    color: context.colors.onSecondaryContainer,
                                  ),
                                ),
                              ),
                              Icon(Icons.schedule, size: 18, color: context.colors.onSecondaryContainer),
                              const SizedBox(width: Space.xs),
                              Text(
                                '${price.durationMinutes} ${s.minutes}',
                                style: context.text.titleSmall!.copyWith(color: context.colors.onSecondaryContainer),
                              ),
                            ],
                          ),
                        ),
                ),
                FutureBuilder(
                  future: _extras,
                  builder: (context, snapshot) {
                    final extras = [
                      for (final e in snapshot.data ?? const <Extra>[])
                        if (_category != null && e.priceFor(_category!) != null) (e, e.priceFor(_category!)!),
                    ];
                    if (extras.isEmpty) return const SizedBox.shrink();
                    return Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        const SizedBox(height: Space.xl),
                        Text(s.extras, style: context.text.titleMedium),
                        const SizedBox(height: Space.s),
                        SurfaceCard(
                          padding: const EdgeInsets.symmetric(horizontal: Space.l, vertical: Space.s),
                          child: Column(
                            children: [
                              for (final (e, price) in extras)
                                Padding(
                                  padding: const EdgeInsets.symmetric(vertical: Space.s),
                                  child: Row(
                                    children: [
                                      Expanded(
                                        child: Column(
                                          crossAxisAlignment: CrossAxisAlignment.start,
                                          children: [
                                            Text(e.name, style: context.text.titleSmall),
                                            if (e.description != null && e.description!.isNotEmpty)
                                              Text(e.description!, style: context.text.bodySmall),
                                          ],
                                        ),
                                      ),
                                      const SizedBox(width: Space.m),
                                      Text(
                                        '+${formatMoney(price.price)}',
                                        style: context.text.titleSmall!.copyWith(fontFeatures: tabular),
                                      ),
                                    ],
                                  ),
                                ),
                            ],
                          ),
                        ),
                      ],
                    );
                  },
                ),
                const SizedBox(height: Space.xl),
                const CoverageCheckCard(),
              ],
            ),
          ),
        ],
      ),
      bottomNavigationBar: StickyCtaBar(
        title: price == null ? null : PriceText(price.price, style: context.text.titleLarge),
        button: PrimaryButton(
          key: const Key('bookPackage'),
          label: s.bookThisPackage,
          tone: ButtonTone.gold,
          onPressed: () => Navigator.of(context).pop(true),
        ),
      ),
    );
  }
}
