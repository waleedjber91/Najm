import 'package:material_ui/material_ui.dart';

import '../api/models.dart';
import '../app_state.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/language_switch.dart';
import '../widgets/make_logo.dart';
import 'job_screen.dart';
import 'notifications_screen.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _tab = 0;
  int _unread = 0;
  final _notifications = GlobalKey<NotificationsTabState>();

  void _select(int i) {
    setState(() => _tab = i);
    if (i == 2) _notifications.currentState?.refresh();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Scaffold(
      body: IndexedStack(
        index: _tab,
        children: [
          const JobsTab(),
          const ShiftsTab(),
          NotificationsTab(key: _notifications, onUnreadChanged: (n) => setState(() => _unread = n)),
          const AccountTab(),
        ],
      ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tab,
        onDestinationSelected: _select,
        destinations: [
          NavigationDestination(icon: const Icon(Icons.assignment_outlined), label: s.jobs),
          NavigationDestination(icon: const Icon(Icons.schedule), label: s.shifts),
          NavigationDestination(
            icon: Badge(
              isLabelVisible: _unread > 0,
              label: Text(_unread > 99 ? '99+' : '$_unread'),
              child: const Icon(Icons.notifications_outlined),
            ),
            label: s.notifications,
          ),
          NavigationDestination(icon: const Icon(Icons.person_outline), label: s.account),
        ],
      ),
    );
  }
}

Color statusColor(JobStatus status) => switch (status) {
  JobStatus.confirmed => Colors.blue,
  JobStatus.onTheWay => Colors.indigo,
  JobStatus.arrived => Colors.teal,
  JobStatus.serviceStarted => Colors.orange.shade800,
  JobStatus.completed => Colors.green.shade700,
  JobStatus.cancelled => Colors.grey,
  JobStatus.customerUnavailable => Colors.red,
};

/// The jobs of one day; jobs still in progress from earlier days are included.
class JobsTab extends StatefulWidget {
  const JobsTab({super.key});

  @override
  State<JobsTab> createState() => _JobsTabState();
}

class _JobsTabState extends State<JobsTab> {
  late DateTime _day = _today();
  late Future<List<JobSummary>> _jobs;

  static DateTime _today() {
    final now = businessNow();
    return DateTime.utc(now.year, now.month, now.day);
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _load();
  }

  void _load() => _jobs = AppScope.of(context).api.jobs(isoDate(_day));

  Future<void> _refresh() async {
    setState(_load);
    await Future.wait([_jobs.catchError((_) => <JobSummary>[]), AppScope.of(context).loadMakeLogos()]);
  }

  void _move(int days) {
    _day = _day.add(Duration(days: days));
    _refresh();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final isToday = _day == _today();
    return Scaffold(
      appBar: AppBar(
        title: Text(s.jobs),
        bottom: PreferredSize(
          preferredSize: const Size.fromHeight(48),
          child: Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              IconButton(
                tooltip: S.of(context).previousDay,
                icon: const Icon(Icons.chevron_left),
                onPressed: () => _move(-1),
              ),
              TextButton(
                onPressed: isToday
                    ? null
                    : () {
                        _day = _today();
                        _refresh();
                      },
                child: Text(isToday ? '${s.today} · ${formatDay(_day, locale)}' : formatDay(_day, locale)),
              ),
              IconButton(
                tooltip: S.of(context).nextDay,
                icon: const Icon(Icons.chevron_right),
                onPressed: () => _move(1),
              ),
            ],
          ),
        ),
      ),
      body: FutureBuilder(
        future: _jobs,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: _refresh,
          builder: (jobs) => RefreshIndicator(
            onRefresh: _refresh,
            child: jobs.isEmpty
                ? ListView(
                    children: [
                      Padding(
                        padding: const EdgeInsets.all(48),
                        child: Center(child: Text(s.noJobs)),
                      ),
                    ],
                  )
                : ListView.separated(
                    padding: const EdgeInsets.all(12),
                    itemCount: jobs.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 8),
                    itemBuilder: (context, i) => _JobCard(
                      job: jobs[i],
                      onTap: () async {
                        await Navigator.of(context)
                            .push(MaterialPageRoute(builder: (_) => JobScreen(jobId: jobs[i].id)));
                        if (mounted) _refresh();
                      },
                    ),
                  ),
          ),
        ),
      ),
    );
  }
}

class _JobCard extends StatelessWidget {
  const _JobCard({required this.job, required this.onTap});

  final JobSummary job;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final text = Theme.of(context).textTheme;
    return Card(
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Text(
                    '${formatTime(job.startsAt, locale)} – ${formatTime(job.endsAt, locale)}',
                    style: text.titleMedium,
                  ),
                  const Spacer(),
                  StatusChip(label: s.status(job.status), color: statusColor(job.status)),
                ],
              ),
              const SizedBox(height: 6),
              Row(
                children: [
                  MakeLogo(makeId: job.makeId),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text('${job.package} · ${job.vehicle}', style: text.bodyLarge),
                        Text(job.plateNumber, style: text.bodyMedium?.copyWith(fontFamily: 'monospace')),
                      ],
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 4),
              Row(
                children: [
                  const Icon(Icons.place_outlined, size: 16),
                  const SizedBox(width: 4),
                  Expanded(child: Text([job.serviceArea, ?job.address].join(' · '), overflow: TextOverflow.ellipsis)),
                ],
              ),
              const SizedBox(height: 6),
              Row(
                children: [
                  Text('${formatMoney(job.amountDue)} ${s.jod}', style: text.titleSmall),
                  const SizedBox(width: 8),
                  StatusChip(
                    label: job.isPaid ? s.paid : s.unpaid,
                    color: job.isPaid ? Colors.green.shade700 : Colors.grey,
                  ),
                  const Spacer(),
                  if (job.needsAttention) StatusChip(label: s.needsAttention, color: Colors.red),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class ShiftsTab extends StatefulWidget {
  const ShiftsTab({super.key});

  @override
  State<ShiftsTab> createState() => _ShiftsTabState();
}

class _ShiftsTabState extends State<ShiftsTab> {
  late Future<List<Shift>> _shifts;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _shifts = AppScope.of(context).api.shifts();
  }

  Future<void> _refresh() async {
    setState(() => _shifts = AppScope.of(context).api.shifts());
    await _shifts.catchError((_) => <Shift>[]);
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    return Scaffold(
      appBar: AppBar(title: Text(s.shifts)),
      body: FutureBuilder(
        future: _shifts,
        builder: (context, snapshot) => AsyncView(
          snapshot: snapshot,
          onRetry: _refresh,
          builder: (shifts) => RefreshIndicator(
            onRefresh: _refresh,
            child: ListView(
              children: [
                if (shifts.isEmpty)
                  Padding(
                    padding: const EdgeInsets.all(48),
                    child: Center(child: Text(s.noShifts)),
                  ),
                for (final shift in shifts)
                  ListTile(
                    leading: const Icon(Icons.event),
                    title: Text(formatDay(businessTime(shift.startsAt), locale)),
                    subtitle: shift.notes == null ? null : Text(shift.notes!),
                    trailing: Text('${formatTime(shift.startsAt, locale)} – ${formatTime(shift.endsAt, locale)}'),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class AccountTab extends StatefulWidget {
  const AccountTab({super.key});

  @override
  State<AccountTab> createState() => _AccountTabState();
}

class _AccountTabState extends State<AccountTab> {
  late Future<EmployeeProfile> _me;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _me = AppScope.of(context).api.me();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final state = AppScope.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(s.account)),
      body: ListView(
        children: [
          FutureBuilder(
            future: _me,
            builder: (context, snapshot) => ListTile(
              leading: const CircleAvatar(child: Icon(Icons.person)),
              title: Text(snapshot.data?.fullName ?? '…'),
              subtitle: snapshot.data == null
                  ? null
                  : Text('${snapshot.data!.code} · ${snapshot.data!.mobile}', textDirection: TextDirection.ltr),
            ),
          ),
          const Divider(),
          ListTile(leading: const Icon(Icons.language), title: Text(s.language), trailing: const LanguageSwitch()),
          ListTile(leading: const Icon(Icons.logout), title: Text(s.signOut), onTap: state.signOut),
        ],
      ),
    );
  }
}
