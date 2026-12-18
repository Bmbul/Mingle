import 'package:flutter/material.dart';

import '../api.dart';
import '../room.dart';
import '../strings.dart';
import '../ui.dart';
import 'decks.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key, required this.room, required this.onSignedOut, required this.onLang});
  final Room room;
  final VoidCallback onSignedOut;
  final VoidCallback onLang;

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  final code = TextEditingController();
  String name = '';

  Api get api => widget.room.api;

  @override
  void initState() {
    super.initState();
    api.get('/api/account/me').then((me) {
      if (mounted && me is Map) setState(() => name = (me['name'] as String?) ?? (me['username'] as String? ?? ''));
    }).catchError((_) {});
  }

  Future<void> join() async {
    if (code.text.trim().isEmpty) return;
    await widget.room.join(code.text, name);
    final error = widget.room.error;
    if (mounted && error != null) {
      widget.room.clearError();
      showError(context, error);
    }
  }

  @override
  Widget build(BuildContext context) => Screen(
        top: Row(children: [
          for (final (lang, label) in const [('hy', 'Հայ'), ('en', 'Eng'), ('ru', 'Рус')])
            Padding(
              padding: const EdgeInsets.only(right: 6),
              child: ChoiceChip(
                label: Text(label),
                selected: Strings.lang == lang,
                onSelected: (_) {
                  Strings.lang = lang;
                  widget.onLang();
                },
              ),
            ),
          const Spacer(),
          IconButton(
            tooltip: t('Account_SignOut'),
            icon: const Icon(Icons.logout, color: C.muted),
            onPressed: () async {
              await api.signOut();
              widget.onSignedOut();
            },
          ),
        ]),
        body: [
          gap(20),
          Text(name, style: mutedStyle),
          gap(4),
          Text(t('Home_PlayOnline'), style: h1),
          gap(6),
          Text(t('Home_PlayOnlineDesc'), style: mutedStyle),
          gap(28),
          FilledButton(
            onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(
                builder: (_) => DecksScreen(room: widget.room, name: name))),
            child: Text(t('Home_CreateRoom')),
          ),
          gap(32),
          Text(t('Home_HaveCode'), style: h2),
          gap(10),
          TextField(
            controller: code,
            textCapitalization: TextCapitalization.characters,
            autocorrect: false,
            maxLength: 8,
            onSubmitted: (_) => join(),
            decoration: InputDecoration(labelText: t('Join_Code'), counterText: ''),
          ),
          gap(10),
          OutlinedButton(onPressed: join, child: Text(t('Join_Button'))),
        ],
      );
}
