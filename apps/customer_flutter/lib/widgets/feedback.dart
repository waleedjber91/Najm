import 'package:material_ui/material_ui.dart';

import '../api/api_client.dart';
import '../l10n/strings.dart';

/// User-facing text for an error from the API or the device.
String errorText(BuildContext context, Object error) {
  final s = S.of(context);
  if (error is ApiException) return error.title;
  if (error is OfflineException) return s.offline;
  if (error is UserMessage) return error.message;
  return s.somethingWrong;
}

void showError(BuildContext context, Object error) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(errorText(context, error)), behavior: SnackBarBehavior.floating));
}

void showMessage(BuildContext context, String message) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message), behavior: SnackBarBehavior.floating));
}

/// An error whose message is already written for the user.
class UserMessage implements Exception {
  UserMessage(this.message);

  final String message;
}

/// Loading, error with retry, or content.
class AsyncView<T> extends StatelessWidget {
  const AsyncView({super.key, required this.snapshot, required this.onRetry, required this.builder});

  final AsyncSnapshot<T> snapshot;
  final VoidCallback onRetry;
  final Widget Function(T data) builder;

  @override
  Widget build(BuildContext context) {
    if (snapshot.hasError) {
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(errorText(context, snapshot.error!), textAlign: TextAlign.center),
              const SizedBox(height: 12),
              FilledButton.tonal(onPressed: onRetry, child: Text(S.of(context).retry)),
            ],
          ),
        ),
      );
    }
    if (!snapshot.hasData) return const Center(child: CircularProgressIndicator());
    return builder(snapshot.data as T);
  }
}

class StatusChip extends StatelessWidget {
  const StatusChip({super.key, required this.label, required this.color});

  final String label;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
    decoration: BoxDecoration(color: color.withValues(alpha: 0.12), borderRadius: BorderRadius.circular(6)),
    child: Text(
      label,
      style: TextStyle(color: color, fontWeight: FontWeight.w600, fontSize: 12),
    ),
  );
}

/// Asks to confirm; true when the user agrees.
Future<bool> confirm(BuildContext context, String message, {String? okLabel, String? cancelLabel}) async {
  final s = S.of(context);
  final result = await showDialog<bool>(
    context: context,
    builder: (context) => AlertDialog(
      content: Text(message),
      actions: [
        TextButton(onPressed: () => Navigator.of(context).pop(false), child: Text(cancelLabel ?? s.cancel)),
        FilledButton(onPressed: () => Navigator.of(context).pop(true), child: Text(okLabel ?? s.done)),
      ],
    ),
  );
  return result ?? false;
}

/// A titled card section used on detail screens.
class Section extends StatelessWidget {
  const Section({super.key, required this.title, required this.child, this.trailing});

  final String title;
  final Widget child;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) => Card(
    margin: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
    child: Padding(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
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
