import 'package:flutter/material.dart';

import '../api.dart';
import '../catalog.dart';
import '../profile.dart';
import '../room.dart';
import '../strings.dart';
import '../ui.dart';
import '../widgets/badges.dart';
import '../widgets/face.dart';
import '../widgets/web.dart';
import 'about_you.dart';
import 'friends.dart';
import 'leaders.dart';
import 'my_decks.dart';
import 'shop.dart';

/// The profile half, as the website's profile page: you in your own colours, your level, your numbers, what you
/// told about yourself, your friends and decks; then your badges and this week's leaders.
// shortcut: the settings page is not in the app yet; the gear only signs out.
class ProfileScreen extends StatelessWidget {
  const ProfileScreen({super.key, required this.profile, required this.room, required this.onSignedOut});
  final Profile profile;
  final Room room;
  final VoidCallback onSignedOut;

  Api get api => profile.api;

  Future<void> _open(BuildContext context, Widget screen) async {
    await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => screen));
    profile.load();
  }

  void _settings(BuildContext context) => showModalBottomSheet<void>(
    context: context,
    backgroundColor: C.surface,
    builder: (sheet) => SafeArea(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: OutlinedButton.icon(
          icon: const Icon(Icons.logout),
          label: Text(t('Account_SignOut')),
          onPressed: () async {
            Navigator.of(sheet).pop();
            await api.signOut();
            onSignedOut();
          },
        ),
      ),
    ),
  );

  @override
  Widget build(BuildContext context) => ListenableBuilder(
    listenable: profile,
    builder: (context, _) => Screen(
      top: Row(
        children: [
          Expanded(child: Text(t('Account_Title'), style: h1)),
          if (profile.on('coins'))
            IconButton(
              tooltip: t('Shop_Title'),
              icon: const Icon(Icons.storefront_outlined, color: Color(0xFFFFD23F), size: 30),
              onPressed: () => _open(context, ShopScreen(profile: profile)),
            ),
          IconButton(
            tooltip: t('Account_Settings'),
            icon: const Icon(Icons.settings_outlined, color: C.text),
            onPressed: () => _settings(context),
          ),
        ],
      ),
      body: profile.me == null
          ? [gap(60), Center(child: Text(t('Online_Connecting'), style: mutedStyle))]
          : [
              _you(context),
              if (profile.on('badges') && profile.overview?['progress'] != null) ..._badges(),
              if (profile.on('leaders')) ..._leaders(context),
            ],
    ),
  );

  Widget _you(BuildContext context) {
    final p = profile;
    final colour = p.look?['color'] is String ? hex(p.look!['color'] as String) : nameColor(p.username);
    final level = p.level, start = p.levelStart(level), next = p.levelStart(level + 1);
    final progress = p.overview?['progress'] as Map<String, dynamic>?;
    final badges = (progress?['badges'] as List? ?? const []).cast<Map<String, dynamic>>();
    final games = badges.where((b) => b['id'] == 'first').firstOrNull?['have'] as int? ?? 0;
    final streak = progress?['streak'] as Map<String, dynamic>? ?? const {};
    final friends = (p.friends['friends'] as List? ?? const []).cast<Map<String, dynamic>>();
    // The answers come in the questions' own order; each option has its own label.
    final answers = (p.overview?['answers'] as Map<String, dynamic>? ?? const {});
    final tags = [
      for (final q in aboutQuestions)
        for (final o in (answers[q.$1] as List? ?? const []).cast<String>()) t('Profile_${q.$1}_$o'),
    ];
    // As ProfileQuestions.Percent: a quarter for signing up, the rest for the answers.
    final percent = 25 + 75 * aboutQuestions.where((q) => answers.containsKey(q.$1)).length ~/ aboutQuestions.length;
    const maxTags = 8;

    Widget stat(String value, String label, {bool flame = false}) => Expanded(
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
        decoration: BoxDecoration(color: const Color(0xFF22222A), borderRadius: BorderRadius.circular(12)),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Text(value, style: const TextStyle(fontSize: 19, fontWeight: FontWeight.w800, height: 1.2)),
                if (flame) const Icon(Icons.local_fire_department_outlined, color: C.accent, size: 20),
              ],
            ),
            Text(label, maxLines: 1, overflow: TextOverflow.ellipsis, style: mutedStyle.copyWith(fontSize: 12)),
          ],
        ),
      ),
    );

    return Container(
      padding: const EdgeInsets.fromLTRB(16, 18, 16, 8),
      decoration: youDecoration(p.look, p.username),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Face(name: p.name, look: p.look, size: 64, color: colour),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(p.name, style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w800, height: 1.2)),
                    if (p.name.toLowerCase() != p.username.toLowerCase()) Text('@${p.username}', style: mutedStyle.copyWith(fontSize: 14)),
                  ],
                ),
              ),
            ],
          ),
          if (p.on('levels')) ...[
            gap(14),
            Row(
              children: [
                Expanded(
                  child: Text(t('Level', [level]), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14)),
                ),
                Text(
                  t('Xp_Left', [next - p.xp]),
                  style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14, color: C.muted),
                ),
              ],
            ),
            gap(6),
            ClipRRect(
              borderRadius: BorderRadius.circular(4),
              child: LinearProgressIndicator(
                value: next > start ? (p.xp - start) / (next - start) : 0,
                minHeight: 8,
                color: C.accent,
                backgroundColor: C.border,
              ),
            ),
          ],
          if (progress != null) ...[
            gap(14),
            Row(
              children: [
                stat('$games', t('Stats_Games')),
                const SizedBox(width: 6),
                stat('${p.cards ?? 0}', t('Stats_Cards')),
                if (p.on('friends')) ...[const SizedBox(width: 6), stat('${friends.length}', t('Stats_Friends'))],
              ],
            ),
            if (p.on('streak')) ...[
              gap(6),
              Row(
                children: [
                  stat('${streak['current'] ?? 0}', t('Friend_Streak'), flame: true),
                  const SizedBox(width: 6),
                  stat('${streak['best'] ?? 0}', t('Friend_StreakBest')),
                ],
              ),
            ],
          ],
          gap(14),
          // What you told about yourself, then how much is left, or the way to change it.
          InkWell(
            onTap: () => _open(context, AboutYouScreen(profile: p)),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                if (tags.isNotEmpty) ...[
                  Wrap(
                    spacing: 6,
                    runSpacing: 6,
                    children: [
                      for (final tag in tags.take(maxTags))
                        Container(
                          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                          decoration: BoxDecoration(color: colour.withValues(alpha: .18), borderRadius: BorderRadius.circular(999)),
                          child: Text(
                            tag,
                            style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700, color: Color.lerp(C.text, colour, .55)),
                          ),
                        ),
                      if (tags.length > maxTags)
                        Padding(
                          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                          child: Text('+${tags.length - maxTags}', style: mutedStyle.copyWith(fontSize: 13, fontWeight: FontWeight.w700)),
                        ),
                    ],
                  ),
                  gap(10),
                ],
                SizedBox(
                  height: 44,
                  child: percent < 100
                      ? Row(
                          children: [
                            Expanded(
                              child: Column(
                                mainAxisAlignment: MainAxisAlignment.center,
                                crossAxisAlignment: CrossAxisAlignment.stretch,
                                children: [
                                  Text(t('Profile_Ready', [percent]), style: mutedStyle.copyWith(fontSize: 13)),
                                  gap(4),
                                  ClipRRect(
                                    borderRadius: BorderRadius.circular(4),
                                    child: LinearProgressIndicator(
                                      value: percent / 100,
                                      minHeight: 8,
                                      color: C.accent,
                                      backgroundColor: C.border,
                                    ),
                                  ),
                                ],
                              ),
                            ),
                            const SizedBox(width: 12),
                            Text(
                              t('Profile_Finish'),
                              style: const TextStyle(color: C.accentText, fontWeight: FontWeight.w800, fontSize: 14),
                            ),
                            const WebIcon('forward', size: 18, color: C.accentText),
                          ],
                        )
                      : Row(
                          children: [
                            Expanded(child: Text(t('Profile_About'), style: mutedStyle.copyWith(fontSize: 13))),
                            const WebIcon('forward', size: 18, color: C.muted),
                          ],
                        ),
                ),
              ],
            ),
          ),
          if (p.on('friends')) ...[
            gap(14),
            // The friends: a line across the panel, the count, and their faces sliding sideways.
            Container(height: 1, color: C.border),
            InkWell(
              onTap: () => _open(context, FriendsScreen(profile: p)),
              child: SizedBox(
                height: 52,
                child: Row(
                  children: [
                    Text(t('Friends_Title'), style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700)),
                    const SizedBox(width: 8),
                    Text('${friends.length}', style: mutedStyle.copyWith(fontSize: 14, fontWeight: FontWeight.w700)),
                    const Spacer(),
                    if ((p.friends['incoming'] as List? ?? const []).isNotEmpty)
                      Container(
                        padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 2),
                        margin: const EdgeInsets.only(right: 6),
                        decoration: BoxDecoration(color: C.accent, borderRadius: BorderRadius.circular(12)),
                        child: Text(
                          '${(p.friends['incoming'] as List).length}',
                          style: const TextStyle(color: C.onAccent, fontWeight: FontWeight.w800, fontSize: 13),
                        ),
                      ),
                    const WebIcon('forward', size: 20, color: C.text),
                  ],
                ),
              ),
            ),
            if (friends.isNotEmpty)
              SizedBox(
                height: 92,
                child: ListView(
                  scrollDirection: Axis.horizontal,
                  children: [
                    for (final f in friends.take(15))
                      SizedBox(
                        width: 70,
                        child: Column(
                          children: [
                            Face(
                              name: f['name'] as String,
                              look: f['look'] as Map<String, dynamic>?,
                              size: 52,
                              color: nameColor(f['username'] as String),
                            ),
                            gap(6),
                            Text(
                              f['name'] as String,
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
                            ),
                          ],
                        ),
                      ),
                  ],
                ),
              ),
          ],
          // Your decks: the count, then the first ones as small tiles sliding sideways.
          if (!p.on('friends')) gap(14),
          Container(height: 1, color: C.border),
          InkWell(
            onTap: () => _open(context, MyDecksScreen(profile: p, room: room)),
            child: SizedBox(
              height: 52,
              child: Row(
                children: [
                  Text(t('Setup_Decks'), style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700)),
                  if ((p.decks?.length ?? 0) > 0) ...[
                    const SizedBox(width: 8),
                    Text('${p.decks!.length}', style: mutedStyle.copyWith(fontSize: 14, fontWeight: FontWeight.w700)),
                  ],
                  const Spacer(),
                  const WebIcon('forward', size: 20, color: C.text),
                ],
              ),
            ),
          ),
          if (p.decks case final decks? when decks.isNotEmpty)
            Padding(
              padding: const EdgeInsets.only(bottom: 14),
              child: SizedBox(
                height: 140, // three lines of a long name, then the game and the cards, as the website's tile grows to fit
                child: ListView.separated(
                  scrollDirection: Axis.horizontal,
                  itemCount: decks.length.clamp(0, 15),
                  separatorBuilder: (_, _) => const SizedBox(width: 8),
                  itemBuilder: (_, i) {
                    final deck = DeckLook(decks[i].$1);
                    return Container(
                      width: 128,
                      padding: const EdgeInsets.fromLTRB(10, 12, 10, 10),
                      decoration: BoxDecoration(color: deck.color, borderRadius: BorderRadius.circular(20)),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          WebIcon(deck.icon, size: 22),
                          const SizedBox(height: 10),
                          Expanded(
                            child: Text(
                              deck.name,
                              maxLines: 3,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(color: ink, fontSize: 13, fontWeight: FontWeight.w800, height: 1.2),
                            ),
                          ),
                          Text(
                            deck.game,
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(color: Color(0xAD14110F), fontSize: 11, fontWeight: FontWeight.w700),
                          ),
                          Text(
                            tp('Cards', deck.cards.length),
                            style: const TextStyle(color: Color(0xBF14110F), fontSize: 11, fontWeight: FontWeight.w600),
                          ),
                        ],
                      ),
                    );
                  },
                ),
              ),
            ),
        ],
      ),
    );
  }

  List<Widget> _badges() {
    final badges = ((profile.overview!['progress'] as Map)['badges'] as List).cast<Map<String, dynamic>>();
    final coins = profile.on('coins') ? ((profile.config?['coins'] as Map?)?['badge'] as List? ?? const []).cast<int>() : const <int>[];
    final level = badges.fold<int>(0, (s, b) => s + (b['level'] as int)), steps = badges.fold<int>(0, (s, b) => s + (b['steps'] as int));
    return [
      gap(24),
      Text.rich(
        TextSpan(
          children: [
            TextSpan(text: '${t('Badges_Title')}  '),
            TextSpan(
              text: '$level/$steps',
              style: const TextStyle(color: C.muted),
            ),
          ],
        ),
        style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w700),
      ),
      gap(10),
      Badges(badges: badges, rewards: coins),
    ];
  }

  /// This week's top three on steps, second on the left and third on the right, and my own place above them.
  List<Widget> _leaders(BuildContext context) {
    final rows = (profile.overview?['leaders'] as List? ?? const []).cast<Map<String, dynamic>>();
    final my = rows.where((r) => r['me'] == true).firstOrNull;
    const steps = [(Color(0xFFF5C542), 86.0), (Color(0xFFC9CED6), 64.0), (Color(0xFFD9925E), 50.0)];
    Widget spot(int i) {
      final row = rows[i];
      final (colour, height) = steps[i];
      return Expanded(
        child: Column(
          mainAxisAlignment: MainAxisAlignment.end,
          children: [
            Face(
              name: row['name'] as String,
              look: row['look'] as Map<String, dynamic>?,
              size: i == 0 ? 60 : 52,
              color: nameColor(row['name'] as String),
            ),
            gap(6),
            Text(
              row['name'] as String,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
            ),
            gap(6),
            Container(
              height: height,
              width: double.infinity,
              padding: const EdgeInsets.only(top: 8),
              decoration: BoxDecoration(
                color: colour,
                borderRadius: const BorderRadius.vertical(top: Radius.circular(14), bottom: Radius.circular(6)),
              ),
              child: Column(
                children: [
                  Text(
                    '${row['rank']}',
                    style: const TextStyle(color: ink, fontSize: 22, fontWeight: FontWeight.w800, height: 1),
                  ),
                  const SizedBox(height: 2),
                  Text(
                    tp('Leaders_Games', row['value'] as int),
                    maxLines: 1,
                    style: const TextStyle(color: Color(0xBF14110F), fontSize: 13, fontWeight: FontWeight.w700, height: 1.1),
                  ),
                ],
              ),
            ),
          ],
        ),
      );
    }

    return [
      gap(24),
      Text('${t('Leaders_Title')} · ${t('Leaders_Week')}', style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w700)),
      gap(10),
      // A tap opens the whole board, as on the website.
      GestureDetector(
        onTap: () => _open(context, LeadersScreen(profile: profile)),
        child: Container(
          padding: const EdgeInsets.fromLTRB(16, 16, 16, 6),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(24),
            border: Border.all(color: C.border),
            gradient: LinearGradient(
              begin: Alignment.topCenter,
              end: const Alignment(0, -.2),
              colors: [Color.lerp(C.surface, const Color(0xFFF5C542), .14)!, C.surface],
            ),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (my != null)
                Align(
                  alignment: Alignment.centerRight,
                  child: Container(
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                    decoration: BoxDecoration(color: const Color(0xFF24191A), borderRadius: BorderRadius.circular(999)),
                    child: Text(
                      t('Leaders_Mine', [my['rank']]),
                      style: const TextStyle(color: C.accentText, fontSize: 13, fontWeight: FontWeight.w800),
                    ),
                  ),
                ),
              if (rows.isEmpty)
                Padding(
                  padding: const EdgeInsets.only(bottom: 10),
                  child: Text(t('Leaders_Nobody'), style: mutedStyle),
                )
              else
                Row(
                  crossAxisAlignment: CrossAxisAlignment.end,
                  children: [
                    for (final i in [1, 0, 2]) ...[
                      if (i < rows.length) spot(i) else const Expanded(child: SizedBox()),
                      if (i != 2) const SizedBox(width: 8),
                    ],
                  ],
                ),
            ],
          ),
        ),
      ),
    ];
  }
}
