import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';

enum ButtonTone { primary, gold, outlined, danger }

/// The main call to action: full width, 52 high, with a loading state that keeps its size.
class PrimaryButton extends StatelessWidget {
  const PrimaryButton({
    super.key,
    required this.label,
    required this.onPressed,
    this.icon,
    this.loading = false,
    this.tone = ButtonTone.primary,
    this.expand = true,
  });

  final String label;
  final VoidCallback? onPressed;
  final IconData? icon;
  final bool loading;
  final ButtonTone tone;
  final bool expand;

  @override
  Widget build(BuildContext context) {
    final palette = context.palette;
    final colors = context.colors;
    final enabled = onPressed != null && !loading;
    final style = switch (tone) {
      ButtonTone.gold => FilledButton.styleFrom(backgroundColor: palette.gold, foregroundColor: palette.onGold),
      ButtonTone.danger => FilledButton.styleFrom(backgroundColor: colors.error, foregroundColor: colors.onError),
      _ => null,
    };
    final foreground = switch (tone) {
      ButtonTone.gold => palette.onGold,
      ButtonTone.outlined => colors.primary,
      ButtonTone.danger => colors.onError,
      ButtonTone.primary => colors.onPrimary,
    };
    final content = loading
        ? SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.4, color: foreground))
        : Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              if (icon != null) ...[Icon(icon, size: 20), const SizedBox(width: Space.s)],
              Flexible(
                child: Text(label, overflow: TextOverflow.ellipsis, textAlign: TextAlign.center),
              ),
            ],
          );
    final Widget button = tone == ButtonTone.outlined
        ? OutlinedButton(onPressed: enabled ? onPressed : null, child: content)
        : FilledButton(style: style, onPressed: enabled ? onPressed : null, child: content);
    return Semantics(
      label: loading ? label : null,
      child: expand ? SizedBox(width: double.infinity, child: button) : button,
    );
  }
}
