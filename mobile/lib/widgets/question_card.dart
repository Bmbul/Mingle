import 'dart:math';

import 'package:flutter/material.dart';

import '../strings.dart';
import '../ui.dart';

const _accentSoftText = Color(0xFFFFC2AD);
const _surface2 = Color(0xFF22222A);
const _borderStrong = Color(0xFF34343E);
const _borderDashed = Color(0xFF55555F);

/// A question card as the website draws it (CardFace): the kind and depth on top, the question large.
class CardFace extends StatelessWidget {
  const CardFace({super.key, required this.card, this.showOptions = false, this.compact = false, this.below, this.minHeight = 0});

  /// The card's JSON: kindId, depth, prompt, options.
  final Map<String, dynamic> card;
  final bool showOptions;

  /// Answers are shown in it: smaller, and as tall as its content.
  final bool compact;
  final Widget? below;

  /// The website's full card is about half the screen high, with the question in the middle.
  final double minHeight;

  @override
  Widget build(BuildContext context) {
    final options = (card['options'] as List? ?? const []).cast<String>();
    final kind = '${t('Kind_${card['kindId']}')} · ${t('Depth_${card['depth']}')}';
    final label = Text(
      Strings.lang == 'hy' ? kind : kind.toUpperCase(),
      style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: _accentSoftText, letterSpacing: Strings.lang == 'hy' ? .3 : 1),
    );
    final prompt = Text(card['prompt'] as String? ?? '',
        style: TextStyle(fontSize: compact ? 20 : 30, fontWeight: FontWeight.w700, height: 1.3));
    final list = [
      if (showOptions)
        for (final o in options)
          Container(
            width: double.infinity,
            margin: const EdgeInsets.only(top: 8),
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
            decoration: BoxDecoration(color: _surface2, borderRadius: BorderRadius.circular(12), border: Border.all(color: _borderStrong)),
            child: Text(o, style: const TextStyle(fontSize: 16)),
          ),
    ];
    return Container(
      width: double.infinity,
      decoration: BoxDecoration(
        color: C.surface,
        borderRadius: BorderRadius.circular(24),
        border: Border.all(color: C.border),
        boxShadow: const [BoxShadow(color: Color(0x59000000), blurRadius: 32, offset: Offset(0, 12))],
      ),
      padding: compact ? const EdgeInsets.symmetric(horizontal: 20, vertical: 18) : const EdgeInsets.fromLTRB(24, 24, 24, 28),
      child: compact
          ? Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              label,
              const SizedBox(height: 8),
              prompt,
              ...list,
              if (below != null) ...[const SizedBox(height: 14), below!],
            ])
          : Stack(fit: StackFit.passthrough, children: [
              ConstrainedBox(
                constraints: BoxConstraints(minHeight: max(0, minHeight - 52)),
                child: Column(mainAxisAlignment: MainAxisAlignment.center, crossAxisAlignment: CrossAxisAlignment.start, children: [
                  const SizedBox(height: 32),
                  prompt,
                  if (list.isNotEmpty) const SizedBox(height: 10),
                  ...list,
                ]),
              ),
              Positioned(top: 0, left: 0, right: 0, child: label),
            ]),
    );
  }
}

/// The deck (SwipeCard on the website): the card with the next one, or the back of a card, peeking out behind it.
/// Swiping the top card away in any direction calls [onSwipe]; a short drag springs back.
class CardDeck extends StatefulWidget {
  const CardDeck({super.key, required this.child, this.next, this.last = false, this.onSwipe});
  final Widget child;
  final Widget? next;
  final bool last;
  final VoidCallback? onSwipe;

  @override
  State<CardDeck> createState() => _CardDeckState();
}

class _CardDeckState extends State<CardDeck> with SingleTickerProviderStateMixin {
  late final controller = AnimationController(vsync: this, duration: const Duration(milliseconds: 220));
  Offset drag = Offset.zero;
  Offset from = Offset.zero, to = Offset.zero;

  @override
  void initState() {
    super.initState();
    controller.addListener(() => setState(() => drag = Offset.lerp(from, to, Curves.easeOut.transform(controller.value))!));
  }

  @override
  void didUpdateWidget(CardDeck old) {
    super.didUpdateWidget(old);
    if (old.child.key != widget.child.key) drag = Offset.zero; // a new card: back in the middle
  }

  @override
  void dispose() {
    controller.dispose();
    super.dispose();
  }

  void _end(DragEndDetails d, Size size) {
    final gone = drag.distance > size.width * .3 || d.velocity.pixelsPerSecond.distance > 900;
    from = drag;
    to = gone ? drag / max(drag.distance, 1) * size.width * 1.4 : Offset.zero;
    final key = widget.child.key;
    controller.forward(from: 0).then((_) {
      if (!gone) return;
      widget.onSwipe?.call();
      // The server answers with the next card; if it does not, the card comes back.
      Future.delayed(const Duration(seconds: 2), () {
        if (mounted && widget.child.key == key) setState(() => drag = Offset.zero);
      });
    });
  }

  @override
  Widget build(BuildContext context) {
    final size = MediaQuery.of(context).size;
    final pull = (drag.distance / (size.width * .5)).clamp(0.0, 1.0);
    Widget back(double dy, double scale, double opacity, Widget? face) => Positioned.fill(
          child: Opacity(
            opacity: opacity,
            child: Transform.translate(
              offset: Offset(0, dy),
              child: Transform.scale(
                scale: scale,
                child: face ??
                    Container(
                      alignment: Alignment.center,
                      decoration: BoxDecoration(color: C.surface, borderRadius: BorderRadius.circular(24), border: Border.all(color: C.border)),
                      child: Text('Mingle',
                          style: TextStyle(fontSize: 28, fontWeight: FontWeight.w800, letterSpacing: 1, color: dy > 20 ? Colors.transparent : _borderDashed)),
                    ),
              ),
            ),
          ),
        );
    final top = GestureDetector(
      onPanUpdate: widget.onSwipe == null ? null : (d) => setState(() => drag += d.delta),
      onPanEnd: widget.onSwipe == null ? null : (d) => _end(d, size),
      child: Transform.translate(
        offset: drag,
        child: Transform.rotate(angle: drag.dx / size.width * .25, child: widget.child),
      ),
    );
    return Padding(
      padding: const EdgeInsets.only(bottom: 26),
      child: Stack(clipBehavior: Clip.none, children: [
        if (!widget.last) ...[
          back(26, .9, .45, null),
          if (widget.next != null)
            back(14 * (1 - pull), .95 + .05 * pull, .6 + .4 * pull, widget.next)
          else
            back(14 * (1 - pull), .95 + .05 * pull, .85 + .15 * pull, null),
        ],
        top,
      ]),
    );
  }
}

/// The answers after the reveal (RevealList on the website): bars with votes for choices and players, otherwise each
/// answer with the player's initial.
class RevealList extends StatelessWidget {
  const RevealList({super.key, required this.card});
  final Map<String, dynamic> card;

  @override
  Widget build(BuildContext context) {
    final answers = (card['revealedAnswers'] as List).cast<Map<String, dynamic>>();
    Widget box(Widget child) => Container(
          width: double.infinity,
          margin: const EdgeInsets.only(bottom: 8),
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
          decoration: BoxDecoration(color: C.surface, borderRadius: BorderRadius.circular(18), border: Border.all(color: C.border)),
          child: child,
        );
    Widget tally(String title, List<String> names) => box(Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(crossAxisAlignment: CrossAxisAlignment.baseline, textBaseline: TextBaseline.alphabetic, children: [
            Expanded(child: Text(title, style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700))),
            Text(tp('Play_Votes', names.length), style: mutedStyle),
          ]),
          const SizedBox(height: 6),
          ClipRRect(
            borderRadius: BorderRadius.circular(5),
            child: LinearProgressIndicator(
              value: answers.isEmpty ? 0 : names.length / answers.length,
              minHeight: 10,
              color: C.accent,
              backgroundColor: C.border,
            ),
          ),
          if (card['input'] == 2 && names.isNotEmpty) ...[
            const SizedBox(height: 6),
            Text(names.join(', '), style: const TextStyle(color: C.muted, fontSize: 13)),
          ],
        ]));
    switch (card['input']) {
      case 2: // a choice
        return Column(children: [
          for (final o in (card['options'] as List).cast<String>())
            tally(o, [for (final a in answers) if (a['choiceText'] == o) a['playerName'] as String]),
        ]);
      case 3: // a player
        final groups = <String, List<String>>{};
        for (final a in answers) {
          groups.putIfAbsent(a['votedPlayerName'] as String? ?? '', () => []).add(a['playerName'] as String);
        }
        final sorted = groups.entries.toList()..sort((a, b) => b.value.length.compareTo(a.value.length));
        return Column(children: [for (final g in sorted) tally(g.key, g.value)]);
      default:
        return Column(children: [
          for (final a in answers)
            box(Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Container(
                width: 36,
                height: 36,
                alignment: Alignment.center,
                decoration: const BoxDecoration(color: C.accentSoft, shape: BoxShape.circle),
                child: Text((a['playerName'] as String).characters.first.toUpperCase(),
                    style: const TextStyle(color: _accentSoftText, fontWeight: FontWeight.w700)),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(a['playerName'] as String, style: const TextStyle(color: C.muted, fontSize: 13)),
                  if (a['scale'] case final int scale)
                    Text.rich(TextSpan(children: [
                      TextSpan(text: '$scale', style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w700)),
                      const TextSpan(text: ' / 10', style: TextStyle(color: C.muted, fontSize: 15)),
                    ]))
                  else
                    Text(a['text'] as String? ?? '', style: const TextStyle(fontSize: 17, height: 1.4)),
                ]),
              ),
            ])),
        ]);
    }
  }
}
