import 'package:material_ui/material_ui.dart';

import '../../design/tokens.dart';

/// A dashed line, as on a paper receipt.
class DashedDivider extends StatelessWidget {
  const DashedDivider({super.key});

  @override
  Widget build(BuildContext context) => ExcludeSemantics(
    child: LayoutBuilder(
      builder: (context, constraints) {
        final count = (constraints.maxWidth / 8).floor();
        return Row(
          children: [
            for (var i = 0; i < count; i++)
              Expanded(
                child: Container(
                  height: 1.2,
                  margin: const EdgeInsets.symmetric(horizontal: 2),
                  color: context.palette.border,
                ),
              ),
          ],
        );
      },
    ),
  );
}
