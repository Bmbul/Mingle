import 'package:flutter/material.dart';

import 'api.dart';
import 'room.dart';
import 'screens/home.dart';
import 'screens/room_screen.dart';
import 'screens/sign_in.dart';
import 'strings.dart';
import 'ui.dart';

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

  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'Mingle',
        theme: mingleTheme(),
        debugShowCheckedModeBanner: false,
        home: ListenableBuilder(
          listenable: room,
          builder: (context, _) => !widget.api.signedIn
              ? SignInScreen(api: widget.api, onSignedIn: () => setState(() {}))
              : room.view != null
                  ? RoomScreen(room: room)
                  : HomeScreen(room: room, onSignedOut: () => setState(() {}), onLang: () => setState(() {})),
        ),
      );
}
