import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';
import 'primary_button.dart';

/// Nothing to show yet: an icon in a soft circle, a title, a hint and an optional action.
class EmptyState extends StatelessWidget {
  const EmptyState({
    super.key,
    required this.icon,
    required this.title,
    this.message,
    this.actionLabel,
    this.onAction,
    this.actionKey,
    this.compact = false,
  });

  final IconData icon;
  final String title;
  final String? message;
  final String? actionLabel;
  final VoidCallback? onAction;
  final Key? actionKey;

  /// Smaller, for use inside a card.
  final bool compact;

  @override
  Widget build(BuildContext context) {
    final palette = context.palette;
    final size = compact ? 56.0 : 96.0;
    return Padding(
      padding: EdgeInsets.symmetric(horizontal: Space.xl, vertical: compact ? Space.l : Space.xxl),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(
            width: size,
            height: size,
            decoration: BoxDecoration(
              shape: BoxShape.circle,
              gradient: LinearGradient(
                colors: [context.colors.primaryContainer, palette.surfaceMuted],
                begin: Alignment.topCenter,
                end: Alignment.bottomCenter,
              ),
            ),
            child: Icon(icon, size: size * 0.46, color: context.colors.onPrimaryContainer),
          ),
          SizedBox(height: compact ? Space.m : Space.l),
          Text(title, style: compact ? context.text.titleMedium : context.text.titleLarge, textAlign: TextAlign.center),
          if (message != null) ...[
            const SizedBox(height: Space.s),
            Text(
              message!,
              style: context.text.bodyMedium!.copyWith(color: palette.textSecondary),
              textAlign: TextAlign.center,
            ),
          ],
          if (actionLabel != null && onAction != null) ...[
            const SizedBox(height: Space.xl),
            PrimaryButton(key: actionKey, label: actionLabel!, onPressed: onAction, expand: false),
          ],
        ],
      ),
    );
  }
}
