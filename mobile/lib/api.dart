import 'dart:convert';

import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:http/http.dart' as http;

/// The Mingle server. `--dart-define=MINGLE_SERVER=http://localhost:8080` for a local one.
const server = String.fromEnvironment('MINGLE_SERVER', defaultValue: 'https://playmingle.app');

/// A refusal with a code from the server ("wrong-login"), or "offline" when it could not be reached.
class ApiError implements Exception {
  ApiError(this.code);
  final String code;
}

/// Sign-in with tokens: an access token for an hour and a refresh token, kept on the phone, for 180 days.
class Api {
  static const _store = FlutterSecureStorage();
  String? _access;
  String? _refresh;
  DateTime _accessEnds = DateTime(0);

  bool get signedIn => _refresh != null;

  /// Signs back in with the kept refresh token; false when there is none or it no longer works.
  Future<bool> restore() async {
    _refresh = await _store.read(key: 'refresh');
    return _refresh != null && await _renew();
  }

  Future<void> signIn(String login, String password) async {
    final r = await _post('/api/account/token', {'login': login, 'password': password});
    if (r.statusCode == 400) throw ApiError((jsonDecode(r.body) as Map)['error'] as String? ?? 'failed');
    if (r.statusCode == 429) throw ApiError('too-many');
    if (r.statusCode != 200) throw ApiError('failed');
    await _keep(r.body);
  }

  /// A new account, as the website's sign-up; then signed in with its email and password.
  Future<void> register(String email, String username, String password) async {
    final r = await _post('/api/account/register', {'email': email, 'username': username, 'password': password});
    if (r.statusCode == 400) throw ApiError((jsonDecode(r.body) as Map)['error'] as String? ?? 'failed');
    if (r.statusCode == 429) throw ApiError('too-many');
    if (r.statusCode != 200) throw ApiError('failed');
    await signIn(email, password);
  }

  Future<void> signOut() async {
    _access = _refresh = null;
    await _store.delete(key: 'refresh');
  }

  /// A fresh access token, renewed when it is about to end.
  Future<String> token() async {
    if (DateTime.now().isAfter(_accessEnds) && !await _renew()) throw ApiError('signed-out');
    return _access!;
  }

  /// GET that must succeed: the JSON, or [ApiError].
  Future<dynamic> get(String path) async {
    final (status, json) = await send('GET', path);
    if (status != 200 && status != 204) throw ApiError('failed');
    return json;
  }

  /// Any call as the signed-in player: the status and the JSON body (null when empty), for the caller to judge.
  Future<(int, dynamic)> send(String method, String path, [Object? body]) async {
    final http.Response r;
    try {
      final request = http.Request(method, Uri.parse('$server$path'))..headers['Authorization'] = 'Bearer ${await token()}';
      if (body != null) {
        request.headers['Content-Type'] = 'application/json';
        request.body = jsonEncode(body);
      }
      r = await http.Response.fromStream(await request.send());
    } on ApiError {
      rethrow;
    } catch (_) {
      throw ApiError('offline');
    }
    return (r.statusCode, r.bodyBytes.isEmpty ? null : jsonDecode(utf8.decode(r.bodyBytes)));
  }

  Future<http.Response> _post(String path, Object body) async {
    try {
      return await http.post(Uri.parse('$server$path'), headers: {'Content-Type': 'application/json'}, body: jsonEncode(body));
    } catch (_) {
      throw ApiError('offline');
    }
  }

  Future<bool> _renew() async {
    final http.Response r;
    try {
      r = await _post('/api/account/refresh', {'refreshToken': _refresh});
    } on ApiError {
      return _access != null; // offline: keep what we have and try again later
    }
    if (r.statusCode != 200) {
      await signOut();
      return false;
    }
    await _keep(r.body);
    return true;
  }

  Future<void> _keep(String body) async {
    final j = jsonDecode(body) as Map<String, dynamic>;
    _access = j['accessToken'] as String;
    _refresh = j['refreshToken'] as String;
    _accessEnds = DateTime.now().add(Duration(seconds: (j['expiresIn'] as int) - 60));
    await _store.write(key: 'refresh', value: _refresh);
  }
}
