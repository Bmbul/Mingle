import 'dart:convert';

import 'package:flutter/services.dart';

/// The website's texts (from its .resx files, see tool/strings.py), in the player's language.
class Strings {
  static Map<String, Map<String, String>> _all = {};
  static String lang = 'hy';

  /// The server's number for a language: En, Hy, Ru.
  static int get langIndex => const ['en', 'hy', 'ru'].indexOf(lang);

  static Future<void> load() async {
    final json = jsonDecode(await rootBundle.loadString('assets/strings.json')) as Map<String, dynamic>;
    _all = json.map((l, v) => MapEntry(l, (v as Map<String, dynamic>).cast<String, String>()));
  }

  static String? find(String key) => _all[lang]?[key] ?? _all['en']?[key];
}

/// A text with {0}, {1}… filled in.
String t(String key, [List<Object?> args = const []]) {
  var s = Strings.find(key) ?? key;
  for (var i = 0; i < args.length; i++) {
    s = s.replaceAll('{$i}', '${args[i]}');
  }
  return s;
}

/// A text that changes with a count: key_One, key_Few, key_Many, key_Other.
String tp(String key, int n) {
  final category = switch (Strings.lang) {
    'ru' => n % 10 == 1 && n % 100 != 11
        ? 'One'
        : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14)
            ? 'Few'
            : 'Many',
    'hy' => n <= 1 ? 'One' : 'Other',
    _ => n == 1 ? 'One' : 'Other',
  };
  for (final suffix in [category, 'Other', 'Many']) {
    if (Strings.find('${key}_$suffix') != null) return t('${key}_$suffix', [n]);
  }
  return '$key: $n';
}
