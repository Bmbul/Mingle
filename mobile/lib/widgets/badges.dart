import 'dart:math';

import 'package:flutter/material.dart';
import 'package:flutter_svg/flutter_svg.dart';

import '../strings.dart';
import '../ui.dart';
import 'face.dart';

String _shape(int bumps, double depth) {
  final p = StringBuffer();
  for (var i = 0; i < 120; i++) {
    final a = i * 2 * pi / 120;
    final r = 33 - depth + depth * cos(bumps * a);
    p.write('${i == 0 ? 'M' : 'L'}${(36 + r * sin(a)).toStringAsFixed(1)} ${(35 - r * cos(a)).toStringAsFixed(1)}');
  }
  return '${p}Z';
}

/// Each badge's colour, medal shape and drawing, as the website's BadgeGrid. In the drawings INK is the ink colour and
/// FACE the medal's, for holes cut in the ink.
final _looks = <String, (String, String, String)>{
  'first': ('#3DDC97', _shape(0, 0), '<path d="M30 25v22l19-11z" fill="INK" stroke="INK" stroke-width="5" stroke-linejoin="round"/>'),
  'streak': (
    '#FF7A59',
    _shape(8, 2.2),
    '<path d="M37 16c1 8 13 13 13 25a14 14 0 0 1-28 0c0-7 4-10 6-15 1 4 3 6 5 6 1-5 0-10 4-16z" fill="INK"/><path d="M36.5 37c1 4 6 5 6 10a6.5 6.5 0 0 1-13 0c0-4 4-5 7-10z" fill="FACE"/>',
  ),
  'veteran': (
    '#FFD23F',
    _shape(4, 2.4),
    '<g transform="rotate(-10 36 36)"><rect x="21" y="21" width="30" height="30" rx="8" fill="INK"/><circle cx="29" cy="29" r="3" fill="FACE"/><circle cx="43" cy="29" r="3" fill="FACE"/><circle cx="36" cy="36" r="3" fill="FACE"/><circle cx="29" cy="43" r="3" fill="FACE"/><circle cx="43" cy="43" r="3" fill="FACE"/></g>',
  ),
  'explorer': (
    '#4CC9F0',
    _shape(6, 1.6),
    '<circle cx="28" cy="28" r="7" fill="INK"/><rect x="38" y="21" width="14" height="14" rx="4" fill="INK"/><path d="M28 40l5.5 9.5h-11z" fill="INK" stroke="INK" stroke-width="5" stroke-linejoin="round"/><path d="M45 38l2.3 4.9 5.2.7-3.8 3.7.9 5.2-4.6-2.5-4.6 2.5.9-5.2-3.8-3.7 5.2-.7z" fill="INK"/>',
  ),
  'pair': (
    '#FF6FB5',
    _shape(12, 1.5),
    '<circle cx="28.5" cy="36" r="9.5" fill="none" stroke="INK" stroke-width="5"/><circle cx="43.5" cy="36" r="9.5" fill="none" stroke="INK" stroke-width="5"/>',
  ),
  'company': (
    '#A78BFA',
    _shape(5, 2),
    '<circle cx="24" cy="30" r="5" fill="INK"/><circle cx="48" cy="30" r="5" fill="INK"/><path d="M15 47c0-7 4-10 9-10s9 3 9 10zM39 47c0-7 4-10 9-10s9 3 9 10z" fill="INK"/><path d="M24 52c0-9 5-13 12-13s12 4 12 13zM36 35a7 7 0 1 0 0-14 7 7 0 0 0 0 14z" fill="INK" stroke="FACE" stroke-width="3"/>',
  ),
  'owl': (
    '#8C9EFF',
    _shape(0, 0),
    '<path d="M50 43a17 17 0 1 1-19-24 14 14 0 0 0 19 24z" fill="INK"/><path d="M45 19l1.9 4.6 4.6 1.9-4.6 1.9L45 32l-1.9-4.6-4.6-1.9 4.6-1.9z" fill="INK"/>',
  ),
  'maker': (
    '#3DDC97',
    _shape(4, 2.4),
    '<rect x="24" y="21" width="20" height="28" rx="4" transform="rotate(-16 34 49)" fill="INK"/><rect x="30" y="22" width="20" height="28" rx="4" transform="rotate(8 40 50)" fill="INK" stroke="FACE" stroke-width="3"/><path d="M41 31v10M36 36h10" fill="none" stroke="FACE" stroke-width="3.5" stroke-linecap="round"/>',
  ),
  'loved': ('#FF6B7D', _shape(8, 2.2), '<path d="M36 52S19 42 19 30.5a9 9 0 0 1 17-4 9 9 0 0 1 17 4C53 42 36 52 36 52z" fill="INK"/>'),
};

String _hex(Color c) => '#${(c.toARGB32() & 0xFFFFFF).toRadixString(16).padLeft(6, '0')}';

/// Badges as medals, as on the website: stars for the steps done; a tap says what one is for and how far you are.
class Badges extends StatefulWidget {
  const Badges({super.key, required this.badges, required this.rewards});
  final List<Map<String, dynamic>> badges;

  /// The coins each badge level brings; empty when coins are off.
  final List<int> rewards;

  @override
  State<Badges> createState() => _BadgesState();
}

class _BadgesState extends State<Badges> {
  String? open;

  Widget _badge(Map<String, dynamic> b) {
    final id = b['id'] as String, level = b['level'] as int, steps = b['steps'] as int;
    final look = _looks[id] ?? _looks['first']!;
    final color = hex(look.$1);
    final on = level > 0;
    final face = on ? color : const Color(0xFF2E2E37);
    final ink = on ? '#14110F' : '#8A8996';
    final svg =
        '<svg viewBox="0 0 72 76"><path d="${look.$2}" transform="translate(0 4)" fill="${_hex(Color.lerp(Colors.black, face, .62)!)}"/>'
        '<path d="${look.$2}" fill="${_hex(face)}"/>${look.$3.replaceAll('INK', ink).replaceAll('FACE', _hex(face))}</svg>';
    return InkWell(
      borderRadius: BorderRadius.circular(16),
      onTap: () => setState(() => open = open == id ? null : id),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          SvgPicture.string(svg, width: 72, height: 76),
          const SizedBox(height: 5),
          Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              for (var i = 0; i < steps; i++)
                Padding(
                  padding: const EdgeInsets.symmetric(horizontal: 1),
                  child: Icon(Icons.star_rounded, size: 14, color: i < level ? color : const Color(0xFF55555F)),
                ),
            ],
          ),
          const SizedBox(height: 5),
          Text(
            t('Badge_$id'),
            textAlign: TextAlign.center,
            style: TextStyle(
              fontSize: 13,
              fontWeight: FontWeight.w700,
              height: 1.2,
              color: open == id
                  ? color
                  : on
                  ? C.text
                  : C.muted,
            ),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final shown = widget.badges.where((b) => b['id'] == open).firstOrNull;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 20),
          decoration: BoxDecoration(
            color: C.surface,
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: C.border),
          ),
          child: GridView(
            gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
              crossAxisCount: 3,
              mainAxisSpacing: 18,
              crossAxisSpacing: 4,
              mainAxisExtent: 122,
            ),
            shrinkWrap: true,
            physics: const NeverScrollableScrollPhysics(),
            children: [for (final b in widget.badges) _badge(b)],
          ),
        ),
        if (shown != null) ...[gap(8), _about(shown)],
      ],
    );
  }

  Widget _about(Map<String, dynamic> b) {
    final level = b['level'] as int, steps = b['steps'] as int, have = b['have'] as int, goal = b['next'] as int;
    final color = hex((_looks[b['id']] ?? _looks['first']!).$1);
    final r = widget.rewards;
    final coins = r.isEmpty || level >= steps ? 0 : r[min(level + 1, r.length) - 1];
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 4),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(child: Text(t('Badge_${b['id']}_how', [goal]), style: const TextStyle(fontSize: 14))),
              const SizedBox(width: 12),
              Text('${min(have, goal)}/$goal', style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w800)),
              if (coins > 0) ...[
                const SizedBox(width: 8),
                Text(
                  '+$coins',
                  style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: Color(0xFFFFD23F)),
                ),
                const Coin(size: 16),
              ],
            ],
          ),
          gap(8),
          ClipRRect(
            borderRadius: BorderRadius.circular(999),
            child: LinearProgressIndicator(
              value: goal > 0 ? min(have, goal) / goal : 0,
              minHeight: 8,
              color: color,
              backgroundColor: C.border,
            ),
          ),
        ],
      ),
    );
  }
}
