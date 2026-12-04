import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';

/// A page section title, with an optional subtitle and a "See all"-style link.
class SectionHeader extends StatelessWidget {
  const SectionHeader({
    super.key,
    required this.title,
    this.subtitle,
    this.actionLabel,
    this.onAction,
    this.padding = const EdgeInsetsDirectional.fromSTEB(Space.gutter, Space.section, Space.s, Space.m),
  });

  final String title;
  final String? subtitle;
  final String? actionLabel;
  final VoidCallback? onAction;
  final EdgeInsetsGeometry padding;

  @override
  Widget build(BuildContext context) => Padding(
    padding: padding,
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.end,
      children: [
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Semantics(header: true, child: Text(title, style: context.text.titleLarge)),
              if (subtitle != null) ...[
                const SizedBox(height: Space.xxs),
                Text(subtitle!, style: context.text.bodySmall),
              ],
            ],
          ),
        ),
        if (actionLabel != null && onAction != null) TextButton(onPressed: onAction, child: Text(actionLabel!)),
      ],
    ),
  );
}
