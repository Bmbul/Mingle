import 'package:flutter/material.dart';
import 'package:flutter_svg/flutter_svg.dart';

import '../catalog.dart';
import '../strings.dart';
import 'face.dart';

/// One of the website's line icons.
class WebIcon extends StatelessWidget {
  const WebIcon(this.name, {super.key, this.size = 24, this.color = const Color(0xFF14110F), this.stroke = 1.8});
  final String name;
  final double size;
  final Color color;
  final double stroke;

  @override
  Widget build(BuildContext context) {
    final c = '#${(color.toARGB32() & 0xFFFFFF).toRadixString(16).padLeft(6, '0')}';
    return SvgPicture.string(
      '<svg viewBox="0 0 24 24" fill="none" stroke="$c" stroke-width="$stroke" stroke-linecap="round" stroke-linejoin="round">'
      '${iconPaths[name] ?? ''}</svg>',
      width: size,
      height: size,
    );
  }
}

/// A deck as the website shows it: its game's colour and icon, its name in the player's language, and its game.
class DeckLook {
  DeckLook(this.deck);
  final Map<String, dynamic> deck;

  List get cards => deck['cards'] as List? ?? const [];
  String get id => deck['id'] as String;

  /// The game of the first card decides, as Deck.Style on the server.
  String get style => cards.isEmpty ? 'Questions' : kindStyle[(cards.first as Map)['kind']] ?? 'Questions';
  (int, String) get _game => games[styleGame[style] ?? 'questions'] ?? games['questions']!;
  Color get color => palette[_game.$1];
  String get icon => _game.$2;
  String get name {
    final names = (deck['name'] as Map?)?.cast<String, dynamic>() ?? const {};
    return (names[Strings.lang] ?? names['en'] ?? names.values.firstOrNull ?? '') as String;
  }

  String get game => t('Editor_Game_$style');
}
