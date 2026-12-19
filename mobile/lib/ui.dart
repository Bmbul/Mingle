import 'package:flutter/material.dart';

/// Mingle's colours, the same as the website's dark theme.
class C {
  static const bg = Color(0xFF121216);
  static const surface = Color(0xFF1C1C22);
  static const border = Color(0xFF2E2E36);
  static const text = Color(0xFFF2F1EE);
  static const muted = Color(0xFFA8A7B0);
  static const accent = Color(0xFFFF7A59);
  static const accentText = Color(0xFFFF9A76);
  static const onAccent = Color(0xFF1A1210);
  static const accentSoft = Color(0xFF3A2620);
  static const danger = Color(0xFFFF8A8A);
}

ThemeData mingleTheme() {
  final base = ThemeData(brightness: Brightness.dark, useMaterial3: true);
  final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(16));
  return base.copyWith(
    scaffoldBackgroundColor: C.bg,
    colorScheme: base.colorScheme.copyWith(primary: C.accent, onPrimary: C.onAccent, surface: C.bg, onSurface: C.text),
    textTheme: base.textTheme.apply(bodyColor: C.text, displayColor: C.text),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        backgroundColor: C.accent,
        foregroundColor: C.onAccent,
        disabledBackgroundColor: C.accentSoft,
        minimumSize: const Size.fromHeight(54),
        shape: shape,
        textStyle: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700),
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        foregroundColor: C.text,
        backgroundColor: C.surface,
        side: const BorderSide(color: C.border),
        minimumSize: const Size.fromHeight(50),
        shape: shape,
        textStyle: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600),
      ),
    ),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: C.surface,
      border: OutlineInputBorder(
        borderRadius: BorderRadius.circular(14),
        borderSide: const BorderSide(color: C.border),
      ),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(14),
        borderSide: const BorderSide(color: C.border),
      ),
    ),
  );
}

/// A rounded panel, like the website's cards.
class Panel extends StatelessWidget {
  const Panel({super.key, required this.child, this.padding = const EdgeInsets.all(18), this.color = C.surface});
  final Widget child;
  final EdgeInsets padding;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
    width: double.infinity,
    padding: padding,
    decoration: BoxDecoration(
      color: color,
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: C.border),
    ),
    child: child,
  );
}

/// A screen: a top row, a scrolling body and buttons fixed at the bottom. On a wide screen (the phone turned sideways)
/// the page keeps a phone's width in the middle, so cards and tiles do not stretch across it.
class Screen extends StatelessWidget {
  const Screen({super.key, this.top, required this.body, this.foot});
  final Widget? top;
  final List<Widget> body;
  final Widget? foot;

  static const maxWidth = 640.0;

  /// Room on each side that keeps the page at most [maxWidth] wide, and never less than [least].
  static double side(double width, double least) => width > maxWidth + 2 * least ? (width - maxWidth) / 2 : least;

  @override
  Widget build(BuildContext context) => Scaffold(
    body: SafeArea(
      child: LayoutBuilder(
        builder: (context, box) => Column(
          children: [
            if (top != null) Padding(padding: EdgeInsets.fromLTRB(side(box.maxWidth, 16), 8, side(box.maxWidth, 16), 0), child: top),
            Expanded(
              child: ListView(padding: EdgeInsets.fromLTRB(side(box.maxWidth, 20), 16, side(box.maxWidth, 20), 20), children: body),
            ),
            if (foot != null)
              Container(
                padding: EdgeInsets.fromLTRB(side(box.maxWidth, 20), 12, side(box.maxWidth, 20), 12),
                decoration: const BoxDecoration(
                  border: Border(top: BorderSide(color: C.border)),
                ),
                child: foot,
              ),
          ],
        ),
      ),
    ),
  );
}

const h1 = TextStyle(fontSize: 26, fontWeight: FontWeight.w800, height: 1.2);
const h2 = TextStyle(fontSize: 19, fontWeight: FontWeight.w700, height: 1.3);
const mutedStyle = TextStyle(color: C.muted, fontSize: 15);

Widget gap([double h = 12]) => SizedBox(height: h);

void showError(BuildContext context, String text) =>
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(text), backgroundColor: C.surface));

/// For a button inside a row: the theme's buttons fill the width, which a row cannot give.
final inRow = ButtonStyle(minimumSize: WidgetStateProperty.all(const Size(0, 44)));
