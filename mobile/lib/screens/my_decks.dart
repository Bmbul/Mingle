import 'package:flutter/material.dart';

import '../profile.dart';
import '../room.dart';
import '../strings.dart';
import '../ui.dart';
import '../widgets/face.dart';
import '../widgets/web.dart';

/// The decks on the player's list, as the website's decks page: theirs, other players' they took, and the prizes
/// they won. A tap on a questions deck starts a room with it; the dots open what can be done with it.
// shortcut: making and editing decks, and decks of the games not in the app yet, open only on the website for now.
class MyDecksScreen extends StatefulWidget {
  const MyDecksScreen({super.key, required this.profile, required this.room});
  final Profile profile;
  final Room room;

  @override
  State<MyDecksScreen> createState() => _MyDecksScreenState();
}

class _MyDecksScreenState extends State<MyDecksScreen> {
  int tab = 0; // 0 mine, 1 others', 2 won

  Profile get p => widget.profile;

  Future<void> play(DeckLook deck) async {
    await widget.room.create(p.name, [deck.id]);
    if (!mounted) return;
    if (widget.room.error case final String error) {
      widget.room.clearError();
      showError(context, error);
    } else {
      Navigator.of(context).popUntil((r) => r.isFirst);
    }
  }

  Future<void> drop(DeckLook deck, {required bool mine}) async {
    Navigator.of(context).pop();
    if (mine) {
      final sure = await showDialog<bool>(
        context: context,
        builder: (c) => AlertDialog(
          title: Text(t('Decks_DeleteTitle', [deck.name])),
          content: Text(t('Decks_DeleteWarning')),
          actions: [
            TextButton(onPressed: () => Navigator.of(c).pop(false), child: Text(t('End_Cancel'))),
            TextButton(
              onPressed: () => Navigator.of(c).pop(true),
              child: Text(t('Decks_Delete'), style: const TextStyle(color: C.danger)),
            ),
          ],
        ),
      );
      if (sure != true) return;
    }
    try {
      final (status, _) = await p.api.send('DELETE', mine ? '/api/decks/${deck.id}' : '/api/shared/${deck.id}/get');
      if (status >= 300 && status != 404) throw Exception();
      p.decks?.removeWhere((d) => d.$1['id'] == deck.id);
      setState(() {});
    } on Object {
      if (mounted) showError(context, t('Editor_SaveFailed'));
    }
  }

  void more(DeckLook deck, {required bool mine}) => showModalBottomSheet<void>(
    context: context,
    backgroundColor: C.surface,
    builder: (_) => SafeArea(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                Container(
                  width: 44,
                  height: 44,
                  decoration: BoxDecoration(color: deck.color, borderRadius: BorderRadius.circular(14)),
                  alignment: Alignment.center,
                  child: WebIcon(deck.icon, size: 22),
                ),
                const SizedBox(width: 12),
                Expanded(child: Text(deck.name, style: h2)),
              ],
            ),
            gap(16),
            mine
                ? FilledButton(
                    style: FilledButton.styleFrom(backgroundColor: const Color(0xFFFF5A5F), foregroundColor: const Color(0xFF14110F)),
                    onPressed: () => drop(deck, mine: true),
                    child: Text(t('Decks_Delete')),
                  )
                : OutlinedButton(onPressed: () => drop(deck, mine: false), child: Text(t('Decks_Remove'))),
          ],
        ),
      ),
    ),
  );

  Widget tile(DeckLook deck, {String? owner, bool? mine}) {
    final playable = deck.style == 'Questions';
    return Material(
      color: deck.color,
      borderRadius: BorderRadius.circular(24),
      child: InkWell(
        borderRadius: BorderRadius.circular(24),
        onTap: playable ? () => play(deck) : null,
        child: Stack(
          children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(12, 14, 12, 14),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  WebIcon(deck.icon, size: 26),
                  gap(8),
                  Expanded(
                    child: Text(
                      deck.name,
                      maxLines: 3,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(color: ink, fontSize: 16, fontWeight: FontWeight.w800, height: 1.2),
                    ),
                  ),
                  Text(
                    deck.game,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(color: Color(0xAD14110F), fontSize: 13, fontWeight: FontWeight.w700),
                  ),
                  if (owner != null)
                    Text(
                      owner,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(color: ink, fontSize: 13, fontWeight: FontWeight.w800),
                    ),
                  Text(tp('Cards', deck.cards.length), style: const TextStyle(color: ink, fontSize: 13)),
                ],
              ),
            ),
            if (mine != null)
              Positioned(
                top: 0,
                right: 0,
                child: IconButton(
                  tooltip: t('Decks_More', [deck.name]),
                  icon: const WebIcon('more', size: 22),
                  onPressed: () => more(deck, mine: mine),
                ),
              ),
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) => ListenableBuilder(
    listenable: p,
    builder: (context, _) {
      final all = p.decks;
      final mine = [
        for (final d in all ?? const <(Map<String, dynamic>, String?)>[])
          if (d.$2 == null) d.$1,
      ];
      final others = [
        for (final d in all ?? const <(Map<String, dynamic>, String?)>[])
          if (d.$2 != null) d,
      ];
      final shown = tab == 2 && p.prizes.isEmpty ? 0 : tab;
      Widget seg(int i, String label, int count) => Expanded(
        child: Material(
          color: shown == i ? C.text : Colors.transparent,
          borderRadius: BorderRadius.circular(14),
          child: InkWell(
            borderRadius: BorderRadius.circular(14),
            onTap: () => setState(() => tab = i),
            child: SizedBox(
              height: 48,
              child: Center(
                child: Text(
                  count == 0 ? label : '$label $count',
                  style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: shown == i ? C.bg : C.muted),
                ),
              ),
            ),
          ),
        ),
      );
      final tiles = switch (shown) {
        0 => [for (final d in mine) tile(DeckLook(d), mine: true)],
        1 => [for (final (d, owner) in others) tile(DeckLook(d), owner: owner, mine: false)],
        _ => [for (final d in p.prizes) tile(DeckLook(d))],
      };
      return Screen(
        top: Row(
          children: [
            IconButton(
              tooltip: t('Common_Back'),
              icon: const WebIcon('back', color: C.text),
              onPressed: () => Navigator.of(context).pop(),
            ),
            Expanded(child: Text(t('Setup_Decks'), style: h1)),
          ],
        ),
        body: [
          Container(
            padding: const EdgeInsets.all(4),
            decoration: BoxDecoration(
              color: C.surface,
              borderRadius: BorderRadius.circular(18),
              border: Border.all(color: C.border),
            ),
            child: Row(
              children: [
                seg(0, t('Decks_Mine'), mine.length),
                const SizedBox(width: 4),
                seg(1, t('Decks_Others'), others.length),
                if (p.prizes.isNotEmpty) ...[const SizedBox(width: 4), seg(2, t('Decks_Won'), p.prizes.length)],
              ],
            ),
          ),
          gap(16),
          if (all == null)
            Center(child: Text(t('Online_Connecting'), style: mutedStyle))
          else if (tiles.isEmpty)
            Container(
              padding: const EdgeInsets.all(24),
              decoration: BoxDecoration(
                color: C.surface,
                borderRadius: BorderRadius.circular(20),
                border: Border.all(color: C.border),
              ),
              child: Column(
                children: [
                  const WebIcon('layers', size: 32, color: C.muted),
                  gap(8),
                  Text(shown == 1 ? t('Decks_NoOthers') : t('Decks_Empty'), textAlign: TextAlign.center, style: mutedStyle),
                ],
              ),
            )
          else
            GridView.count(
              crossAxisCount: 2,
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              mainAxisSpacing: 12,
              crossAxisSpacing: 12,
              childAspectRatio: .95,
              children: tiles,
            ),
        ],
      );
    },
  );
}
