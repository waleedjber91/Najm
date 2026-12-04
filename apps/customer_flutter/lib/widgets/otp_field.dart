import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../design/tokens.dart';

/// A 6-digit code shown as boxes. One hidden text field takes the input, so typing advances by itself and a
/// pasted or auto-filled code fills every box. The field carries [fieldKey].
class OtpField extends StatefulWidget {
  const OtpField({
    super.key,
    required this.controller,
    required this.label,
    this.fieldKey,
    this.length = 6,
    this.onCompleted,
    this.enabled = true,
  });

  final TextEditingController controller;
  final String label;
  final Key? fieldKey;
  final int length;
  final ValueChanged<String>? onCompleted;
  final bool enabled;

  @override
  State<OtpField> createState() => _OtpFieldState();
}

class _OtpFieldState extends State<OtpField> {
  final _focus = FocusNode();

  @override
  void initState() {
    super.initState();
    widget.controller.addListener(_changed);
    _focus.addListener(_changed);
  }

  @override
  void dispose() {
    widget.controller.removeListener(_changed);
    _focus.dispose();
    super.dispose();
  }

  void _changed() => setState(() {});

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final palette = context.palette;
    final value = widget.controller.text;
    final scale = MediaQuery.textScalerOf(context).scale(1).clamp(1.0, 1.3);
    return Directionality(
      textDirection: TextDirection.ltr,
      child: SizedBox(
        height: 58 * scale,
        child: Stack(
          children: [
            Row(
              children: [
                for (var i = 0; i < widget.length; i++) ...[
                  if (i > 0) const SizedBox(width: Space.s),
                  Expanded(
                    child: AnimatedContainer(
                      duration: Motion.of(context, Motion.fast),
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: i < value.length ? colors.primaryContainer.withValues(alpha: 0.5) : colors.surface,
                        borderRadius: Radii.controlAll,
                        border: Border.all(
                          color: _focus.hasFocus && i == value.length.clamp(0, widget.length - 1)
                              ? colors.primary
                              : palette.border,
                          width: _focus.hasFocus && i == value.length.clamp(0, widget.length - 1) ? 2 : 1.2,
                        ),
                      ),
                      child: Text(
                        i < value.length ? value[i] : '',
                        style: context.text.headlineSmall!.copyWith(fontFeatures: tabular),
                      ),
                    ),
                  ),
                ],
              ],
            ),
            // The real input, invisible, over the boxes so a tap focuses it and a long press can paste.
            Positioned.fill(
              child: Opacity(
                opacity: 0.011,
                child: TextField(
                  key: widget.fieldKey,
                  controller: widget.controller,
                  focusNode: _focus,
                  enabled: widget.enabled,
                  autofocus: true,
                  keyboardType: TextInputType.number,
                  autofillHints: const [AutofillHints.oneTimeCode],
                  maxLength: widget.length,
                  showCursor: false,
                  inputFormatters: [FilteringTextInputFormatter.digitsOnly],
                  decoration: InputDecoration(
                    labelText: widget.label,
                    counterText: '',
                    border: InputBorder.none,
                    enabledBorder: InputBorder.none,
                    focusedBorder: InputBorder.none,
                    filled: false,
                  ),
                  onChanged: (v) {
                    if (v.length == widget.length) widget.onCompleted?.call(v);
                  },
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
