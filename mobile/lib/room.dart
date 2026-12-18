import 'package:flutter/foundation.dart';
import 'package:signalr_netcore/errors.dart';
import 'package:signalr_netcore/signalr_client.dart';

import 'api.dart';
import 'strings.dart';

/// The live connection to the game hub and the room as this player sees it. The server sends a whole new
/// view after every change, so the screens only draw [view] and call the hub.
class Room extends ChangeNotifier {
  Room(this.api);

  final Api api;
  HubConnection? _hub;

  /// The room view (RoomView on the server), as JSON; null when not in a room.
  Map<String, dynamic>? view;
  bool reconnecting = false;

  /// The server's last refusal, shown once.
  String? error;

  Future<void> _connect() async {
    if (_hub?.state == HubConnectionState.Connected) return;
    final hub = _hub = HubConnectionBuilder()
        .withUrl('$server/hubs/game', options: HttpConnectionOptions(accessTokenFactory: api.token))
        .withAutomaticReconnect()
        .build();
    hub.on('RoomUpdated', (args) {
      view = args![0] as Map<String, dynamic>;
      notifyListeners();
    });
    hub.on('RemovedFromRoom', (_) {
      view = null;
      notifyListeners();
    });
    hub.onreconnecting(({error}) {
      reconnecting = true;
      notifyListeners();
    });
    hub.onreconnected(({connectionId}) async {
      reconnecting = false;
      notifyListeners();
      // A new connection is a new caller: take this account's seat back.
      if (view?['code'] case final String code) await _hub!.invoke('RejoinAccount', args: [code]);
    });
    await hub.start();
  }

  /// Calls the hub; a refusal ends up in [error] and returns null.
  Future<Object?> call(String method, [List<Object> args = const []]) async {
    try {
      await _connect();
      return await _hub!.invoke(method, args: args);
    } catch (e) {
      final text = e is GeneralError ? e.message ?? '' : '$e';
      final hub = text.indexOf('HubException: ');
      error = hub >= 0 ? text.substring(hub + 14) : t('Online_ConnectFailed');
      notifyListeners();
      return null;
    }
  }

  /// The server needs every game setting: one left out counts as zero, not as the default.
  Future<void> create(String name, List<String> deckIds, {bool couple = false}) async {
    final config = await api.get('/api/config') as Map<String, dynamic>;
    final game = {
      'kindIds': const ['open', 'finish', 'wyr', 'likely', 'rate', 'cringe'],
      'minDepth': 1,
      'maxDepth': 3,
      'answerMode': 0, // written: everyone answers in secret
      'turnStyle': 0, // everyone answers every card
      'cardCount': (config['questionsCards'] as Map<String, dynamic>)['default'] as int,
      'order': 0, // light cards first, deeper later
    };
    await call('CreateRoom', [
      name,
      Strings.langIndex,
      {'game': game, 'deckIds': deckIds, 'couple': couple},
    ]);
  }

  Future<void> join(String code, String name) => call('JoinRoom', [code.trim().toUpperCase(), name, Strings.langIndex]);

  Future<void> leave() async {
    await call('Leave');
    view = null;
    notifyListeners();
  }

  void clearError() => error = null;
}
