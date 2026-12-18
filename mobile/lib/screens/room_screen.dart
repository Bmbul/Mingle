import 'dart:math';

import 'package:flutter/material.dart';

import '../profile.dart';
import '../room.dart';
import '../strings.dart';
import '../ui.dart';
import '../widgets/face.dart';
import '../widgets/invite_friends.dart';
import '../widgets/question_card.dart';

/// The room's stages, numbered as on the server (RoomStage).
const lobby = 0, playing = 1, ended = 2, writing = 3, rules = 4;

/// The card's phases (GamePhase) and how it is answered (InputMode).
const answering = 0;
const spoken = 0, textInput = 1, choice = 2, playerVote = 3, scale = 4;

class RoomScreen extends StatelessWidget {
  const RoomScreen({super.key, required this.room, required this.profile});
  final Room room;
  final Profile profile;

  Map<String, dynamic> get v => room.view!;
  List<Map<String, dynamic>> get players => (v['players'] as List).cast<Map<String, dynamic>>();
  bool get host => players.any((p) => p['id'] == v['youId'] && p['isHost'] == true);

  @override
  Widget build(BuildContext context) {
    if (room.error case final String error) {
      room.clearError();
      WidgetsBinding.instance.addPostFrameCallback((_) => showError(context, error));
    }
    final game = v['game'] as Map<String, dynamic>?;
    final screen = switch (v['stage'] as int) {
      lobby => _lobby(),
      rules => _rules(),
      playing when game != null => _game(context, game),
      writing => Screen(
        body: [
          gap(120),
          const Center(child: CircularProgressIndicator()),
        ],
      ),
      _ => _end(),
    };
    if (!room.reconnecting) return screen;
    return Stack(
      children: [
        screen,
        Positioned(
          left: 16,
          right: 16,
          top: MediaQuery.of(context).padding.top + 8,
          child: Panel(color: C.accentSoft, child: Text(t('Online_Reconnecting'))),
        ),
      ],
    );
  }

  Widget _top(Widget left, [Widget? right]) => Row(
    children: [
      Expanded(child: left),
      right ??
          TextButton(
            onPressed: room.leave,
            child: Text(t('Online_Leave'), style: mutedStyle),
          ),
    ],
  );

  Widget _lobby() {
    final people = players.where((p) => p['bot'] == null).length;
    return Screen(
      top: _top(Text(t('Online_Room'), style: mutedStyle)),
      body: [
        Text(t('Join_Code'), style: mutedStyle, textAlign: TextAlign.center),
        SelectableText(
          v['code'] as String,
          textAlign: TextAlign.center,
          style: const TextStyle(fontSize: 44, fontWeight: FontWeight.w900, letterSpacing: 6, color: C.accentText),
        ),
        if (profile.on('friends'))
          InviteFriends(
            profile: profile,
            code: v['code'] as String,
            inRoom: {
              for (final p in players)
                if (p['connected'] == true && p['accountId'] != null) p['accountId'] as String,
            },
          ),
        gap(20),
        for (final p in players)
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: Panel(
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
              child: Row(
                children: [
                  Face(
                    name: p['name'] as String,
                    look: p['look'] as Map<String, dynamic>?,
                    size: 36,
                    color: palette[players.indexOf(p) % palette.length],
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Text(
                      p['id'] == v['youId'] ? '${p['name']} (${t('Online_You')})' : p['name'] as String,
                      style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600),
                    ),
                  ),
                  if (p['isHost'] == true) Text(t('Lobby_Host'), style: const TextStyle(color: C.accentText)),
                  if (p['connected'] == false) Text(t('Lobby_Offline'), style: mutedStyle),
                ],
              ),
            ),
          ),
      ],
      foot: host
          ? Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                if (people < 2) ...[Text(t('Lobby_NeedTwo'), style: mutedStyle), gap(8)],
                FilledButton(onPressed: people < 2 ? null : () => room.call('StartGame'), child: Text(t('Setup_Start'))),
              ],
            )
          : Text(t('Lobby_WaitingHost'), style: mutedStyle, textAlign: TextAlign.center),
    );
  }

  Widget _rules() {
    final settings = v['settings']['game'] as Map<String, dynamic>;
    final people = players.where((p) => p['bot'] == null).toList();
    final read = (v['readIds'] as List? ?? const []).cast<String>();
    final done = read.contains(v['youId']);
    final lines = [
      (Icons.style_outlined, 'Rules_questions_1'),
      settings['answerMode'] == 1 ? (Icons.forum_outlined, 'Rules_questions_talk') : (Icons.edit_outlined, 'Rules_questions_write'),
      if (settings['turnStyle'] == 1) (Icons.person_outline, 'Rules_questions_turns'),
      (Icons.skip_next_outlined, 'Rules_questions_skip'),
    ];
    return Screen(
      top: _top(Text(t('Online_Room'), style: mutedStyle)),
      body: [
        Text(t('Setup_Questions'), style: h1, textAlign: TextAlign.center),
        gap(20),
        for (final (icon, key) in lines)
          Padding(
            padding: const EdgeInsets.only(bottom: 14),
            child: Row(
              children: [
                Container(
                  width: 52,
                  height: 52,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(color: C.surface, borderRadius: BorderRadius.circular(14)),
                  child: Icon(icon, color: C.accentText, size: 26),
                ),
                const SizedBox(width: 14),
                Expanded(child: Text(t(key), style: const TextStyle(fontSize: 17, height: 1.35))),
              ],
            ),
          ),
      ],
      foot: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Text(t('Tunnels_ReadyCount', [people.where((p) => read.contains(p['id'])).length, people.length]), style: mutedStyle),
          gap(8),
          FilledButton(onPressed: done ? null : () => room.call('ReadRules'), child: Text((done ? t('Rules_Waiting') : t('Rules_Got')))),
        ],
      ),
    );
  }

  Widget _game(BuildContext context, Map<String, dynamic> g) {
    final input = g['input'] as int;
    final answeringNow = g['phase'] == answering;
    final mustAnswer = g['mustAnswer'] == true && g['myAnswer'] == null;
    final revealed = (g['revealedAnswers'] as List).cast<Map<String, dynamic>>();
    final options = (g['options'] as List).cast<String>();
    final next = g['next'] as Map<String, dynamic>?;
    final full = min(MediaQuery.of(context).size.height * .5, 520.0); // the website's full card
    final key = ValueKey('${g['cardNumber']}-${g['phase']}');
    return Screen(
      top: _top(
        Text(t('Play_CardOf', [g['cardNumber'], g['cardCount']]), style: mutedStyle),
        TextButton(
          onPressed: () => _confirmEnd(context),
          child: Text(t('Play_End'), style: mutedStyle),
        ),
      ),
      body: [
        Text(_who(g), style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w500)),
        gap(14),
        CardDeck(
          onSwipe: () => room.call(answeringNow ? 'Pass' : 'Next'),
          last: next == null,
          next: next == null ? null : CardFace(card: next, minHeight: full),
          child: answeringNow || revealed.isEmpty
              ? CardFace(key: key, card: g, showOptions: !mustAnswer, minHeight: full)
              : CardFace(
                  key: key,
                  card: g,
                  compact: true,
                  below: RevealList(card: g),
                ),
        ),
        if (answeringNow && mustAnswer)
          _AnswerInput(key: ValueKey(g['cardNumber']), input: input, options: options, players: players, room: room),
        if (answeringNow && !mustAnswer)
          Panel(
            child: Column(
              children: [
                Text(t('Online_WaitingOthers'), style: h2),
                gap(4),
                Text(t('Play_Answered', [g['answeredCount'], (g['answererIds'] as List).length]), style: mutedStyle),
                if (host) ...[gap(), OutlinedButton(onPressed: () => room.call('RevealAnswers'), child: Text(t('Guess_ShowNow')))],
              ],
            ),
          ),
        if (!answeringNow && revealed.isEmpty) Text(t('Play_TalkAboutIt'), style: mutedStyle, textAlign: TextAlign.center),
      ],
      foot: answeringNow
          ? OutlinedButton(onPressed: () => room.call('Pass'), child: Text(t('Play_Pass')))
          : Row(
              children: [
                IconButton(
                  tooltip: t('Play_Like'),
                  onPressed: () => room.call('React', [true]),
                  icon: Icon(g['myReaction'] == true ? Icons.favorite : Icons.favorite_border, color: C.accent),
                ),
                IconButton(
                  tooltip: t('Play_Dislike'),
                  onPressed: () => room.call('React', [false]),
                  icon: Icon(g['myReaction'] == false ? Icons.thumb_down : Icons.thumb_down_outlined, color: C.muted),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: FilledButton(onPressed: () => room.call('Next'), child: Text(t('Play_Next'))),
                ),
              ],
            ),
    );
  }

  /// The line above the card that says who answers it (WhoLine on the website).
  String _who(Map<String, dynamic> g) {
    final turn = g['turnPlayerName'] ?? '';
    if (g['input'] == spoken) {
      return v['settings']['game']['turnStyle'] == 1 ? t('Play_OutLoudOne', [turn]) : t('Play_OutLoudAll');
    }
    return (g['answererIds'] as List).length == 1 ? t('Play_Turn', [turn]) : t('Play_EveryoneAnswers');
  }

  Future<void> _confirmEnd(BuildContext context) async {
    final end = await showDialog<bool>(
      context: context,
      builder: (c) => AlertDialog(
        backgroundColor: C.surface,
        title: Text(t('Play_EndConfirm')),
        actions: [
          TextButton(onPressed: () => Navigator.pop(c, false), child: Text(t('Play_KeepPlaying'))),
          FilledButton(onPressed: () => Navigator.pop(c, true), child: Text(t('Play_End'))),
        ],
      ),
    );
    if (end == true) await room.call('EndGame');
  }

  Widget _end() {
    final summary = v['summary'] as Map<String, dynamic>?;
    return Screen(
      body: [
        gap(60),
        const Icon(Icons.celebration_outlined, size: 64, color: C.accent),
        gap(),
        Text(t('End_Title'), style: h1, textAlign: TextAlign.center),
        if (summary != null) ...[
          gap(6),
          Text(tp('End_Played', (summary['played'] as int) + (summary['passed'] as int)), style: mutedStyle, textAlign: TextAlign.center),
        ],
      ],
      foot: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (host)
            OutlinedButton(onPressed: () => room.call('BackToLobby'), child: Text(t('End_PlayAgain')))
          else
            Text(t('End_PlayAgainWait'), style: mutedStyle, textAlign: TextAlign.center),
          gap(8),
          FilledButton(onPressed: room.leave, child: Text(t('End_Home'))),
        ],
      ),
    );
  }
}

/// How this card is answered: written, one of the options, a player, or 1 to 10.
class _AnswerInput extends StatefulWidget {
  const _AnswerInput({super.key, required this.input, required this.options, required this.players, required this.room});
  final int input;
  final List<String> options;
  final List<Map<String, dynamic>> players;
  final Room room;

  @override
  State<_AnswerInput> createState() => _AnswerInputState();
}

class _AnswerInputState extends State<_AnswerInput> {
  final text = TextEditingController();

  void send(Map<String, Object> answer) => widget.room.call('SubmitAnswer', [answer]);

  @override
  Widget build(BuildContext context) => switch (widget.input) {
    textInput => Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(t('Play_YourAnswerHidden'), style: mutedStyle),
        gap(8),
        TextField(
          controller: text,
          maxLines: 4,
          minLines: 2,
          maxLength: 500, // Game.MaxTextLength
          onChanged: (_) => setState(() {}),
          decoration: InputDecoration(hintText: t('Play_WriteHere')),
        ),
        FilledButton(onPressed: text.text.trim().isEmpty ? null : () => send({'text': text.text.trim()}), child: Text(t('Play_Submit'))),
      ],
    ),
    choice => Column(
      children: [
        for (var i = 0; i < widget.options.length; i++)
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: OutlinedButton(
              onPressed: () => send({'choice': i}),
              child: Text(widget.options[i], textAlign: TextAlign.center),
            ),
          ),
      ],
    ),
    playerVote => GridView.count(
      crossAxisCount: 2,
      shrinkWrap: true,
      physics: const NeverScrollableScrollPhysics(),
      mainAxisSpacing: 8,
      crossAxisSpacing: 8,
      childAspectRatio: 2.8,
      children: [
        for (final p in widget.players)
          OutlinedButton(onPressed: () => send({'votedPlayerId': p['id'] as String}), child: Text(p['name'] as String)),
      ],
    ),
    scale => Wrap(
      alignment: WrapAlignment.center,
      spacing: 8,
      runSpacing: 8,
      children: [
        for (var n = 1; n <= 10; n++)
          SizedBox(
            width: 56,
            height: 56,
            child: OutlinedButton(
              style: OutlinedButton.styleFrom(minimumSize: Size.zero, padding: EdgeInsets.zero),
              onPressed: () => send({'scale': n}),
              child: Text('$n'),
            ),
          ),
      ],
    ),
    _ => const SizedBox.shrink(),
  };
}
