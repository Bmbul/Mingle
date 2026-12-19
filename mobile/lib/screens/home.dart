import 'package:flutter/material.dart';

import '../profile.dart';
import '../room.dart';
import '../strings.dart';
import '../ui.dart';
import '../widgets/tabs.dart';
import 'decks.dart';
import 'sign_in.dart';

/// The games half, as the website's home: who is playing first (a couple or a group), then a room code to join.
// shortcut: the daily question and the players' decks are left out for now, as agreed; add their tiles here later.
class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key, required this.room, required this.profile, required this.onLang, required this.onSignedIn});
  final Room room;
  final Profile profile;
  final VoidCallback onLang;

  /// Online games need an account, as on the website: without one, a tap asks to sign in first.
  final VoidCallback onSignedIn;

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  static double _width(String text, TextStyle style) => (TextPainter(
    text: TextSpan(text: text, style: style),
    textDirection: TextDirection.ltr,
  )..layout()).width;

  final code = TextEditingController();

  /// Signed in, or asked to sign in first; false when they went back instead.
  Future<bool> account() async {
    if (widget.profile.api.signedIn) return true;
    await Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => SignInScreen(api: widget.profile.api, onSignedIn: widget.onSignedIn, over: true),
      ),
    );
    if (widget.profile.api.signedIn) await widget.profile.load(); // the name the room shows
    return widget.profile.api.signedIn;
  }

  Future<void> join() async {
    if (code.text.trim().length < 4 || !await account() || !mounted) return;
    await widget.room.join(code.text, widget.profile.name);
    final error = widget.room.error;
    if (mounted && error != null) {
      widget.room.clearError();
      showError(context, error);
    }
  }

  /// Only the questions game is in the app so far, so either tile goes straight to its decks.
  Future<void> play({required bool couple}) async {
    if (!await account() || !mounted) return;
    await Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => DecksScreen(room: widget.room, name: widget.profile.name, couple: couple),
      ),
    );
  }

  Widget _tile({required bool couple}) => Expanded(
    child: Material(
      color: couple ? const Color(0xFFFF6FB5) : C.accent,
      borderRadius: BorderRadius.circular(28),
      child: InkWell(
        borderRadius: BorderRadius.circular(28),
        onTap: () => play(couple: couple),
        child: Container(
          constraints: const BoxConstraints(minHeight: 196),
          padding: const EdgeInsets.fromLTRB(18, 20, 18, 20),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Icon(
                couple ? Icons.favorite_border : Icons.people_outline,
                size: 40,
                color: couple ? const Color(0xFF2A0A1B) : const Color(0xFF1A0E09),
              ),
              const SizedBox(height: 28),
              Builder(
                builder: (context) {
                  // The tile's text width: half the screen less the page's sides (20), the gap (12) and the tile's sides (18).
                  final room = (MediaQuery.sizeOf(context).width - 40 - 12) / 2 - 36;
                  final style = TextStyle(
                    fontWeight: FontWeight.w800,
                    height: 1.15,
                    color: couple ? const Color(0xFF2A0A1B) : const Color(0xFF1A0E09),
                  );
                  final title = couple ? t('Home_Couple') : t('Home_Group');
                  // As big as the website's (24), but small enough that no word is cut in two («Компанией»).
                  var size = 24.0;
                  while (size > 16 && title.split(' ').any((w) => _width(w, style.copyWith(fontSize: size)) > room)) {
                    size--;
                  }
                  return Text(title, style: style.copyWith(fontSize: size));
                },
              ),
              const SizedBox(height: 4),
              Text(
                (couple ? t('Home_CoupleSub') : t('Home_GroupSub')),
                style: TextStyle(
                  fontSize: 14,
                  fontWeight: FontWeight.w600,
                  color: couple ? const Color(0xFF2A0A1B) : const Color(0xFF1A0E09),
                ),
              ),
            ],
          ),
        ),
      ),
    ),
  );

  @override
  Widget build(BuildContext context) => Screen(
    top: Row(
      children: [
        Text.rich(
          const TextSpan(
            children: [
              TextSpan(text: 'Mingle'),
              TextSpan(
                text: '.',
                style: TextStyle(color: C.accent),
              ),
            ],
          ),
          style: const TextStyle(fontSize: 34, fontWeight: FontWeight.w700, letterSpacing: -.3),
        ),
        const Spacer(),
        LangMenu(onPicked: widget.onLang),
      ],
    ),
    body: [
      gap(8),
      IntrinsicHeight(
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [_tile(couple: true), const SizedBox(width: 12), _tile(couple: false)],
        ),
      ),
      gap(14),
      // The join card: the code on one line, Join once there are four letters.
      Container(
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
        decoration: BoxDecoration(
          color: C.surface,
          borderRadius: BorderRadius.circular(22),
          border: Border.all(color: C.border),
        ),
        child: Column(
          children: [
            Row(
              children: [
                Text(t('Home_HaveCode'), style: mutedStyle.copyWith(fontSize: 14)),
                const SizedBox(width: 12),
                Expanded(
                  child: TextField(
                    controller: code,
                    maxLength: 4,
                    autocorrect: false,
                    textCapitalization: TextCapitalization.characters,
                    onChanged: (_) => setState(() {}),
                    onSubmitted: (_) => join(),
                    style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w800, letterSpacing: 4),
                    decoration: const InputDecoration(
                      hintText: 'ABCD',
                      counterText: '',
                      filled: false,
                      border: InputBorder.none,
                      enabledBorder: InputBorder.none,
                      focusedBorder: InputBorder.none,
                    ),
                  ),
                ),
              ],
            ),
            if (code.text.trim().length == 4) ...[
              gap(8),
              FilledButton(
                style: FilledButton.styleFrom(backgroundColor: const Color(0xFF4CC9F0), foregroundColor: const Color(0xFF06212C)),
                onPressed: join,
                child: Text(t('Join_Button'), style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w800)),
              ),
              gap(8),
            ],
          ],
        ),
      ),
    ],
  );
}
