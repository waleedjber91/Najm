import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';

/// The pinned bottom bar: a short summary on the leading side and the main button on the trailing side.
class StickyCtaBar extends StatelessWidget {
  const StickyCtaBar({super.key, required this.button, this.title, this.subtitle});

  final Widget button;
  final Widget? title;
  final String? subtitle;

  @override
  Widget build(BuildContext context) {
    final palette = context.palette;
    final hasSummary = title != null || subtitle != null;
    return DecoratedBox(
      decoration: BoxDecoration(
        color: context.colors.surface,
        borderRadius: const BorderRadius.vertical(top: Radius.circular(Radii.card)),
        boxShadow: [BoxShadow(color: palette.shadow, blurRadius: 20, offset: const Offset(0, -4))],
      ),
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(Space.gutter, Space.m, Space.gutter, Space.m),
          child: Row(
            children: [
              if (hasSummary) ...[
                Expanded(
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      if (subtitle != null)
                        Text(subtitle!, style: context.text.bodySmall, maxLines: 1, overflow: TextOverflow.ellipsis),
                      ?title,
                    ],
                  ),
                ),
                const SizedBox(width: Space.m),
                ConstrainedBox(
                  constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * 0.62),
                  child: button,
                ),
              ] else
                Expanded(child: button),
            ],
          ),
        ),
      ),
    );
  }
}
