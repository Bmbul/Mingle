import 'dart:async';

import 'package:flutter/material.dart';

import 'api.dart';
import 'profile.dart';
import 'room.dart';
import 'screens/home.dart';
import 'screens/profile_screen.dart';
import 'screens/room_screen.dart';
import 'screens/sign_in.dart';
import 'strings.dart';
import 'ui.dart';
import 'widgets/face.dart';
import 'widgets/tabs.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await Strings.load();
  final phone = WidgetsBinding.instance.platformDispatcher.locale.languageCode;
  Strings.lang = const ['en', 'ru'].contains(phone) ? phone : 'hy';
  final api = Api();
  await api.restore();
  runApp(MingleApp(api: api));
}

class MingleApp extends StatefulWidget {
  const MingleApp({super.key, required this.api});
  final Api api;

  @override
  State<MingleApp> createState() => _MingleAppState();
}

class _MingleAppState extends State<MingleApp> {
  late final room = Room(widget.api);
  late final profile = Profile(widget.api);

  /// Friends' invitations to their rooms, checked every 15 seconds like the website (no push notifications yet).
  List<Map<String, dynamic>> invites = [];
  Timer? poll;

  /// The open half: 0 the games, 1 the profile.
  int tab = 0;

  void _signedIn() {
    setState(() {});
    profile.load();
    Art.load(widget.api);
    _checkInvites();
  }

  @override
  void initState() {
    super.initState();
    if (widget.api.signedIn) _signedIn();
    poll = Timer.periodic(const Duration(seconds: 15), (_) => _checkInvites());
    _checkInvites();
  }

  @override
  void dispose() {
    poll?.cancel();
    super.dispose();
  }

  Future<void> _checkInvites() async {
    if (!widget.api.signedIn) return;
    try {
      final j = await widget.api.get('/api/friends/invites') as List;
      if (mounted) setState(() => invites = j.cast<Map<String, dynamic>>());
    } on ApiError {
      // offline: try again next time
    }
  }

  /// The newest invitation, not for the room you are already in.
  Map<String, dynamic>? get _shown => invites.where((i) => i['roomCode'] != room.view?['code']).firstOrNull;

  Future<void> _dismiss(Map<String, dynamic> invite) async {
    setState(() => invites.remove(invite));
    try {
      await widget.api.send('DELETE', '/api/friends/invites/${invite['id']}');
    } on ApiError {
      // it runs out on its own
    }
  }

  Future<void> _accept(Map<String, dynamic> invite) async {
    await _dismiss(invite);
    if (room.view != null) await room.leave();
    await room.join(invite['roomCode'] as String, profile.name);
  }

  Widget _banner(BuildContext context, Map<String, dynamic> invite) => Positioned(
    left: 8,
    right: 8,
    top: MediaQuery.of(context).padding.top + 8,
    child: Material(
      color: C.surface,
      elevation: 8,
      borderRadius: BorderRadius.circular(18),
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 8, 8, 8),
        child: Row(
          children: [
            Expanded(
              child: Text(t('Friends_Invites', [invite['from']]), style: const TextStyle(fontWeight: FontWeight.w600)),
            ),
            // No tooltip: this sits above the screens, where tooltips have no layer to open in.
            Semantics(
              label: t('Friends_Dismiss'),
              button: true,
              child: IconButton(
                icon: const Icon(Icons.close, size: 18, color: C.muted),
                onPressed: () => _dismiss(invite),
              ),
            ),
            FilledButton(style: inRow, onPressed: () => _accept(invite), child: Text(t('Friends_Join'))),
          ],
        ),
      ),
    ),
  );

  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'Mingle',
    theme: mingleTheme(),
    debugShowCheckedModeBanner: false,
    builder: (context, child) => ListenableBuilder(
      listenable: room,
      builder: (context, _) => Stack(children: [child!, if (widget.api.signedIn && _shown != null) _banner(context, _shown!)]),
    ),
    home: ListenableBuilder(
      listenable: room,
      builder: (context, _) => room.view != null
          ? RoomScreen(room: room, profile: profile)
          : Builder(
              builder: (context) {
                // Turned sideways, the two tabs stand in a column on the left; upright they are along the bottom.
                final side = MediaQuery.orientationOf(context) == Orientation.landscape;
                final tabs = TabBarBottom(
                  index: tab,
                  side: side,
                  onTap: (i) {
                    setState(() => tab = i);
                    profile.load(); // a game may have given XP and coins
                  },
                );
                final pages = IndexedStack(
                  index: tab,
                  children: [
                    HomeScreen(room: room, profile: profile, onLang: () => setState(() {}), onSignedIn: _signedIn),
                    widget.api.signedIn
                        ? ProfileScreen(profile: profile, room: room, onSignedOut: () => setState(profile.clear))
                        : SignInScreen(api: widget.api, onSignedIn: _signedIn),
                  ],
                );
                return side
                    ? Scaffold(
                        body: Row(
                          children: [
                            tabs,
                            // The column already keeps clear of the notch; the pages need not again.
                            Expanded(
                              child: MediaQuery.removePadding(context: context, removeLeft: true, child: pages),
                            ),
                          ],
                        ),
                      )
                    : Scaffold(body: pages, bottomNavigationBar: tabs);
              },
            ),
    ),
  );
}
