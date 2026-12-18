import 'dart:math';

import 'package:flutter/material.dart';
import 'package:flutter_svg/flutter_svg.dart';

import '../api.dart';
import '../ui.dart';

/// The shop's icon drawings by name, from the server once (ShopArt on the server), so new icons need no app update.
class Art {
  static Map<String, String> icons = const {};
  static Future<void>? _loading;

  static Future<void> load(Api api) => _loading ??= api
      .get('/api/shop/art')
      .then((j) {
        icons = (j as Map).cast<String, String>();
      })
      .catchError((_) {
        _loading = null; // try again next time
      });
}

/// A person's own colour from their username, the same as on the website (TeamColors.ForName).
Color nameColor(String username) {
  const people = [Color(0xFF4CC9F0), Color(0xFFFF6FB5), Color(0xFF3DDC97), Color(0xFFFFD23F), Color(0xFFA78BFA)];
  var hash = 0;
  for (final c in username.toLowerCase().codeUnits) {
    hash = (hash * 31 + c) & 0xFFFFFFFF;
  }
  return people[hash % people.length];
}

/// The lobby's colours by seat, as on the website (GameCatalog.Palette).
const palette = [Color(0xFF3DDC97), Color(0xFFFFD23F), Color(0xFFFF6FB5), Color(0xFF4CC9F0), Color(0xFFA78BFA), Color(0xFFFF7A59)];

Color hex(String value) => Color(int.parse(value.substring(1), radix: 16) | 0xFF000000);

const ink = Color(0xFF14110F);

/// The frames' rings (the .frame-* styles on the website): colours going round, starting at the top.
SweepGradient? ring(String? frame) {
  List<Color> c(List<int> v) => [for (final x in v) Color(x)];
  const top = GradientRotation(-pi / 2);
  return switch (frame) {
    'gold' => SweepGradient(transform: top, colors: c([0xFFFFE27A, 0xFFC8961E, 0xFFFFF4C2, 0xFFB8860B, 0xFFFFE27A])),
    'ice' => SweepGradient(transform: top, colors: c([0xFFE0FBFF, 0xFF7DD3FC, 0xFFFFFFFF, 0xFF38BDF8, 0xFFE0FBFF])),
    'leaf' => SweepGradient(transform: top, colors: c([0xFF86EFAC, 0xFF15803D, 0xFFBBF7D0, 0xFF22C55E, 0xFF86EFAC])),
    'pink' => SweepGradient(transform: top, colors: c([0xFFFFC2E2, 0xFFFF6FB5, 0xFFFFE4F1, 0xFFEC4899, 0xFFFFC2E2])),
    'night' => SweepGradient(transform: top, colors: c([0xFF1E1B4B, 0xFFA78BFA, 0xFF312E81, 0xFFF0ABFC, 0xFF1E1B4B])),
    'fire' => SweepGradient(transform: top, colors: c([0xFFFFD23F, 0xFFFF5F1F, 0xFFFF2D55, 0xFFFF9F1C, 0xFFFFD23F])),
    'neon' => SweepGradient(transform: top, colors: c([0xFF39FF14, 0xFF00F0FF, 0xFF39FF14, 0xFF00F0FF, 0xFF39FF14])),
    'rainbow' => SweepGradient(transform: top, colors: c([0xFFFF6B6B, 0xFFFFD93D, 0xFF6BCB77, 0xFF4D96FF, 0xFF9B5DE5, 0xFFFF6B6B])),
    'ocean' => SweepGradient(transform: top, colors: c([0xFF0077B6, 0xFF48CAE4, 0xFF023E8A, 0xFF90E0EF, 0xFF0077B6])),
    'mint' => SweepGradient(transform: top, colors: c([0xFFD1FAE5, 0xFF2DD4BF, 0xFFFFFFFF, 0xFF5EEAD4, 0xFFD1FAE5])),
    'galaxy' => SweepGradient(
      transform: top,
      colors: c([0xFF240046, 0xFFC77DFF, 0xFF10002B, 0xFF4CC9F0, 0xFF240046, 0xFFF72585, 0xFF10002B, 0xFF240046]),
    ),
    'holo' => SweepGradient(
      transform: top,
      colors: c([0xFFFFB3E6, 0xFFB3E5FF, 0xFFD4FFB3, 0xFFFFF3B3, 0xFFE0B3FF, 0xFFB3FFF0, 0xFFFFB3E6]),
    ),
    // Red and white stripes, 18° each.
    'candy' => SweepGradient(
      transform: top,
      colors: [
        for (var i = 0; i < 20; i++) ...[
          i.isEven ? const Color(0xFFFF4D6D) : Colors.white,
          i.isEven ? const Color(0xFFFF4D6D) : Colors.white,
        ],
      ],
      stops: [
        for (var i = 0; i < 20; i++) ...[i / 20, (i + 1) / 20],
      ],
    ),
    // The Armenian flag: red, blue, orange thirds.
    'tricolor' => SweepGradient(
      transform: const GradientRotation(-pi / 2 - pi / 3),
      colors: c([0xFFD90012, 0xFFD90012, 0xFF0033A0, 0xFF0033A0, 0xFFF2A800, 0xFFF2A800]),
      stops: const [0, 1 / 3, 1 / 3, 2 / 3, 2 / 3, 1],
    ),
    _ => null,
  };
}

/// A player's circle (Face on the website): their shop icon or first letter, in their colour, with their frame.
class Face extends StatelessWidget {
  const Face({super.key, required this.name, this.look, this.size = 52, this.color, this.text, this.letterColor = ink});
  final String name;
  final Map<String, dynamic>? look;
  final double size;

  /// The colour without a bought one; the accent when not given.
  final Color? color;

  /// Shown instead of the icon or letter, like a tick once invited.
  final String? text;

  /// The letter's colour on the plain circle; a bought colour always takes dark ink.
  final Color letterColor;

  @override
  Widget build(BuildContext context) {
    final icon = look?['icon'] as String?;
    final bought = look?['color'] as String?;
    final art = text == null && icon != null ? Art.icons[icon] : null;
    final letter = text ?? icon ?? (name.isEmpty ? '?' : name.characters.first.toUpperCase());
    final circle = Container(
      width: size,
      height: size,
      alignment: Alignment.center,
      decoration: BoxDecoration(shape: BoxShape.circle, color: bought != null ? hex(bought) : color ?? C.accent),
      child: art != null
          ? Padding(padding: EdgeInsets.all(size * .1), child: SvgPicture.string(art))
          : Text(
              letter,
              style: TextStyle(
                color: bought != null ? ink : letterColor,
                fontWeight: FontWeight.w800,
                fontSize: size * (icon != null && text == null ? .55 : .42),
              ),
            ),
    );
    final gradient = ring(look?['frame'] as String?);
    if (gradient == null) return circle;
    // The ring sits just outside the circle, as the website's 3px ring 4px out.
    return SizedBox(
      width: size,
      height: size,
      child: Stack(
        clipBehavior: Clip.none,
        children: [
          circle,
          Positioned(left: -4, top: -4, right: -4, bottom: -4, child: CustomPaint(painter: _Ring(gradient))),
        ],
      ),
    );
  }
}

class _Ring extends CustomPainter {
  _Ring(this.gradient);
  final SweepGradient gradient;

  @override
  void paint(Canvas canvas, Size size) {
    final rect = Offset.zero & size;
    canvas.drawCircle(
      rect.center,
      size.width / 2 - 1.5,
      Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 3
        ..shader = gradient.createShader(rect),
    );
  }

  @override
  bool shouldRepaint(_Ring old) => old.gradient != gradient;
}

/// Mingle's coin, the website's drawing.
class Coin extends StatelessWidget {
  const Coin({super.key, this.size = 18});
  final double size;
  static const _svg =
      '''<svg viewBox="0 0 24 24"><defs><radialGradient id="mc-rim" cx="35%" cy="30%" r="80%"><stop offset="0" stop-color="#FFE27A"/><stop offset=".55" stop-color="#F2B01E"/><stop offset="1" stop-color="#B87400"/></radialGradient><radialGradient id="mc-face" cx="38%" cy="32%" r="75%"><stop offset="0" stop-color="#FFF0A8"/><stop offset=".5" stop-color="#FFD23F"/><stop offset="1" stop-color="#E8A317"/></radialGradient></defs><circle cx="12" cy="12" r="11.2" fill="url(#mc-rim)"/><path d="M22.20 12.00L20.90 12.00 M22.00 13.99L20.73 13.74 M21.42 15.90L20.22 15.41 M20.48 17.67L19.40 16.94 M19.21 19.21L18.29 18.29 M17.67 20.48L16.94 19.40 M15.90 21.42L15.41 20.22 M13.99 22.00L13.74 20.73 M12.00 22.20L12.00 20.90 M10.01 22.00L10.26 20.73 M8.10 21.42L8.59 20.22 M6.33 20.48L7.06 19.40 M4.79 19.21L5.71 18.29 M3.52 17.67L4.60 16.94 M2.58 15.90L3.78 15.41 M2.00 13.99L3.27 13.74 M1.80 12.00L3.10 12.00 M2.00 10.01L3.27 10.26 M2.58 8.10L3.78 8.59 M3.52 6.33L4.60 7.06 M4.79 4.79L5.71 5.71 M6.33 3.52L7.06 4.60 M8.10 2.58L8.59 3.78 M10.01 2.00L10.26 3.27 M12.00 1.80L12.00 3.10 M13.99 2.00L13.74 3.27 M15.90 2.58L15.41 3.78 M17.67 3.52L16.94 4.60 M19.21 4.79L18.29 5.71 M20.48 6.33L19.40 7.06 M21.42 8.10L20.22 8.59 M22.00 10.01L20.73 10.26" stroke="#C98A0B" stroke-width=".7" stroke-linecap="round" opacity=".7"/><circle cx="12" cy="12" r="8.4" fill="url(#mc-face)" stroke="#C98A0B" stroke-width=".6"/><path d="M8.8 15.4V9.2l3.2 3.7 3.2-3.7v6.2" fill="none" stroke="#FFF3B8" stroke-width="2.1" stroke-linecap="round" stroke-linejoin="round" transform="translate(-.35 -.35)"/><path d="M8.8 15.4V9.2l3.2 3.7 3.2-3.7v6.2" fill="none" stroke="#B87400" stroke-width="2.1" stroke-linecap="round" stroke-linejoin="round"/><path d="M5.6 8.6a7.2 7.2 0 0 1 3.4-3.3" fill="none" stroke="#FFFBE6" stroke-width="1.3" stroke-linecap="round" opacity=".9"/><circle cx="17.2" cy="6.4" r=".7" fill="#FFFBE6" opacity=".8"/></svg>''';

  @override
  Widget build(BuildContext context) => SvgPicture.string(_svg, width: size, height: size);
}

/// The yellow pill with the coins (.coin-pill).
class CoinPill extends StatelessWidget {
  const CoinPill({super.key, required this.coins, this.onTap});
  final int coins;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => Material(
    color: const Color(0xFFFFD23F),
    shape: const StadiumBorder(),
    child: InkWell(
      customBorder: const StadiumBorder(),
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Coin(),
            const SizedBox(width: 4),
            Text(
              '$coins',
              style: const TextStyle(color: ink, fontWeight: FontWeight.w800, fontSize: 15),
            ),
          ],
        ),
      ),
    ),
  );
}

/// The top of a profile in the player's colour, or their bought background (.you on the website).
BoxDecoration youDecoration(Map<String, dynamic>? look, String username) {
  final bg = (look?['background'] as String?)?.split(' ');
  final colour = look?['color'] is String ? hex(look!['color'] as String) : nameColor(username);
  return BoxDecoration(
    borderRadius: BorderRadius.circular(24),
    border: Border.all(color: C.border),
    gradient: bg != null && bg.length == 2
        ? LinearGradient(
            begin: Alignment.topLeft,
            end: Alignment.bottomRight,
            stops: const [0, .45, .9],
            colors: [Color.lerp(C.surface, hex(bg[0]), .6)!, Color.lerp(C.surface, hex(bg[1]), .35)!, C.surface],
          )
        : LinearGradient(
            begin: Alignment.topCenter,
            end: Alignment.bottomCenter,
            stops: const [0, .5],
            colors: [Color.lerp(C.surface, colour, .16)!, C.surface],
          ),
  );
}
