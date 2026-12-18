import 'package:flutter/material.dart';

import '../catalog.dart';
import '../profile.dart';
import '../strings.dart';
import '../ui.dart';
import '../widgets/face.dart';
import '../widgets/web.dart';

/// "About me", as on the website: one quick question per screen, answered with taps and saved as you go; each can be
/// skipped. Once all are answered it opens on the answers instead, and a tap changes one.
class AboutYouScreen extends StatefulWidget {
  const AboutYouScreen({super.key, required this.profile});
  final Profile profile;

  @override
  State<AboutYouScreen> createState() => _AboutYouScreenState();
}

class _AboutYouScreenState extends State<AboutYouScreen> {
  late final Map<String, List<String>> answers = {
    for (final e in (widget.profile.overview?['answers'] as Map<String, dynamic>? ?? const {}).entries)
      e.key: (e.value as List).cast<String>().toList(),
  };
  late bool overview = aboutQuestions.every((q) => answers.containsKey(q.$1));
  bool single = false, busy = false;
  int step = 0;

  static const _basics = ['age', 'gender', 'city', 'relationship', 'occupation'];
  static const _likes = ['hobbies', 'music', 'food', 'talk'];
  static final _groups = [
    ('basics', _basics),
    ('likes', _likes),
    (
      'life',
      [
        for (final q in aboutQuestions)
          if (!_basics.contains(q.$1) && !_likes.contains(q.$1)) q.$1,
      ],
    ),
  ];

  Color get colour {
    final look = widget.profile.look;
    return look?['color'] is String ? hex(look!['color'] as String) : nameColor(widget.profile.username);
  }

  void toggle((String, bool, List<String>) q, String option) => setState(() {
    final picked = answers[q.$1] ?? [];
    if (!q.$2) {
      picked.contains(option) ? picked.clear() : (picked..clear()).add(option);
    } else if (!picked.remove(option)) {
      picked.add(option);
    }
    picked.isEmpty ? answers.remove(q.$1) : answers[q.$1] = picked;
  });

  Future<void> next() async {
    setState(() => busy = true);
    await widget.profile.api.send('PUT', '/api/account/profile', {'answers': answers}).catchError((_) => (0, null));
    if (!mounted) return;
    setState(() => busy = false);
    if (single) {
      setState(() {
        overview = true;
        single = false;
      });
    } else if (step < aboutQuestions.length - 1) {
      setState(() => step++);
    } else {
      Navigator.of(context).pop();
    }
  }

  Widget tag(String text, {bool empty = false}) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
    decoration: BoxDecoration(
      color: empty ? Colors.transparent : colour.withValues(alpha: .18),
      borderRadius: BorderRadius.circular(999),
      border: empty ? Border.all(color: C.border) : null,
    ),
    child: Text(
      text,
      style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700, color: empty ? C.muted : Color.lerp(C.text, colour, .55)),
    ),
  );

  @override
  Widget build(BuildContext context) {
    final q = aboutQuestions[step];
    final picked = answers[q.$1] ?? const <String>[];
    final last = single || step == aboutQuestions.length - 1;
    return Screen(
      top: Row(
        children: [
          IconButton(
            tooltip: t('Common_Back'),
            icon: const WebIcon('back', color: C.text),
            onPressed: () => Navigator.of(context).pop(),
          ),
          Expanded(child: Text(t('Profile_About'), style: h1)),
          if (!overview && !single) Text(t('Profile_Step', [step + 1, aboutQuestions.length]), style: mutedStyle.copyWith(fontSize: 14)),
        ],
      ),
      body: overview
          ? [
              for (final (group, ids) in _groups) ...[
                Text(t('Profile_Group_$group'), style: mutedStyle.copyWith(fontSize: 14, fontWeight: FontWeight.w700)),
                gap(8),
                Panel(
                  child: Column(
                    children: [
                      for (final id in ids)
                        InkWell(
                          onTap: () => setState(() {
                            step = aboutQuestions.indexWhere((x) => x.$1 == id);
                            overview = false;
                            single = true;
                          }),
                          child: Padding(
                            padding: const EdgeInsets.symmetric(vertical: 10),
                            child: Row(
                              children: [
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment: CrossAxisAlignment.start,
                                    children: [
                                      Text(t('Profile_$id'), style: mutedStyle.copyWith(fontSize: 13)),
                                      gap(6),
                                      Wrap(
                                        spacing: 6,
                                        runSpacing: 6,
                                        children: [
                                          if ((answers[id] ?? const []).isEmpty) tag(t('Profile_Answer'), empty: true),
                                          for (final o in answers[id] ?? const <String>[]) tag(t('Profile_${id}_$o')),
                                        ],
                                      ),
                                    ],
                                  ),
                                ),
                                const WebIcon('pen', size: 16, color: C.muted),
                              ],
                            ),
                          ),
                        ),
                    ],
                  ),
                ),
                gap(16),
              ],
            ]
          : [
              if (!single) ...[
                ClipRRect(
                  borderRadius: BorderRadius.circular(4),
                  child: LinearProgressIndicator(
                    value: (step + 1) / aboutQuestions.length,
                    minHeight: 8,
                    color: C.accent,
                    backgroundColor: C.border,
                  ),
                ),
                gap(16),
              ],
              Text(t('Profile_${q.$1}'), style: h1),
              gap(16),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [
                  for (final o in q.$3)
                    Material(
                      color: picked.contains(o) ? const Color(0xFF24191A) : const Color(0xFF22222A),
                      shape: StadiumBorder(side: BorderSide(color: picked.contains(o) ? C.accent : const Color(0xFF34343E))),
                      child: InkWell(
                        customBorder: const StadiumBorder(),
                        onTap: () => toggle(q, o),
                        child: Container(
                          constraints: const BoxConstraints(minHeight: 48),
                          padding: const EdgeInsets.symmetric(horizontal: 18),
                          child: Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              Text(
                                t('Profile_${q.$1}_$o'),
                                style: TextStyle(
                                  fontSize: 16,
                                  fontWeight: FontWeight.w700,
                                  color: picked.contains(o) ? C.accentText : C.text,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    ),
                ],
              ),
            ],
      foot: overview
          ? null
          : Row(
              children: [
                if (!single) ...[
                  Expanded(
                    child: OutlinedButton(onPressed: busy ? null : next, child: Text(t('Profile_Skip'))),
                  ),
                  const SizedBox(width: 10),
                ],
                Expanded(
                  child: FilledButton(
                    onPressed: busy || picked.isEmpty ? null : next,
                    child: Text(last ? t('Profile_Done') : t('Facts_Next')),
                  ),
                ),
              ],
            ),
    );
  }
}
