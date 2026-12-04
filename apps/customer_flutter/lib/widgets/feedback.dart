import 'package:material_ui/material_ui.dart';

import '../api/api_client.dart';
import '../design/tokens.dart';
import '../l10n/strings.dart';
import 'ui/surface_card.dart';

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
  const AsyncView({super.key, required this.snapshot, required this.onRetry, required this.builder, this.loading});

  final AsyncSnapshot<T> snapshot;
  final VoidCallback onRetry;
  final Widget Function(T data) builder;

  /// Shown while loading (a skeleton); a spinner by default.
  final Widget? loading;

  @override
  Widget build(BuildContext context) {
    if (snapshot.hasError) {
      final offline = snapshot.error is OfflineException;
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(Space.xl),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(
                offline ? Icons.wifi_off_rounded : Icons.error_outline_rounded,
                size: 40,
                color: context.palette.textMuted,
              ),
              const SizedBox(height: Space.m),
              Text(errorText(context, snapshot.error!), textAlign: TextAlign.center, style: context.text.bodyMedium),
              const SizedBox(height: Space.l),
              OutlinedButton.icon(
                onPressed: onRetry,
                icon: const Icon(Icons.refresh),
                label: Text(S.of(context).retry),
              ),
            ],
          ),
        ),
      );
    }
    if (!snapshot.hasData) {
      return loading ??
          const Center(
            child: Padding(padding: EdgeInsets.all(Space.xl), child: CircularProgressIndicator()),
          );
    }
    return builder(snapshot.data as T);
  }
}

/// A small rounded label in a status colour, with a dot.
class StatusChip extends StatelessWidget {
  const StatusChip({super.key, required this.label, required this.color, this.icon});

  final String label;
  final Color color;
  final IconData? icon;

  @override
  Widget build(BuildContext context) {
    final dark = Theme.of(context).brightness == Brightness.dark;
    final foreground = dark ? Color.lerp(color, Colors.white, 0.35)! : color;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: Space.s + 2, vertical: Space.xs),
      decoration: BoxDecoration(
        color: color.withValues(alpha: dark ? 0.22 : 0.12),
        borderRadius: BorderRadius.circular(40),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (icon != null)
            Icon(icon, size: 14, color: foreground)
          else
            Container(
              width: 7,
              height: 7,
              decoration: BoxDecoration(color: foreground, shape: BoxShape.circle),
            ),
          const SizedBox(width: Space.xs + 2),
          Flexible(
            child: Text(
              label,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: context.text.labelMedium!.copyWith(color: foreground, fontSize: 12),
            ),
          ),
        ],
      ),
    );
  }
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
  const Section({super.key, required this.title, required this.child, this.trailing, this.icon});

  final String title;
  final Widget child;
  final Widget? trailing;
  final IconData? icon;

  @override
  Widget build(BuildContext context) => SurfaceCard(
    margin: const EdgeInsets.symmetric(horizontal: Space.gutter, vertical: Space.s - 2),
    padding: const EdgeInsets.all(Space.l),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            if (icon != null) ...[Icon(icon, size: 20, color: context.colors.primary), const SizedBox(width: Space.s)],
            Expanded(
              child: Semantics(header: true, child: Text(title, style: context.text.titleMedium)),
            ),
            ?trailing,
          ],
        ),
        const SizedBox(height: Space.m),
        child,
      ],
    ),
  );
}
