import 'package:flutter/material.dart';

import '../room.dart';
import '../strings.dart';
import '../ui.dart';

/// The card kinds of the questions game; a deck is offered when it has cards of these.
const questionKinds = {'open', 'finish', 'wyr', 'likely', 'rate', 'cringe'}; // CardKinds.Regular on the server

/// The host picks the decks for a questions room.
class DecksScreen extends StatefulWidget {
  const DecksScreen({super.key, required this.room, required this.name, this.couple = false});
  final Room room;
  final String name;

  /// Started from the couple tile, as RoomSettings.Couple on the server.
  final bool couple;

  @override
  State<DecksScreen> createState() => _DecksScreenState();
}

class _DecksScreenState extends State<DecksScreen> {
  List<(String id, String name, int cards)>? decks;
  final picked = <String>{};
  bool busy = false;

  @override
  void initState() {
    super.initState();
    // shortcut: the starter deck file has every card (about 2 MB); a short list from the server would be lighter.
    widget.room.api
        .get('/api/decks')
        .then((all) {
          final list = [
            for (final d in (all as List).cast<Map<String, dynamic>>())
              if ((d['cards'] as List).where((c) => questionKinds.contains(c['kind'])).length case final n when n > 0)
                (d['id'] as String, _name(d['name']), n),
          ];
          if (mounted) setState(() => decks = list);
        })
        .catchError((Object _) {
          if (mounted) showError(context, t('Online_ConnectFailed'));
        });
  }

  static String _name(Object? name) => name is Map ? (name[Strings.lang] ?? name['en'] ?? '') as String : '$name';

  Future<void> create() async {
    setState(() => busy = true);
    await widget.room.create(widget.name, picked.toList(), couple: widget.couple);
    if (!mounted) return;
    setState(() => busy = false);
    if (widget.room.error case final String error) {
      widget.room.clearError();
      showError(context, error);
    } else {
      Navigator.of(context).pop();
    }
  }

  @override
  Widget build(BuildContext context) => Screen(
    top: Row(
      children: [
        IconButton(icon: const Icon(Icons.arrow_back_ios_new), onPressed: () => Navigator.of(context).pop()),
        Text(t('Setup_Questions'), style: h2),
      ],
    ),
    body: [
      Text(t('Setup_Decks'), style: mutedStyle),
      gap(),
      if (decks == null)
        const Center(
          child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator()),
        ),
      for (final (id, name, cards) in decks ?? const <(String, String, int)>[])
        Padding(
          padding: const EdgeInsets.only(bottom: 8),
          child: Material(
            color: picked.contains(id) ? C.accentSoft : C.surface,
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(14),
              side: BorderSide(color: picked.contains(id) ? C.accent : C.border),
            ),
            child: ListTile(
              title: Text(name, style: const TextStyle(fontWeight: FontWeight.w600)),
              trailing: Text('$cards', style: mutedStyle),
              onTap: () => setState(() => picked.contains(id) ? picked.remove(id) : picked.add(id)),
            ),
          ),
        ),
    ],
    foot: FilledButton(onPressed: picked.isEmpty || busy ? null : create, child: Text(t('Setup_CreateRoom'))),
  );
}
