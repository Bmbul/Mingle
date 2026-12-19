import 'package:flutter/material.dart';

import '../profile.dart';
import '../strings.dart';
import '../ui.dart';
import '../widgets/face.dart';
import '../widgets/web.dart';

/// The leaderboards, as on the website: the most games this week or the most XP of all time, of everyone or of
/// friends. The top three get medals, then groups up to 100 each in their own colour; my own row is outlined and comes
/// after the top when I am lower.
class LeadersScreen extends StatefulWidget {
  const LeadersScreen({super.key, required this.profile});
  final Profile profile;

  @override
  State<LeadersScreen> createState() => _LeadersScreenState();
}

class _LeadersScreenState extends State<LeadersScreen> {
  bool week = true, mine = false, failed = false;
  List<Map<String, dynamic>>? rows;

  Profile get p => widget.profile;

  @override
  void initState() {
    super.initState();
    show(true, false);
  }

  Future<void> show(bool week, bool mine) async {
    setState(() {
      this.week = week;
      this.mine = mine;
      rows = null;
      failed = false;
    });
    try {
      final found = ((await p.api.get('/api/leaders?week=$week&mine=$mine')) as List).cast<Map<String, dynamic>>();
      if (mounted && this.week == week && this.mine == mine) setState(() => rows = found);
    } on Object {
      if (mounted) setState(() => failed = true);
    }
  }

  static const _medals = [Color(0xFFF5C542), Color(0xFFC9CED6), Color(0xFFD9925E)];
  static const _tiers = {5: Color(0xFF9B7CF6), 10: Color(0xFF4FB3F6), 20: Color(0xFF3DCB8A), 50: Color(0xFFF27BB5), 100: Color(0xFF8E97A3)};
  static int _tier(int rank) => rank <= 5
      ? 5
      : rank <= 10
      ? 10
      : rank <= 20
      ? 20
      : rank <= 50
      ? 50
      : 100;
  static int? _tierStart(int rank) => const {4: 5, 6: 10, 11: 20, 21: 50, 51: 100}[rank];

  /// The coins a place on everyone's weekly board brings on Monday.
  int prize(int rank) {
    if (!week || mine || !p.on('coins')) return 0;
    final coins = ((p.config?['coins'] as Map?)?['week'] as List? ?? const []).cast<int>();
    return rank <= coins.length ? coins[rank - 1] : 0;
  }

  /// [first] and [last]: the list's top and bottom row, whose outline (mine) follows the list's round corners.
  Widget row(Map<String, dynamic> r, {bool first = false, bool last = false}) {
    final rank = r['rank'] as int, me = r['me'] == true, value = r['value'] as int;
    final medal = rank <= 3 ? _medals[rank - 1] : null;
    final colour = medal ?? _tiers[_tier(rank)]!;
    final coins = prize(rank);
    return Container(
      constraints: const BoxConstraints(minHeight: 52),
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      decoration: BoxDecoration(
        color: Color.lerp(C.surface, colour, medal != null ? .14 : .09),
        border: me ? Border.all(color: Color.lerp(C.surface, colour, .55)!, width: 2) : null,
        borderRadius: BorderRadius.vertical(top: Radius.circular(first ? 19 : 0), bottom: Radius.circular(last ? 19 : 0)),
      ),
      child: Row(
        children: [
          medal != null
              ? Container(
                  width: 30,
                  height: 30,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(color: medal, shape: BoxShape.circle),
                  child: Text(
                    '$rank',
                    style: const TextStyle(color: ink, fontWeight: FontWeight.w800),
                  ),
                )
              : SizedBox(
                  width: 30,
                  child: Text(
                    '$rank',
                    textAlign: TextAlign.center,
                    style: TextStyle(color: colour, fontWeight: FontWeight.w800),
                  ),
                ),
          const SizedBox(width: 10),
          Face(name: r['name'] as String, look: r['look'] as Map<String, dynamic>?, size: 34, color: nameColor(r['name'] as String)),
          const SizedBox(width: 10),
          Expanded(
            child: Text(r['name'] as String, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
          ),
          Text(week ? tp('Leaders_Games', value) : '$value XP', style: const TextStyle(fontWeight: FontWeight.w700)),
          if (coins > 0) ...[
            const SizedBox(width: 6),
            Text(
              '+$coins',
              style: const TextStyle(color: Color(0xFFFFD23F), fontWeight: FontWeight.w800, fontSize: 13),
            ),
            const Coin(size: 14),
          ],
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final r = rows;
    Widget seg(bool on, String label, VoidCallback tap) => Expanded(
      child: Material(
        color: on ? C.text : Colors.transparent,
        borderRadius: BorderRadius.circular(14),
        child: InkWell(
          borderRadius: BorderRadius.circular(14),
          onTap: tap,
          child: SizedBox(
            height: 48,
            child: Center(
              child: Text(
                label,
                style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: on ? C.bg : C.muted),
              ),
            ),
          ),
        ),
      ),
    );
    return Screen(
      top: Row(
        children: [
          IconButton(
            tooltip: t('Common_Back'),
            icon: const WebIcon('back', color: C.text),
            onPressed: () => Navigator.of(context).pop(),
          ),
          Expanded(child: Text(t('Leaders_Title'), style: h1)),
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
              seg(week, t('Leaders_Week'), () => show(true, mine)),
              const SizedBox(width: 4),
              seg(!week, t('Leaders_Xp'), () => show(false, mine)),
            ],
          ),
        ),
        if (p.on('friends')) ...[
          gap(12),
          Row(
            children: [
              ChoiceChip(label: Text(t('Leaders_All')), selected: !mine, onSelected: (_) => show(week, false)),
              const SizedBox(width: 8),
              ChoiceChip(label: Text(t('Friends_Title')), selected: mine, onSelected: (_) => show(week, true)),
            ],
          ),
        ],
        gap(16),
        if (r == null)
          Center(child: Text(failed ? t('Online_ConnectFailed') : t('Online_Connecting'), style: mutedStyle))
        else if (r.isEmpty)
          Center(child: Text(t('Leaders_Nobody'), style: mutedStyle))
        else
          ClipRRect(
            borderRadius: BorderRadius.circular(20),
            child: DecoratedBox(
              decoration: BoxDecoration(
                color: C.surface,
                border: Border.all(color: C.border),
                borderRadius: BorderRadius.circular(20),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  for (var i = 0; i < r.length; i++) ...[
                    if (i > 0 && (r[i]['rank'] as int) > (r[i - 1]['rank'] as int) + 1)
                      const Padding(
                        padding: EdgeInsets.symmetric(vertical: 4),
                        child: Text('⋯', textAlign: TextAlign.center, style: mutedStyle),
                      )
                    else if (_tierStart(r[i]['rank'] as int) case final upTo?)
                      Container(
                        padding: const EdgeInsets.fromLTRB(12, 10, 12, 4),
                        decoration: const BoxDecoration(
                          border: Border(top: BorderSide(color: C.border)),
                        ),
                        child: Text(t('Leaders_Top', [upTo]), style: mutedStyle.copyWith(fontSize: 12, fontWeight: FontWeight.w800)),
                      )
                    else if (i > 0)
                      Container(height: 1, color: C.border),
                    row(r[i], first: i == 0, last: i == r.length - 1),
                  ],
                ],
              ),
            ),
          ),
      ],
    );
  }
}
