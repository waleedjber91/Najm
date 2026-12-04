import 'package:material_ui/material_ui.dart';

import '../api/branding.dart';
import '../api/models.dart';
import '../app_state.dart';
import '../design/app_theme.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/ui/ui.dart';

/// Debug builds only: every design-system component with sample data, in Arabic/English and light/dark.
/// Opened by a long press on the version text on the Account tab.
class GalleryScreen extends StatefulWidget {
  const GalleryScreen({super.key});

  @override
  State<GalleryScreen> createState() => _GalleryScreenState();
}

class _GalleryScreenState extends State<GalleryScreen> {
  late bool _arabic = true;
  bool _dark = false;
  late DateTime _day = _today;
  DateTime? _slot;
  int _selected = 0;
  bool _loading = false;

  static final _today = DateTime.utc(2026, 12, 5);

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _arabic = Localizations.localeOf(context).languageCode == 'ar';
  }

  static ServicePackage _package(String id, String name, {String? description, List<String> features = const []}) =>
      ServicePackage(
        id: id,
        categoryId: 'c',
        name: name,
        description: description,
        features: features,
        prices: [
          Price(vehicleCategoryId: 'sedan', price: 7.5, durationMinutes: 40),
          Price(vehicleCategoryId: 'suv', price: 9, durationMinutes: 50),
        ],
      );

  static Booking _booking(BookingStatus status, {bool started = true}) {
    final at = DateTime.utc(2026, 12, 5, 7);
    return Booking(
      id: 'b',
      reference: 'K7M2Q9XA',
      groupId: 'g',
      status: status,
      isPaid: status == BookingStatus.completed,
      startsAt: at,
      endsAt: at.add(const Duration(minutes: 45)),
      durationMinutes: 45,
      totalPrice: 8.5,
      subtotal: 8.5,
      discount: 0,
      vehicleId: 'v',
      vehicle: 'Toyota Corolla',
      plateNumber: '12-34567',
      serviceArea: 'Abdoun',
      latitude: 31.95,
      longitude: 35.87,
      lines: [BookingLine(isExtra: false, itemId: 'p', name: 'Express', price: 8.5)],
      canChange: true,
      changeDeadline: at,
      onTheWayAt: started ? at.subtract(const Duration(minutes: 20)) : null,
      arrivedAt: started ? at : null,
      serviceStartedAt: started && status != BookingStatus.arrived ? at.add(const Duration(minutes: 5)) : null,
      completedAt: status == BookingStatus.completed ? at.add(const Duration(minutes: 45)) : null,
    );
  }

  @override
  Widget build(BuildContext context) {
    final branding = AppScope.of(context).branding;
    return Theme(
      data: buildTheme(branding, _dark ? Brightness.dark : Brightness.light),
      child: Localizations.override(
        context: context,
        locale: Locale(_arabic ? 'ar' : 'en'),
        child: Builder(builder: (context) => _page(context, branding)),
      ),
    );
  }

  Widget _page(BuildContext context, Branding branding) {
    final s = S.of(context);
    final vehicle = Vehicle(
      id: 'v',
      category: const Named('sedan', 'Sedan'),
      make: const Named('t', 'Toyota'),
      model: const Named('c', 'Corolla'),
      color: const Named('w', 'White'),
      year: 2021,
      plateNumber: '12-34567',
      isDefault: true,
    );
    final packages = [
      _package('p1', 'Express Wash', description: 'Outside foam wash and hand dry', features: ['Foam', 'Rims', 'Dry']),
      _package('p2', 'Full Detail', features: ['Interior', 'Vacuum']),
    ];
    final slots = [for (var h = 6; h < 14; h++) Slot(DateTime.utc(2026, 12, 5, h), DateTime.utc(2026, 12, 5, h, 45))];
    Widget label(String text) => Padding(
      padding: const EdgeInsetsDirectional.fromSTEB(Space.gutter, Space.xl, Space.gutter, Space.s),
      child: Text(text, style: context.text.labelMedium!.copyWith(color: context.palette.textMuted)),
    );
    return Scaffold(
      appBar: AppBar(
        title: Text(s.componentGallery),
        actions: [
          IconButton(
            key: const Key('galleryLanguage'),
            tooltip: s.language,
            icon: const Icon(Icons.translate),
            onPressed: () => setState(() => _arabic = !_arabic),
          ),
          IconButton(
            key: const Key('galleryDark'),
            tooltip: s.darkMode,
            icon: Icon(_dark ? Icons.light_mode_outlined : Icons.dark_mode_outlined),
            onPressed: () => setState(() => _dark = !_dark),
          ),
        ],
      ),
      body: ListView(
        padding: const EdgeInsets.only(bottom: Space.xxxl),
        children: [
          SectionHeader(title: s.ourServices, subtitle: s.tagline, actionLabel: s.seeAll, onAction: () {}),
          SizedBox(
            height: packageCarouselHeight(context) + Space.l,
            child: ListView.separated(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.symmetric(horizontal: Space.gutter, vertical: Space.s),
              itemCount: packages.length,
              separatorBuilder: (_, _) => const SizedBox(width: Space.m),
              itemBuilder: (_, i) => PackageCard(package: packages[i], onTap: () {}, hero: false),
            ),
          ),
          label('PackageCard.list / ServiceRow'),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
            child: Column(
              children: [
                PackageCard(package: packages[0], onTap: () {}, variant: PackageCardVariant.list, hero: false),
                const SizedBox(height: Space.m),
                ServiceRow(package: packages[1], onTap: () {}),
              ],
            ),
          ),
          label('PrimaryButton'),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
            child: Column(
              children: [
                PrimaryButton(
                  label: s.bookNow,
                  icon: Icons.local_car_wash,
                  loading: _loading,
                  onPressed: () => setState(() => _loading = !_loading),
                ),
                const SizedBox(height: Space.s),
                PrimaryButton(label: s.bookThis, tone: ButtonTone.gold, onPressed: () {}),
                const SizedBox(height: Space.s),
                PrimaryButton(label: s.addVehicle, tone: ButtonTone.outlined, onPressed: () {}),
                const SizedBox(height: Space.s),
                PrimaryButton(label: s.cancelBooking, tone: ButtonTone.danger, onPressed: () {}),
              ],
            ),
          ),
          label('DayStrip / SlotGrid'),
          DayStrip(first: _today, count: 14, selected: _day, onSelected: (d) => setState(() => _day = d)),
          Padding(
            padding: const EdgeInsets.all(Space.gutter),
            child: SlotGrid(slots: slots, selected: _slot, onSelected: (x) => setState(() => _slot = x.startsAt)),
          ),
          label('SelectableCard / VehicleTile / AddressTile'),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: Space.gutter),
            child: Column(
              children: [
                SelectableCard(
                  selected: _selected == 0,
                  onTap: () => setState(() => _selected = 0),
                  child: VehicleTile(vehicle: vehicle),
                ),
                const SizedBox(height: Space.s),
                SelectableCard(
                  selected: _selected == 1,
                  onTap: () => setState(() => _selected = 1),
                  child: const AddressTile(label: 'Home', summary: 'Abdoun Circle · 7', isDefault: true),
                ),
              ],
            ),
          ),
          label('StatusTracker'),
          for (final b in [
            _booking(BookingStatus.confirmed, started: false),
            _booking(BookingStatus.serviceStarted),
            _booking(BookingStatus.completed),
            _booking(BookingStatus.customerUnavailable, started: false),
          ])
            Section(
              title: s.status(b.status),
              trailing: StatusChip(label: s.status(b.status), color: statusColor(context, b.status)),
              child: StatusTracker(booking: b),
            ),
          label('PriceRow'),
          Section(
            title: s.total,
            icon: Icons.receipt_long_outlined,
            child: Column(
              children: [
                PriceRow(label: s.subtotal, amount: 8.5),
                PriceRow(label: s.discount, amount: -0.85, color: context.palette.success),
                const Divider(),
                PriceRow(label: s.total, amount: 7.65, total: true),
              ],
            ),
          ),
          label('EmptyState / SkeletonList'),
          EmptyState(
            icon: Icons.event_note_outlined,
            title: s.noUpcoming,
            message: s.tagline,
            actionLabel: s.bookNow,
            onAction: () {},
          ),
          const SkeletonList(count: 2),
          const SkeletonList(count: 2, horizontal: true, itemHeight: 120),
        ],
      ),
      bottomNavigationBar: StickyCtaBar(
        subtitle: s.total,
        title: const PriceText(7.65),
        button: PrimaryButton(label: s.next, onPressed: () {}, expand: false),
      ),
    );
  }
}
