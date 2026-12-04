import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';
import '../../format.dart';
import '../../l10n/strings.dart';

/// An amount in JOD: bold with tabular figures. Negative amounts (discounts) get a minus sign.
class PriceText extends StatelessWidget {
  const PriceText(this.amount, {super.key, this.style, this.color, this.currency = true, this.prefix = ''});

  final double amount;
  final TextStyle? style;
  final Color? color;
  final bool currency;

  /// Text before the number, such as "+".
  final String prefix;

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final base = style ?? context.text.titleMedium!;
    return Text(
      '$prefix${amount < 0 ? '−' : ''}${formatMoney(amount.abs())}${currency ? ' ${s.jod}' : ''}',
      style: base.copyWith(fontWeight: FontWeight.w700, fontFeatures: tabular, color: color),
      maxLines: 1,
    );
  }
}

/// A label and an amount on one line (receipts, totals).
class PriceRow extends StatelessWidget {
  const PriceRow({super.key, required this.label, required this.amount, this.total = false, this.color});

  final String label;
  final double amount;

  /// The emphasised final line.
  final bool total;
  final Color? color;

  @override
  Widget build(BuildContext context) {
    final text = context.text;
    final labelStyle = total
        ? text.titleMedium
        : text.bodyMedium!.copyWith(color: color ?? context.palette.textSecondary);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: Space.xs),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.baseline,
        textBaseline: TextBaseline.alphabetic,
        children: [
          Expanded(child: Text(label, style: labelStyle)),
          const SizedBox(width: Space.m),
          PriceText(
            amount,
            color: color,
            style: total ? text.titleLarge : text.bodyMedium!.copyWith(fontWeight: FontWeight.w600),
          ),
        ],
      ),
    );
  }
}
