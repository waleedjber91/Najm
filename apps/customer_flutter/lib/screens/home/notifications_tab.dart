import 'package:material_ui/material_ui.dart';

import '../../api/models.dart';
import '../../app_state.dart';
import '../../format.dart';
import '../../l10n/strings.dart';
import '../../widgets/feedback.dart';
import '../../widgets/ui/ui.dart';

/// The customer's notifications, grouped into Today and Earlier.
class NotificationsTab extends StatefulWidget {
  const NotificationsTab({super.key, required this.onOpen, required this.onUnreadChanged});

  final Future<void> Function(String bookingId) onOpen;
  final ValueChanged<int> onUnreadChanged;

  @override
  State<NotificationsTab> createState() => NotificationsTabState();
}

class NotificationsTabState extends State<NotificationsTab> {
  Future<NotificationPage>? _page;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _page ??= _fetch();
  }

  Future<NotificationPage> _fetch() async {
    final page = await AppScope.of(context).api.notifications();
    widget.onUnreadChanged(page.unread);
    return page;
  }

  Future<void> refresh() async {
    final next = _fetch();
    setState(() {
      _page = next;
    });
    await next.then((_) {}, onError: (_) {});
  }

  Future<void> _open(AppNotification n) async {
    final api = AppScope.of(context).api;
    if (!n.isRead) {
      try {
        await api.markNotificationRead(n.id);
      } catch (_) {
        // Read state is cosmetic.
      }
    }
    if (n.bookingId != null) await widget.onOpen(n.bookingId!);
    if (mounted) await refresh();
  }

  Future<void> _markAll() async {
    try {
      await AppScope.of(context).api.markAllNotificationsRead();
    } catch (e) {
      if (mounted) showError(context, e);
      return;
    }
    if (mounted) await refresh();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final now = businessNow();
    bool isToday(DateTime at) {
      final d = businessTime(at);
      return d.year == now.year && d.month == now.month && d.day == now.day;
    }

    return Scaffold(
      appBar: AppBar(
        title: Text(s.notifications),
        actions: [IconButton(tooltip: s.markAllRead, icon: const Icon(Icons.done_all), onPressed: _markAll)],
      ),
      body: FutureBuilder(
        future: _page,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: refresh,
          loading: const Padding(
            padding: EdgeInsets.only(top: Space.s),
            child: SkeletonList(count: 5, itemHeight: 76),
          ),
          builder: (page) {
            final today = page.items.where((n) => isToday(n.createdAt)).toList();
            final earlier = page.items.where((n) => !isToday(n.createdAt)).toList();
            return RefreshIndicator(
              onRefresh: refresh,
              child: page.items.isEmpty
                  ? ListView(
                      children: [
                        EmptyState(
                          icon: Icons.notifications_none_rounded,
                          title: s.noNotifications,
                          message: s.noNotificationsHint,
                        ),
                      ],
                    )
                  : ListView(
                      padding: const EdgeInsets.only(bottom: Space.xl),
                      children: [
                        for (final (title, items) in [(s.today, today), (s.earlier, earlier)])
                          if (items.isNotEmpty) ...[
                            SectionHeader(
                              title: title,
                              padding: const EdgeInsetsDirectional.fromSTEB(
                                Space.gutter,
                                Space.l,
                                Space.gutter,
                                Space.s,
                              ),
                            ),
                            for (final n in items)
                              Padding(
                                padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.s),
                                child: _NotificationTile(notification: n, onTap: () => _open(n)),
                              ),
                          ],
                      ],
                    ),
            );
          },
        ),
      ),
    );
  }
}

class _NotificationTile extends StatelessWidget {
  const _NotificationTile({required this.notification, required this.onTap});

  final AppNotification notification;
  final VoidCallback onTap;

  static (IconData, Color) _look(BuildContext context, String event) {
    final palette = context.palette;
    final colors = context.colors;
    return switch (event) {
      'booking.confirmed' => (Icons.event_available, colors.primary),
      'booking.rescheduled' => (Icons.update, colors.primary),
      'booking.cancelled' => (Icons.event_busy, colors.error),
      'booking.reminder' => (Icons.alarm, palette.warning),
      'visit.on_the_way' => (Icons.directions_car, palette.info),
      'visit.arrived' => (Icons.place, palette.info),
      'visit.started' => (Icons.local_car_wash, palette.info),
      'visit.completed' => (Icons.star_outline_rounded, palette.success),
      'payment.received' => (Icons.receipt_long, palette.success),
      _ => (Icons.notifications_outlined, palette.textSecondary),
    };
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final n = notification;
    final (icon, color) = _look(context, n.event);
    final colors = context.colors;
    return Semantics(
      label: n.isRead ? null : s.unread,
      child: SurfaceCard(
        onTap: onTap,
        padding: const EdgeInsets.all(Space.m),
        color: n.isRead ? null : Color.lerp(colors.surface, colors.primaryContainer, 0.45),
        shadow: n.isRead,
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              width: 44,
              height: 44,
              decoration: BoxDecoration(color: color.withValues(alpha: 0.14), shape: BoxShape.circle),
              child: Icon(icon, color: color, size: 22),
            ),
            const SizedBox(width: Space.m),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: Text(
                          n.title,
                          style: context.text.titleSmall!.copyWith(
                            fontWeight: n.isRead ? FontWeight.w500 : FontWeight.w700,
                          ),
                        ),
                      ),
                      const SizedBox(width: Space.s),
                      Text(
                        formatDateTime(n.createdAt, locale),
                        style: context.text.labelSmall!.copyWith(fontFeatures: tabular),
                      ),
                    ],
                  ),
                  const SizedBox(height: Space.xxs),
                  Text(n.body, style: context.text.bodyMedium!.copyWith(color: context.palette.textSecondary)),
                ],
              ),
            ),
            if (!n.isRead) ...[
              const SizedBox(width: Space.s),
              Padding(
                padding: const EdgeInsets.only(top: Space.xs),
                child: Container(
                  width: 10,
                  height: 10,
                  decoration: BoxDecoration(color: context.palette.gold, shape: BoxShape.circle),
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }
}
