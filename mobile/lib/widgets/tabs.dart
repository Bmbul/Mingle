import 'dart:math';

import 'package:flutter/material.dart';
import 'package:flutter_svg/flutter_svg.dart';

import '../strings.dart';
import '../ui.dart';

/// A bumpy medal like the website's badges (BadgeGrid.Shape): [bumps] waves round the edge, [depth] deep.
String _shape(int bumps, double depth) {
  final p = StringBuffer();
  for (var i = 0; i < 120; i++) {
    final a = i * 2 * pi / 120;
    final r = 33 - depth + depth * cos(bumps * a);
    p.write('${i == 0 ? 'M' : 'L'}${(36 + r * sin(a)).toStringAsFixed(1)} ${(35 - r * cos(a)).toStringAsFixed(1)}');
  }
  return '${p}Z';
}

String _hex(Color c) => '#${(c.toARGB32() & 0xFFFFFF).toRadixString(16).padLeft(6, '0')}';

/// The medal of a tab: its colour when open, grey when not.
Widget medal({required int bumps, required double depth, required Color color, required bool on, required String ink, double size = 48}) {
  final face = on ? color : const Color(0xFF2E2E37);
  final edge = Color.lerp(Colors.black, face, .62)!;
  final inkColor = on ? '#14110F' : '#8A8996';
  final shape = _shape(bumps, depth);
  return SvgPicture.string(
    '<svg viewBox="0 0 72 76"><path d="$shape" transform="translate(0 4)" fill="${_hex(edge)}"/><path d="$shape" fill="${_hex(face)}"/>'
    '${ink.replaceAll('INK', inkColor)}</svg>',
    width: size,
    height: size * 76 / 72,
  );
}

/// The two halves of the app, as on the website (TabBar): the games, and your profile. At the bottom, or with the
/// phone turned sideways ([side]) in a slim column on the left, where a wide screen has room and a short one has none.
class TabBarBottom extends StatelessWidget {
  const TabBarBottom({super.key, required this.index, required this.onTap, this.side = false});
  final int index;
  final ValueChanged<int> onTap;
  final bool side;

  @override
  Widget build(BuildContext context) {
    Widget tab(int i, String label, Widget icon) {
      final button = InkWell(
        onTap: () => onTap(i),
        child: Padding(
          padding: side
              ? const EdgeInsets.symmetric(vertical: 22)
              : EdgeInsets.fromLTRB(0, 4, 0, 8 + MediaQuery.of(context).padding.bottom),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              icon,
              const SizedBox(height: 3),
              Text(
                label,
                style: TextStyle(
                  fontSize: 12,
                  fontWeight: index == i ? FontWeight.w800 : FontWeight.w700,
                  color: index == i ? C.text : C.muted,
                ),
              ),
            ],
          ),
        ),
      );
      return side ? button : Expanded(child: button);
    }

    final tabs = [
      tab(
        0,
        t('Tab_Games'),
        medal(
          bumps: 8,
          depth: 2.2,
          color: C.accent,
          on: index == 0,
          ink: '<path d="M30 24v22l19-11z" fill="INK" stroke="INK" stroke-width="4" stroke-linejoin="round"/>',
        ),
      ),
      tab(
        1,
        t('Account_Title'),
        medal(
          bumps: 4,
          depth: 2.4,
          color: const Color(0xFFFFD23F),
          on: index == 1,
          ink: '<path d="M36 34a8 8 0 1 0 0-16 8 8 0 0 0 0 16zM20 51c0-9 6-13 16-13s16 4 16 13z" fill="INK"/>',
        ),
      ),
    ];
    if (!side) {
      return Container(
        color: C.bg,
        child: Row(children: tabs),
      );
    }
    // Sideways: a narrow column in the page's own colour, no line beside it, the two buttons in the middle,
    // clear of the camera cutout.
    return Padding(
      padding: EdgeInsets.only(left: MediaQuery.of(context).padding.left),
      child: SizedBox(
        width: 84,
        child: Column(mainAxisAlignment: MainAxisAlignment.center, children: tabs),
      ),
    );
  }
}

/// The language menu at the top of home, as on the website: each language with its first letter in a circle.
class LangMenu extends StatelessWidget {
  const LangMenu({super.key, required this.onPicked});
  final VoidCallback onPicked;

  static const _langs = [('hy', 'Հայերեն', Color(0xFFFF6FB5)), ('en', 'English', Color(0xFFFFD23F)), ('ru', 'Русский', Color(0xFF4CC9F0))];

  @override
  Widget build(BuildContext context) {
    final now = _langs.firstWhere((l) => l.$1 == Strings.lang);
    return PopupMenuButton<String>(
      color: const Color(0xFF22222A),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(20),
        side: const BorderSide(color: Color(0xFF34343E)),
      ),
      position: PopupMenuPosition.under,
      onSelected: (lang) {
        Strings.lang = lang;
        onPicked();
      },
      itemBuilder: (_) => [
        for (final (code, name, color) in _langs)
          PopupMenuItem(
            value: code,
            child: Row(
              children: [
                CircleAvatar(
                  radius: 17,
                  backgroundColor: color,
                  child: Text(
                    name.characters.first,
                    style: const TextStyle(color: Color(0xFF14110F), fontWeight: FontWeight.w800, fontSize: 16),
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(name, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                ),
                if (code == Strings.lang) const Icon(Icons.check, color: C.accentText, size: 20),
              ],
            ),
          ),
      ],
      child: Container(
        height: 44,
        padding: const EdgeInsets.fromLTRB(14, 0, 12, 0),
        decoration: BoxDecoration(
          color: const Color(0xFF22222A),
          borderRadius: BorderRadius.circular(14),
          border: Border.all(color: const Color(0xFF34343E)),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(now.$2, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14)),
            const SizedBox(width: 8),
            const Icon(Icons.expand_more, color: C.muted, size: 20),
          ],
        ),
      ),
    );
  }
}
