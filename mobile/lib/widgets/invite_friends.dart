import 'package:flutter/material.dart';

import '../api.dart';
import '../profile.dart';
import '../strings.dart';
import '../ui.dart';
import 'face.dart';

/// "Invite friends" in the lobby, as on the website: the friends open in a row you scroll sideways; one tap invites.
class InviteFriends extends StatefulWidget {
  const InviteFriends({super.key, required this.profile, required this.code, required this.inRoom});
  final Profile profile;
  final String code;

  /// Account ids already in the room: they show as invited.
  final Set<String> inRoom;

  @override
  State<InviteFriends> createState() => _InviteFriendsState();
}

class _InviteFriendsState extends State<InviteFriends> {
  List<Map<String, dynamic>>? friends;
  final invited = <String>{};
  String? note;

  Api get api => widget.profile.api;

  Future<void> _toggle() async {
    if (friends != null) return setState(() => friends = null);
    try {
      final j = await api.get('/api/friends/invite') as List;
      if (mounted) setState(() => friends = j.cast<Map<String, dynamic>>());
    } on ApiError {
      if (mounted) setState(() => note = t('Account_Error_failed'));
    }
  }

  Future<void> _invite(String id) async {
    try {
      final (status, _) = await api.send('POST', '/api/friends/invites', {
        'roomCode': widget.code,
        'friendIds': [id],
      });
      if (status != 200) throw ApiError('failed');
      setState(() {
        invited.add(id);
        note = null;
      });
    } on ApiError {
      setState(() => note = t('Account_Error_failed'));
    }
  }

  @override
  Widget build(BuildContext context) {
    final list = friends;
    return Column(
      children: [
        TextButton.icon(onPressed: _toggle, icon: const Icon(Icons.group_add_outlined), label: Text(t('Friends_InviteButton'))),
        if (list != null && list.isEmpty) Text(t('Friends_NoneToInvite'), style: mutedStyle, textAlign: TextAlign.center),
        if (list != null && list.isNotEmpty)
          SizedBox(
            height: 86,
            child: ListView(
              scrollDirection: Axis.horizontal,
              children: [
                for (final f in list)
                  Builder(
                    builder: (context) {
                      final id = f['id'] as String;
                      final sent = invited.contains(id) || widget.inRoom.contains(id);
                      return InkWell(
                        onTap: sent ? null : () => _invite(id),
                        child: SizedBox(
                          width: 68,
                          child: Column(
                            children: [
                              Face(
                                name: f['name'] as String,
                                look: f['look'] as Map<String, dynamic>?,
                                size: 54,
                                color: nameColor(f['username'] as String),
                                text: sent ? '✓' : null,
                              ),
                              gap(5),
                              Text(
                                f['name'] as String,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
                              ),
                            ],
                          ),
                        ),
                      );
                    },
                  ),
              ],
            ),
          ),
        if (note != null) Text(note!, style: mutedStyle),
      ],
    );
  }
}
