import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import 'job_screen.dart';

/// In-app notifications (new jobs, removed jobs, time changes). [onUnreadChanged] keeps the tab badge current.
class NotificationsTab extends StatefulWidget {
  const NotificationsTab({super.key, required this.onUnreadChanged});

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

  /// Reloads the list (also called by the home screen when the tab is opened).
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
        // Read state is cosmetic; opening still works.
      }
    }
    if (!mounted) return;
    if (n.opensJob) {
      await Navigator.of(context).push(MaterialPageRoute(builder: (_) => JobScreen(jobId: n.bookingId!)));
    }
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
    final locale = Localizations.localeOf(context).languageCode;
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
          builder: (page) => RefreshIndicator(
            onRefresh: refresh,
            child: page.items.isEmpty
                ? ListView(children: [
                    Padding(padding: const EdgeInsets.all(48), child: Center(child: Text(s.noNotifications))),
                  ])
                : ListView.separated(
                    itemCount: page.items.length,
                    separatorBuilder: (_, _) => const Divider(height: 1),
                    itemBuilder: (context, i) {
                      final n = page.items[i];
                      return ListTile(
                        leading: Icon(_icon(n.event), color: n.isRead ? Colors.grey : Theme.of(context).colorScheme.primary),
                        title: Text(n.title, style: TextStyle(fontWeight: n.isRead ? FontWeight.normal : FontWeight.bold)),
                        subtitle: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(n.body),
                          const SizedBox(height: 2),
                          Text(formatDateTime(n.createdAt, locale), style: Theme.of(context).textTheme.bodySmall),
                        ]),
                        isThreeLine: true,
                        trailing: n.isRead ? null : const Icon(Icons.circle, size: 10, color: Colors.blue),
                        onTap: () => _open(n),
                      );
                    },
                  ),
          ),
        ),
      ),
    );
  }

  static IconData _icon(String event) => switch (event) {
        'job.assigned' => Icons.assignment_add,
        'job.removed' => Icons.assignment_late_outlined,
        'job.rescheduled' => Icons.update,
        _ => Icons.notifications_outlined,
      };
}
