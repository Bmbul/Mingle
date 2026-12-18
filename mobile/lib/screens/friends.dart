import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_svg/flutter_svg.dart';

import '../api.dart';
import '../profile.dart';
import '../strings.dart';
import '../ui.dart';
import '../widgets/face.dart';

/// Friends, as on the website: add by exact username or by my QR code, answer requests, and the friends as faces.
class FriendsScreen extends StatefulWidget {
  const FriendsScreen({super.key, required this.profile});
  final Profile profile;

  @override
  State<FriendsScreen> createState() => _FriendsScreenState();
}

class _FriendsScreenState extends State<FriendsScreen> {
  final username = TextEditingController();
  Map<String, dynamic>? lists;
  Map<String, dynamic>? link;
  bool busy = false, editing = false, failed = false;
  String? message, confirmRemove;

  Api get api => widget.profile.api;

  @override
  void initState() {
    super.initState();
    _reload();
  }

  Future<void> _reload() async {
    try {
      final j = await api.get('/api/friends') as Map<String, dynamic>;
      if (mounted) setState(() => lists = j);
    } on ApiError {
      if (mounted) setState(() => lists ??= {'friends': [], 'incoming': [], 'outgoing': []});
    }
  }

  void _say(String text, {required bool bad}) {
    message = text;
    failed = bad;
  }

  Future<void> _add() async {
    final name = username.text.trim();
    if (name.isEmpty) return;
    setState(() => busy = true);
    String result;
    try {
      final (status, j) = await api.send('POST', '/api/friends/requests', {'username': name});
      result = status == 429 ? 'too-many' : (j is Map ? j['result'] as String? : null) ?? 'failed';
    } on ApiError catch (e) {
      result = e.code == 'offline' ? 'offline' : 'failed';
    }
    final bad = !const ['sent', 'friends', 'already'].contains(result);
    _say(t('Friends_Result_$result'), bad: bad);
    if (!bad) username.clear();
    await _reload();
    if (mounted) setState(() => busy = false);
  }

  /// Accept, decline, take back or remove: then the lists again.
  Future<void> _run(String method, String path) async {
    setState(() {
      busy = true;
      message = confirmRemove = null;
    });
    try {
      final (status, _) = await api.send(method, path);
      if (status >= 300) _say(t('Account_Error_failed'), bad: true);
    } on ApiError {
      _say(t('Account_Error_failed'), bad: true);
    }
    await _reload();
    if (mounted) setState(() => busy = false);
  }

  Future<void> _toggleQr() async {
    if (link != null) return setState(() => link = null);
    try {
      final j = await api.get('/api/friends/link') as Map<String, dynamic>;
      if (mounted) setState(() => link = j);
    } on ApiError {
      if (mounted) setState(() => _say(t('Friends_Result_offline'), bad: true));
    }
  }

  List<Map<String, dynamic>> _list(String key) => (lists?[key] as List? ?? const []).cast<Map<String, dynamic>>();

  @override
  Widget build(BuildContext context) {
    final incoming = _list('incoming'), friends = _list('friends'), outgoing = _list('outgoing');
    return Screen(
      top: Row(
        children: [
          IconButton(tooltip: t('Common_Back'), icon: const Icon(Icons.arrow_back), onPressed: () => Navigator.of(context).pop()),
          Text(t('Friends_Title'), style: h1),
        ],
      ),
      body: lists == null
          ? [gap(60), Center(child: Text(t('Online_Connecting'), style: mutedStyle))]
          : [
              Row(
                children: [
                  Expanded(
                    child: TextField(
                      controller: username,
                      autocorrect: false,
                      maxLength: 24,
                      onSubmitted: (_) => _add(),
                      decoration: InputDecoration(hintText: t('Account_Username'), counterText: ''),
                    ),
                  ),
                  const SizedBox(width: 8),
                  IconButton.filledTonal(tooltip: t('Friends_Add'), onPressed: busy ? null : _add, icon: const Icon(Icons.add)),
                ],
              ),
              if (message != null) ...[gap(8), Text(message!, style: failed ? const TextStyle(color: C.danger) : mutedStyle)],
              Align(
                alignment: Alignment.centerLeft,
                child: TextButton.icon(onPressed: _toggleQr, icon: const Icon(Icons.qr_code_2), label: Text(t('Friends_MyQr'))),
              ),
              if (link != null)
                Panel(
                  child: Column(
                    children: [
                      Container(
                        color: Colors.white,
                        padding: const EdgeInsets.all(10),
                        child: SvgPicture.string(link!['qrSvg'] as String, width: 200, height: 200),
                      ),
                      gap(10),
                      Text(t('Friends_QrHint'), textAlign: TextAlign.center, style: const TextStyle(fontSize: 13)),
                      gap(10),
                      FilledButton(
                        onPressed: () async {
                          await Clipboard.setData(ClipboardData(text: link!['url'] as String));
                          if (context.mounted) showError(context, t('Lobby_Copied'));
                        },
                        child: Text(t('Friends_ShareLink')),
                      ),
                    ],
                  ),
                ),
              if (incoming.isNotEmpty) ...[gap(20), Text(t('Friends_Requests'), style: h2), gap(8), for (final f in incoming) _request(f)],
              if (friends.isNotEmpty || outgoing.isNotEmpty) ...[
                gap(20),
                Row(
                  children: [
                    Text(t('Friends_Yours'), style: h2),
                    const SizedBox(width: 6),
                    Text('${friends.length}', style: mutedStyle.copyWith(fontWeight: FontWeight.w700)),
                    const Spacer(),
                    TextButton(
                      onPressed: () => setState(() {
                        editing = !editing;
                        confirmRemove = null;
                      }),
                      child: Text((editing ? t('Profile_Done') : t('Decks_Edit'))),
                    ),
                  ],
                ),
                gap(8),
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 20),
                  decoration: BoxDecoration(
                    color: C.surface,
                    borderRadius: BorderRadius.circular(20),
                    border: Border.all(color: C.border),
                  ),
                  child: GridView.count(
                    crossAxisCount: 3,
                    shrinkWrap: true,
                    physics: const NeverScrollableScrollPhysics(),
                    mainAxisSpacing: 20,
                    crossAxisSpacing: 8,
                    childAspectRatio: .72,
                    children: [for (final f in friends) _face(f, asked: false), for (final f in outgoing) _face(f, asked: true)],
                  ),
                ),
              ],
            ],
    );
  }

  Widget _request(Map<String, dynamic> f) => Padding(
    padding: const EdgeInsets.only(bottom: 8),
    child: Panel(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
      child: Row(
        children: [
          Face(name: f['name'] as String, size: 40, color: nameColor(f['username'] as String)),
          const SizedBox(width: 10),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(f['name'] as String, style: const TextStyle(fontWeight: FontWeight.w700)),
                Text('@${f['username']}', style: mutedStyle.copyWith(fontSize: 13)),
              ],
            ),
          ),
          TextButton(
            style: inRow,
            onPressed: busy ? null : () => _run('DELETE', '/api/friends/${f['id']}'),
            child: Text(t('Friends_Decline')),
          ),
          FilledButton(
            style: inRow,
            onPressed: busy ? null : () => _run('POST', '/api/friends/${f['id']}/accept'),
            child: Text(t('Friends_Accept')),
          ),
        ],
      ),
    ),
  );

  /// A friend's face; with Edit on, a cross that asks first. A request not answered yet is faded.
  Widget _face(Map<String, dynamic> f, {required bool asked}) {
    final id = f['id'] as String, name = f['name'] as String;
    return Column(
      children: [
        Stack(
          clipBehavior: Clip.none,
          children: [
            Opacity(
              opacity: asked ? .5 : 1,
              child: Face(
                name: name,
                look: asked ? null : f['look'] as Map<String, dynamic>?,
                size: 76,
                color: asked ? C.border : nameColor(f['username'] as String),
              ),
            ),
            if (editing)
              Positioned(
                right: -10,
                top: -10,
                child: IconButton.filled(
                  visualDensity: VisualDensity.compact,
                  iconSize: 14,
                  style: IconButton.styleFrom(backgroundColor: C.border),
                  tooltip: (asked ? t('Friends_TakeBack') : t('Friends_Remove')),
                  onPressed: busy ? null : () => asked ? _run('DELETE', '/api/friends/$id') : setState(() => confirmRemove = id),
                  icon: const Icon(Icons.close, color: C.text),
                ),
              ),
          ],
        ),
        gap(6),
        Text(
          name,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700),
        ),
        if (asked) Text(t('Friends_Asked'), style: mutedStyle.copyWith(fontSize: 12)),
        if (editing && confirmRemove == id)
          TextButton(
            style: TextButton.styleFrom(foregroundColor: C.danger, visualDensity: VisualDensity.compact),
            onPressed: busy ? null : () => _run('DELETE', '/api/friends/$id'),
            child: Text(t('Friends_Remove')),
          ),
      ],
    );
  }
}
