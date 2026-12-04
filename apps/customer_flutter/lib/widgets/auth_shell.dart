import 'package:material_ui/material_ui.dart';

import '../design/app_theme.dart';
import '../design/tokens.dart';
import 'brand_logo.dart';

/// The sign-in look: a full-bleed brand header (gradient, logo, title) above a rounded sheet with the form.
class AuthShell extends StatelessWidget {
  const AuthShell({
    super.key,
    required this.title,
    required this.child,
    this.subtitle,
    this.leading,
    this.trailing,
    this.showLogo = true,
  });

  final String title;
  final String? subtitle;
  final Widget child;

  /// Corner buttons over the header (back/close on the start side, language or skip on the end side).
  final Widget Function(Color foreground)? leading;
  final Widget Function(Color foreground)? trailing;
  final bool showLogo;

  @override
  Widget build(BuildContext context) {
    final palette = context.palette;
    final foreground = onColor(palette.heroStart);
    final text = context.text;
    return Scaffold(
      backgroundColor: context.colors.surface,
      body: CustomScrollView(
        slivers: [
          SliverToBoxAdapter(
            child: DecoratedBox(
              decoration: BoxDecoration(gradient: palette.hero),
              child: SafeArea(
                bottom: false,
                child: Column(
                  children: [
                    Padding(
                      padding: const EdgeInsets.fromLTRB(Space.s, Space.s, Space.s, Space.xl),
                      child: Column(
                        children: [
                          SizedBox(
                            height: Space.tap + Space.s,
                            child: Row(
                              children: [
                                if (leading != null) leading!(foreground),
                                const Spacer(),
                                if (trailing != null) trailing!(foreground),
                                const SizedBox(width: Space.s),
                              ],
                            ),
                          ),
                          if (showLogo) ...[
                            Container(
                              padding: const EdgeInsets.all(Space.s),
                              decoration: BoxDecoration(
                                color: Colors.white,
                                borderRadius: BorderRadius.circular(24),
                                boxShadow: [
                                  BoxShadow(
                                    color: Colors.black.withValues(alpha: 0.18),
                                    blurRadius: 24,
                                    offset: const Offset(0, 8),
                                  ),
                                ],
                              ),
                              child: const BrandLogo(size: 64, decorative: true),
                            ),
                            const SizedBox(height: Space.l),
                          ],
                          Padding(
                            padding: const EdgeInsets.symmetric(horizontal: Space.xl),
                            child: Semantics(
                              header: true,
                              child: Text(
                                title,
                                textAlign: TextAlign.center,
                                style: text.headlineMedium!.copyWith(color: foreground),
                              ),
                            ),
                          ),
                          if (subtitle != null) ...[
                            const SizedBox(height: Space.xs),
                            Padding(
                              padding: const EdgeInsets.symmetric(horizontal: Space.xl),
                              child: Text(
                                subtitle!,
                                textAlign: TextAlign.center,
                                style: text.bodyLarge!.copyWith(color: foreground.withValues(alpha: 0.85)),
                              ),
                            ),
                          ],
                        ],
                      ),
                    ),
                    // The top of the sheet, so the form looks like it slides over the header.
                    Container(
                      height: Radii.sheet,
                      decoration: BoxDecoration(color: context.colors.surface, borderRadius: Radii.sheetTop),
                    ),
                  ],
                ),
              ),
            ),
          ),
          SliverToBoxAdapter(
            child: SafeArea(
              top: false,
              child: Padding(
                padding: const EdgeInsets.fromLTRB(Space.xl, Space.xs, Space.xl, Space.xl),
                child: Align(
                  alignment: Alignment.topCenter,
                  child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 420), child: child),
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
