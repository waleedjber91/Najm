import 'package:material_ui/material_ui.dart';

import '../app_state.dart';
import '../l10n/strings.dart';
import '../widgets/brand_logo.dart';
import '../widgets/ui/ui.dart';
import 'sign_in_flow.dart';

/// Shown once on the first launch: language, three short slides, then browse or sign in.
class WelcomeScreen extends StatefulWidget {
  const WelcomeScreen({super.key});

  @override
  State<WelcomeScreen> createState() => _WelcomeScreenState();
}

class _WelcomeScreenState extends State<WelcomeScreen> {
  final _pages = PageController();
  int _page = 0;

  @override
  void dispose() {
    _pages.dispose();
    super.dispose();
  }

  Future<void> _signIn() async {
    final state = AppScope.of(context);
    // Closing the sign-in still leaves the welcome: the customer can browse as a guest.
    await requireSignIn(context);
    await state.finishWelcome();
  }

  @override
  Widget build(BuildContext context) {
    final s = S.of(context);
    final state = AppScope.of(context);
    final palette = context.palette;
    final slides = [
      (Icons.near_me_outlined, s.slideComeTitle, s.slideComeBody),
      (Icons.payments_outlined, s.slideCashTitle, s.slideCashBody),
      (Icons.verified_user_outlined, s.slideTeamTitle, s.slideTeamBody),
    ];
    return Scaffold(
      body: Container(
        decoration: BoxDecoration(gradient: palette.hero),
        child: SafeArea(
          child: Column(
            children: [
              Padding(
                padding: const EdgeInsets.fromLTRB(Space.gutter, Space.m, Space.gutter, 0),
                child: Row(
                  children: [
                    Container(
                      padding: const EdgeInsets.all(Space.xs),
                      decoration: const BoxDecoration(color: Colors.white, borderRadius: Radii.controlAll),
                      child: const BrandLogo(size: 36, decorative: true),
                    ),
                    const SizedBox(width: Space.s),
                    Expanded(
                      child: Text(
                        state.appName,
                        style: context.text.titleLarge!.copyWith(color: Colors.white),
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: Space.l),
              Text(s.chooseLanguage, style: context.text.labelLarge!.copyWith(color: Colors.white70)),
              const SizedBox(height: Space.s),
              _LanguageChoice(code: state.locale.languageCode, onChanged: state.setLanguage),
              Expanded(
                child: PageView(
                  controller: _pages,
                  onPageChanged: (i) => setState(() {
                    _page = i;
                  }),
                  children: [for (final (icon, title, body) in slides) _Slide(icon: icon, title: title, body: body)],
                ),
              ),
              _Dots(count: slides.length, index: _page),
              Container(
                margin: const EdgeInsets.only(top: Space.l),
                padding: const EdgeInsets.fromLTRB(Space.gutter, Space.xl, Space.gutter, Space.l),
                decoration: BoxDecoration(color: context.colors.surface, borderRadius: Radii.sheetTop),
                child: SafeArea(
                  top: false,
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      PrimaryButton(
                        key: const Key('browse'),
                        label: s.browseServices,
                        icon: Icons.local_car_wash_outlined,
                        onPressed: state.finishWelcome,
                      ),
                      const SizedBox(height: Space.m),
                      PrimaryButton(
                        key: const Key('welcomeSignIn'),
                        label: s.signIn,
                        tone: ButtonTone.outlined,
                        onPressed: _signIn,
                      ),
                    ],
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// العربية | English, the selected one filled in gold.
class _LanguageChoice extends StatelessWidget {
  const _LanguageChoice({required this.code, required this.onChanged});

  final String code;
  final ValueChanged<String> onChanged;

  @override
  Widget build(BuildContext context) {
    final palette = context.palette;
    Widget option(String value, String label) {
      final selected = code == value;
      return Semantics(
        selected: selected,
        button: true,
        child: Material(
          color: selected ? palette.gold : Colors.white.withValues(alpha: 0.14),
          shape: const StadiumBorder(),
          child: InkWell(
            key: Key('language-$value'),
            customBorder: const StadiumBorder(),
            onTap: () => onChanged(value),
            child: ConstrainedBox(
              constraints: const BoxConstraints(minHeight: Space.tap, minWidth: 110),
              child: Center(
                widthFactor: 1,
                heightFactor: 1,
                child: Padding(
                  padding: const EdgeInsets.symmetric(horizontal: Space.l),
                  child: Text(
                    label,
                    style: context.text.labelLarge!.copyWith(color: selected ? palette.onGold : Colors.white),
                  ),
                ),
              ),
            ),
          ),
        ),
      );
    }

    return Wrap(
      spacing: Space.s,
      runSpacing: Space.s,
      alignment: WrapAlignment.center,
      children: [option('ar', 'العربية'), option('en', 'English')],
    );
  }
}

class _Slide extends StatelessWidget {
  const _Slide({required this.icon, required this.title, required this.body});

  final IconData icon;
  final String title;
  final String body;

  @override
  Widget build(BuildContext context) {
    final palette = context.palette;
    return LayoutBuilder(
      builder: (context, constraints) => SingleChildScrollView(
        padding: const EdgeInsets.symmetric(horizontal: Space.xxl),
        child: ConstrainedBox(
          constraints: BoxConstraints(minHeight: constraints.maxHeight),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Container(
                width: 120,
                height: 120,
                decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.12), shape: BoxShape.circle),
                child: Center(
                  child: Container(
                    width: 76,
                    height: 76,
                    decoration: BoxDecoration(color: palette.gold, shape: BoxShape.circle),
                    child: Icon(icon, size: 38, color: palette.onGold),
                  ),
                ),
              ),
              const SizedBox(height: Space.xl),
              Semantics(
                header: true,
                child: Text(
                  title,
                  textAlign: TextAlign.center,
                  style: context.text.headlineMedium!.copyWith(color: Colors.white),
                ),
              ),
              const SizedBox(height: Space.s),
              Text(
                body,
                textAlign: TextAlign.center,
                style: context.text.bodyLarge!.copyWith(color: Colors.white.withValues(alpha: 0.85)),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _Dots extends StatelessWidget {
  const _Dots({required this.count, required this.index});

  final int count;
  final int index;

  @override
  Widget build(BuildContext context) => ExcludeSemantics(
    child: Row(
      mainAxisAlignment: MainAxisAlignment.center,
      children: [
        for (var i = 0; i < count; i++)
          AnimatedContainer(
            duration: Motion.of(context, Motion.fast),
            margin: const EdgeInsets.symmetric(horizontal: Space.xs),
            width: i == index ? 22 : 8,
            height: 8,
            decoration: BoxDecoration(
              color: i == index ? context.palette.gold : Colors.white.withValues(alpha: 0.4),
              borderRadius: BorderRadius.circular(8),
            ),
          ),
      ],
    ),
  );
}
