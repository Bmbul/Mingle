import 'package:flutter/foundation.dart';

import 'api.dart';

/// Who is signed in and what the home screen shows about them: the account, XP, friends and coins, with the
/// server's settings (which parts are switched on, and how much XP each level takes).
class Profile extends ChangeNotifier {
  Profile(this.api);
  final Api api;

  Map<String, dynamic>? me, config, overview;
  int? coins;

  /// Cards this account has played, for the profile's numbers.
  int? cards;

  /// The decks on the player's list: their own (owner null) and those they took from other players; and the weekly
  /// prize decks they won. A deck that no longer opens is left out.
  List<(Map<String, dynamic>, String?)>? decks;
  List<Map<String, dynamic>> prizes = [];

  String get name => me?['name'] as String? ?? me?['username'] as String? ?? '';
  String get username => me?['username'] as String? ?? '';
  Map<String, dynamic>? get look => me?['look'] as Map<String, dynamic>?;
  int get xp => overview?['xp'] as int? ?? 0;
  Map<String, dynamic> get friends => overview?['friends'] as Map<String, dynamic>? ?? const {};

  /// A feature switched on in the admin panel; on until the settings arrive, like the website.
  bool on(String feature) => (config?['features'] as Map?)?[feature] != false;

  /// XP the level starts at (XpSettings.LevelStart on the server).
  int levelStart(int level) {
    final x = config?['xp'] as Map? ?? const {};
    final two = x['levelTwo'] as int? ?? 100, step = x['levelStep'] as int? ?? 50;
    return two * (level - 1) + step * (level - 1) * (level - 2) ~/ 2;
  }

  int get level {
    var level = 1;
    while (levelStart(level + 1) <= xp) {
      level++;
    }
    return level;
  }

  Future<void> load() async {
    final results = await Future.wait(
      [
        api.get('/api/account/me'),
        api.get('/api/config'),
        api.get('/api/account/overview'),
        api.get('/api/account/cards'),
      ].map((f) => f.then<dynamic>((v) => v, onError: (_) => null)),
    );
    me = results[0] as Map<String, dynamic>? ?? me;
    config = results[1] as Map<String, dynamic>? ?? config;
    overview = results[2] as Map<String, dynamic>? ?? overview;
    cards = (results[3] as List?)?.length ?? cards;
    notifyListeners();
    loadDecks();
    if (on('coins')) {
      try {
        final (status, shop) = await api.send('GET', '/api/shop');
        if (status == 200) setShop(shop as Map<String, dynamic>);
      } on ApiError {
        // offline: the coins show next time
      }
    }
  }

  Future<void> loadDecks() async {
    Future<Map<String, dynamic>?> deck(String id) =>
        api.get('/api/decks/$id').then<Map<String, dynamic>?>((d) => d as Map<String, dynamic>?, onError: (_) => null);
    try {
      final owned = ((await api.get('/api/account/decks')) as List).cast<String>();
      final got = ((await api.get('/api/shared/got')) as List).cast<Map<String, dynamic>>();
      final all = await Future.wait([
        for (final id in owned) deck(id).then((d) => d == null ? null : (d, null as String?)),
        for (final g in got) deck(g['id'] as String).then((d) => d == null ? null : (d, g['owner'] as String?)),
      ]);
      decks = all.nonNulls.toList();
      if (on('prize')) {
        final won = ((await api.get('/api/prize/won')) as List).cast<String>().toSet();
        prizes = won.isEmpty
            ? []
            : ((await api.get('/api/decks')) as List).cast<Map<String, dynamic>>().where((d) => won.contains(d['id'])).toList();
      }
      notifyListeners();
    } on Object {
      // offline: the decks show next time
    }
  }

  /// Signed out: nothing of the old account stays on screen.
  void clear() {
    me = overview = null;
    coins = cards = null;
    decks = null;
    prizes = [];
    notifyListeners();
  }

  /// After the shop answered: the coins and the look as they are now.
  void setShop(Map<String, dynamic> shop) {
    coins = shop['coins'] as int?;
    if (me != null) me!['look'] = shop['look'];
    notifyListeners();
  }

  void setLook(Map<String, dynamic> look) {
    if (me != null) me!['look'] = look;
    notifyListeners();
  }
}
