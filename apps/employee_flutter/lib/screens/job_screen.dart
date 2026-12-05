import 'package:material_ui/material_ui.dart';

import '../api/api_client.dart';
import '../api/models.dart';
import '../app_state.dart';
import '../device.dart';
import '../format.dart';
import '../l10n/strings.dart';
import '../widgets/feedback.dart';
import '../widgets/make_logo.dart';
import 'home_screen.dart' show statusColor;

/// One visit: the next step, customer and location, before/after photos and cash.
class JobScreen extends StatefulWidget {
  const JobScreen({super.key, required this.jobId});

  final String jobId;

  @override
  State<JobScreen> createState() => _JobScreenState();
}

class _JobScreenState extends State<JobScreen> {
  Job? _job;
  Object? _loadError;
  String? _busyLabel;

  /// Kept until the payment succeeds, so a retry after a dropped connection cannot record cash twice.
  String? _cashKey;

  ApiClient get _api => AppScope.of(context).api;
  S get _s => S.of(context);

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_job == null && _loadError == null) _reload();
  }

  Future<void> _reload() async {
    try {
      final job = await _api.job(widget.jobId);
      if (mounted) setState(() => (_job = job, _loadError = null));
    } catch (e) {
      if (!mounted) return;
      if (_job == null) {
        setState(() => _loadError = e);
      } else {
        showError(context, e);
      }
    }
  }

  /// Runs a step; on success shows the updated job, on failure the server's message.
  Future<void> _step(String label, Future<Job?> Function() action, {String? success}) async {
    if (_busyLabel != null) return;
    setState(() => _busyLabel = label);
    try {
      final job = await action();
      if (!mounted) return;
      if (job != null) setState(() => _job = job);
      if (success != null) showMessage(context, success);
    } catch (e) {
      if (!mounted) return;
      showError(context, e);
      // A step can fail because the job changed elsewhere (for example cancelled by operations).
      if (e is ApiException && e.status == 409) await _reload();
    } finally {
      if (mounted) setState(() => _busyLabel = null);
    }
  }

  Future<void> _setOff() => _step(_s.setOff, () => _api.setOff(widget.jobId));

  Future<void> _arrive() => _step(_s.gettingLocation, () async {
    final fix = await Device.location(_s);
    final job = await _api.arrive(widget.jobId, fix);
    if (mounted && job.arrival?.distanceMeters != null) {
      showMessage(context, _s.arrivalOk(job.arrival!.distanceMeters!.round()));
    }
    return job;
  });

  Future<void> _start() => _step(_s.startService, () => _api.startService(widget.jobId));

  Future<void> _complete() => _step(_s.complete, () => _api.complete(widget.jobId));

  Future<void> _customerUnavailable() async {
    final reason = await showDialog<String>(context: context, builder: (_) => const _ReasonDialog());
    if (reason == null || !mounted) return;
    await _step(_s.customerUnavailable, () => _api.customerUnavailable(widget.jobId, reason));
  }

  Future<void> _takePhoto(PhotoKind kind) => _step(_s.uploading, () async {
    final bytes = await Device.takePhoto(_s);
    if (bytes == null) return null;
    final capturedAt = DateTime.now();
    final fix = await Device.tryLocation(_s);
    await _api.uploadPhoto(widget.jobId, kind, bytes, capturedAt, fix);
    return _api.job(widget.jobId);
  });

  Future<void> _deletePhoto(Photo photo) => _step(_s.deletePhoto, () async {
    await _api.deletePhoto(widget.jobId, photo.id);
    return _api.job(widget.jobId);
  });

  Future<void> _collectCash() async {
    final job = _job!;
    final amount = formatMoney(job.totalPrice);
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(_s.collectCash),
        content: Text(_s.confirmCash(amount), style: Theme.of(context).textTheme.titleMedium),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: Text(_s.cancel)),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: Text(_s.cashReceived)),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    _cashKey ??= ApiClient.newIdempotencyKey();
    Receipt? receipt;
    await _step(_s.collectCash, () async {
      receipt = await _api.recordCash(widget.jobId, job.totalPrice, _cashKey!);
      _cashKey = null;
      return _api.job(widget.jobId);
    });
    if (receipt != null && mounted) {
      await showDialog<void>(
        context: context,
        builder: (_) => ReceiptDialog(receipt: receipt!),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = _s;
    final job = _job;
    return Scaffold(
      appBar: AppBar(
        title: Text(job?.reference ?? ''),
        actions: [
          IconButton(
            tooltip: S.of(context).refresh,
            icon: const Icon(Icons.refresh),
            onPressed: _busyLabel == null ? _reload : null,
          ),
        ],
        bottom: _busyLabel == null
            ? null
            : const PreferredSize(preferredSize: Size.fromHeight(4), child: LinearProgressIndicator()),
      ),
      body: job == null
          ? AsyncView<Job>(
              snapshot: _loadError == null
                  ? const AsyncSnapshot.waiting()
                  : AsyncSnapshot.withError(ConnectionState.done, _loadError!),
              onRetry: () {
                setState(() => _loadError = null);
                _reload();
              },
              builder: (_) => const SizedBox(),
            )
          : RefreshIndicator(
              onRefresh: _reload,
              child: ListView(
                padding: const EdgeInsets.all(12),
                children: [
                  _Header(job: job),
                  if (job.needsAttention && !job.status.isFinished)
                    _Banner(text: s.attentionBlocked, color: Colors.red),
                  _NextStep(
                    job: job,
                    busy: _busyLabel != null,
                    onSetOff: _setOff,
                    onArrive: _arrive,
                    onStart: _start,
                    onComplete: _complete,
                  ),
                  if (job.status.index >= JobStatus.arrived.index && job.status != JobStatus.cancelled)
                    _PhotoSection(
                      job: job,
                      kind: PhotoKind.before,
                      open: job.status == JobStatus.arrived,
                      busy: _busyLabel != null,
                      onTake: () => _takePhoto(PhotoKind.before),
                      onDelete: _deletePhoto,
                    ),
                  if (job.status == JobStatus.serviceStarted || job.status == JobStatus.completed)
                    _PhotoSection(
                      job: job,
                      kind: PhotoKind.after,
                      open: job.status == JobStatus.serviceStarted,
                      busy: _busyLabel != null,
                      onTake: () => _takePhoto(PhotoKind.after),
                      onDelete: _deletePhoto,
                    ),
                  if (job.status.canCollectCash || job.isPaid)
                    _CashCard(job: job, busy: _busyLabel != null, onCollect: _collectCash),
                  _CustomerCard(job: job),
                  _LocationCard(job: job),
                  _ServicesCard(job: job),
                  if (job.status == JobStatus.arrived)
                    Padding(
                      padding: const EdgeInsets.symmetric(vertical: 8),
                      child: TextButton.icon(
                        style: TextButton.styleFrom(foregroundColor: Colors.red),
                        icon: const Icon(Icons.person_off_outlined),
                        label: Text(s.customerUnavailable),
                        onPressed: _busyLabel == null ? _customerUnavailable : null,
                      ),
                    ),
                  const SizedBox(height: 24),
                ],
              ),
            ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.job});

  final Job job;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 8),
      child: Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(formatDay(businessTime(job.startsAt), locale), style: text.bodyMedium),
                Text(
                  '${formatTime(job.startsAt, locale)} – ${formatTime(job.endsAt, locale)}',
                  style: text.headlineSmall,
                ),
              ],
            ),
          ),
          StatusChip(label: s.status(job.status), color: statusColor(job.status)),
        ],
      ),
    );
  }
}

class _Banner extends StatelessWidget {
  const _Banner({required this.text, required this.color});

  final String text;
  final Color color;

  @override
  Widget build(BuildContext context) => Card(
    color: color.withValues(alpha: 0.08),
    child: Padding(
      padding: const EdgeInsets.all(12),
      child: Row(
        children: [
          Icon(Icons.info_outline, color: color),
          const SizedBox(width: 8),
          Expanded(
            child: Text(text, style: TextStyle(color: color)),
          ),
        ],
      ),
    ),
  );
}

/// The single primary action for the current status.
class _NextStep extends StatelessWidget {
  const _NextStep({
    required this.job,
    required this.busy,
    required this.onSetOff,
    required this.onArrive,
    required this.onStart,
    required this.onComplete,
  });

  final Job job;
  final bool busy;
  final VoidCallback onSetOff;
  final VoidCallback onArrive;
  final VoidCallback onStart;
  final VoidCallback onComplete;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final blocked = busy || job.needsAttention;
    final before = job.photosOf(PhotoKind.before).length;
    final after = job.photosOf(PhotoKind.after).length;

    Widget button(String label, IconData icon, VoidCallback? onPressed, {String? hint}) => Padding(
      padding: const EdgeInsets.symmetric(vertical: 8),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          FilledButton.icon(
            style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(56)),
            icon: Icon(icon),
            label: Text(label, style: const TextStyle(fontSize: 18)),
            onPressed: onPressed,
          ),
          if (hint != null)
            Padding(
              padding: const EdgeInsets.only(top: 6),
              child: Text(hint, textAlign: TextAlign.center, style: Theme.of(context).textTheme.bodySmall),
            ),
        ],
      ),
    );

    switch (job.status) {
      case JobStatus.confirmed:
        final early = DateTime.now().isBefore(job.canSetOffFrom);
        return button(
          s.setOff,
          Icons.directions_car,
          blocked ? null : onSetOff,
          hint: early ? s.setOffFrom(formatTime(job.canSetOffFrom, locale)) : null,
        );
      case JobStatus.onTheWay:
        return button(s.arrived, Icons.where_to_vote, blocked ? null : onArrive);
      case JobStatus.arrived:
        final ready = before >= job.requirements.minBeforePhotos;
        return Column(
          children: [
            if (job.arrival != null) _ArrivalNote(arrival: job.arrival!),
            button(
              s.startService,
              Icons.play_arrow,
              blocked || !ready ? null : onStart,
              hint: ready ? null : s.photosNeeded,
            ),
          ],
        );
      case JobStatus.serviceStarted:
        final ready = after >= job.requirements.minAfterPhotos;
        return button(
          s.complete,
          Icons.check_circle,
          blocked || !ready ? null : onComplete,
          hint: ready ? null : s.photosNeeded,
        );
      case JobStatus.completed:
      case JobStatus.cancelled:
      case JobStatus.customerUnavailable:
        return _Banner(text: s.finished, color: statusColor(job.status));
    }
  }
}

class _ArrivalNote extends StatelessWidget {
  const _ArrivalNote({required this.arrival});

  final Arrival arrival;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final text = arrival.overridden ? s.arrivalOverridden : s.arrivalOk((arrival.distanceMeters ?? 0).round());
    return Row(
      children: [
        Icon(Icons.verified, color: Colors.green.shade700, size: 18),
        const SizedBox(width: 6),
        Expanded(
          child: Text(text, style: TextStyle(color: Colors.green.shade800)),
        ),
      ],
    );
  }
}

class _Section extends StatelessWidget {
  const _Section({required this.title, required this.child, this.trailing});

  final String title;
  final Widget child;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) => Card(
    child: Padding(
      padding: const EdgeInsets.all(14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(child: Text(title, style: Theme.of(context).textTheme.titleMedium)),
              ?trailing,
            ],
          ),
          const SizedBox(height: 8),
          child,
        ],
      ),
    ),
  );
}

class _PhotoSection extends StatelessWidget {
  const _PhotoSection({
    required this.job,
    required this.kind,
    required this.open,
    required this.busy,
    required this.onTake,
    required this.onDelete,
  });

  final Job job;
  final PhotoKind kind;
  final bool open;
  final bool busy;
  final VoidCallback onTake;
  final void Function(Photo) onDelete;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final api = AppScope.of(context).api;
    final photos = job.photosOf(kind);
    final min = kind == PhotoKind.before ? job.requirements.minBeforePhotos : job.requirements.minAfterPhotos;
    final full = photos.length >= job.requirements.maxPhotosPerKind;
    return _Section(
      title: kind == PhotoKind.before ? s.beforePhotos : s.afterPhotos,
      trailing: StatusChip(
        label: s.photosCount(photos.length, min),
        color: photos.length >= min ? Colors.green.shade700 : Colors.orange.shade800,
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (photos.isNotEmpty)
            SizedBox(
              height: 96,
              child: ListView.separated(
                scrollDirection: Axis.horizontal,
                itemCount: photos.length,
                separatorBuilder: (_, _) => const SizedBox(width: 8),
                itemBuilder: (context, i) => GestureDetector(
                  onTap: () => showDialog<void>(
                    context: context,
                    builder: (_) => _PhotoDialog(
                      url: api.absolute(photos[i].url),
                      onDelete: open && !busy
                          ? () {
                              Navigator.pop(context);
                              onDelete(photos[i]);
                            }
                          : null,
                    ),
                  ),
                  child: ClipRRect(
                    borderRadius: BorderRadius.circular(8),
                    child: Image.network(
                      api.absolute(photos[i].url),
                      width: 96,
                      height: 96,
                      fit: BoxFit.cover,
                      errorBuilder: (_, _, _) => const SizedBox(width: 96, child: Icon(Icons.broken_image)),
                    ),
                  ),
                ),
              ),
            ),
          if (open) ...[
            const SizedBox(height: 8),
            OutlinedButton.icon(
              icon: const Icon(Icons.photo_camera),
              label: Text(s.takePhoto),
              onPressed: busy || full ? null : onTake,
            ),
          ],
        ],
      ),
    );
  }
}

class _PhotoDialog extends StatelessWidget {
  const _PhotoDialog({required this.url, this.onDelete});

  final String url;
  final VoidCallback? onDelete;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return Dialog(
      clipBehavior: Clip.antiAlias,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          InteractiveViewer(child: Image.network(url, fit: BoxFit.contain)),
          OverflowBar(
            alignment: MainAxisAlignment.end,
            children: [
              if (onDelete != null)
                TextButton.icon(
                  style: TextButton.styleFrom(foregroundColor: Colors.red),
                  icon: const Icon(Icons.delete_outline),
                  label: Text(s.deletePhoto),
                  onPressed: onDelete,
                ),
              TextButton(onPressed: () => Navigator.pop(context), child: Text(s.done)),
            ],
          ),
        ],
      ),
    );
  }
}

class _CashCard extends StatelessWidget {
  const _CashCard({required this.job, required this.busy, required this.onCollect});

  final Job job;
  final bool busy;
  final VoidCallback onCollect;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return _Section(
      title: s.cash,
      trailing: StatusChip(
        label: job.isPaid ? s.paid : s.unpaid,
        color: job.isPaid ? Colors.green.shade700 : Colors.grey,
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(s.amountDue(formatMoney(job.totalPrice)), style: Theme.of(context).textTheme.titleLarge),
          if (!job.isPaid) ...[
            const SizedBox(height: 8),
            FilledButton.tonalIcon(
              icon: const Icon(Icons.payments_outlined),
              label: Text(s.collectCash),
              onPressed: busy ? null : onCollect,
            ),
          ] else
            Padding(
              padding: const EdgeInsets.only(top: 4),
              child: Row(
                children: [
                  Icon(Icons.check_circle, color: Colors.green.shade700, size: 18),
                  const SizedBox(width: 6),
                  Text(s.cashPaid),
                ],
              ),
            ),
        ],
      ),
    );
  }
}

class _CustomerCard extends StatelessWidget {
  const _CustomerCard({required this.job});

  final Job job;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final mobile = job.customerMobile;
    return _Section(
      title: s.customer,
      child: mobile == null && job.customerName == null
          ? Text(s.contactLater, style: Theme.of(context).textTheme.bodySmall)
          : Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                if (job.customerName != null) Text(job.customerName!, style: Theme.of(context).textTheme.bodyLarge),
                if (mobile != null) ...[
                  Text(mobile, textDirection: TextDirection.ltr),
                  const SizedBox(height: 8),
                  Wrap(
                    spacing: 8,
                    children: [
                      OutlinedButton.icon(
                        icon: const Icon(Icons.call),
                        label: Text(s.call),
                        onPressed: () => Device.call(mobile),
                      ),
                      OutlinedButton.icon(
                        icon: const Icon(Icons.chat_outlined),
                        label: Text(s.whatsapp),
                        onPressed: () => Device.whatsapp(mobile),
                      ),
                    ],
                  ),
                ],
              ],
            ),
    );
  }
}

class _LocationCard extends StatelessWidget {
  const _LocationCard({required this.job});

  final Job job;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final location = job.location;
    return _Section(
      title: s.location,
      trailing: FilledButton.tonalIcon(
        icon: const Icon(Icons.navigation_outlined),
        label: Text(s.navigate),
        onPressed: () => Device.navigateTo(location.latitude, location.longitude),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(location.serviceArea, style: Theme.of(context).textTheme.bodyLarge),
          for (final part in location.details.entries) _Detail(label: s.addressPart(part.key), value: part.value),
        ],
      ),
    );
  }
}

class _ServicesCard extends StatelessWidget {
  const _ServicesCard({required this.job});

  final Job job;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final text = Theme.of(context).textTheme;
    return _Section(
      title: s.vehicle,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              MakeLogo(makeId: job.makeId, size: 48),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(job.vehicleTitle, style: text.bodyLarge),
                    Text(job.plateNumber, style: text.bodyMedium?.copyWith(fontFamily: 'monospace')),
                  ],
                ),
              ),
            ],
          ),
          const Divider(height: 20),
          Text(s.services, style: text.titleSmall),
          for (final line in job.lines)
            Row(
              children: [
                Expanded(child: Text(line.name)),
                Text(formatMoney(line.price)),
              ],
            ),
          const SizedBox(height: 4),
          Row(
            children: [
              Expanded(child: Text(s.total, style: text.titleSmall)),
              Text('${formatMoney(job.totalPrice)} ${s.jod}', style: text.titleSmall),
            ],
          ),
          if (job.notes != null) ...[const Divider(height: 20), _Detail(label: s.notes, value: job.notes!)],
        ],
      ),
    );
  }
}

class _Detail extends StatelessWidget {
  const _Detail({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(top: 4),
    child: Text.rich(
      TextSpan(
        children: [
          TextSpan(
            text: '$label: ',
            style: const TextStyle(fontWeight: FontWeight.w600),
          ),
          TextSpan(text: value),
        ],
      ),
    ),
  );
}

class _ReasonDialog extends StatefulWidget {
  const _ReasonDialog();

  @override
  State<_ReasonDialog> createState() => _ReasonDialogState();
}

class _ReasonDialogState extends State<_ReasonDialog> {
  final _reason = TextEditingController();

  @override
  void dispose() {
    _reason.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    return AlertDialog(
      title: Text(s.customerUnavailable),
      content: TextField(
        controller: _reason,
        autofocus: true,
        maxLength: 300,
        maxLines: 3,
        decoration: InputDecoration(labelText: s.customerUnavailableReason),
        onChanged: (_) => setState(() {}),
      ),
      actions: [
        TextButton(onPressed: () => Navigator.pop(context), child: Text(s.cancel)),
        FilledButton(
          onPressed: _reason.text.trim().isEmpty ? null : () => Navigator.pop(context, _reason.text.trim()),
          child: Text(s.confirm),
        ),
      ],
    );
  }
}

/// The customer's receipt, shown after cash is recorded.
class ReceiptDialog extends StatelessWidget {
  const ReceiptDialog({super.key, required this.receipt});

  final Receipt receipt;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final locale = Localizations.localeOf(context).languageCode;
    final text = Theme.of(context).textTheme;
    return AlertDialog(
      icon: Icon(Icons.receipt_long, color: Colors.green.shade700, size: 40),
      title: Text(s.receipt),
      content: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          _Detail(label: s.receiptNumber, value: receipt.receiptNumber),
          _Detail(label: s.reference, value: receipt.bookingReference),
          Text(formatDateTime(receipt.paidAt, locale), style: text.bodySmall),
          const Divider(height: 20),
          for (final line in receipt.lines)
            Row(
              children: [
                Expanded(child: Text(line.name)),
                Text(formatMoney(line.price)),
              ],
            ),
          const Divider(height: 20),
          Row(
            children: [
              Expanded(child: Text(s.total, style: text.titleMedium)),
              Text('${formatMoney(receipt.amount)} ${receipt.currency}', style: text.titleMedium),
            ],
          ),
          if (receipt.collectedBy != null) _Detail(label: s.collectedBy, value: receipt.collectedBy!),
        ],
      ),
      actions: [FilledButton(onPressed: () => Navigator.pop(context), child: Text(s.done))],
    );
  }
}
