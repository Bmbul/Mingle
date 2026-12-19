import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_svg/flutter_svg.dart';
import 'package:flutter_web_auth_2/flutter_web_auth_2.dart';

import '../api.dart';
import '../strings.dart';
import '../ui.dart';

/// Signing in or making an account, as the website's profile page when signed out: a welcome with Google, Apple (on
/// iPhones) and email; the email form switches between signing in and a new account. The first time with Google or
/// Apple asks for a username, or for the password of the account the email already has. In the profile tab it is the
/// page itself; elsewhere it opens over the screen when something needs an account (playing online).
// shortcut: no "forgot password" in the app yet; it works on the website.
class SignInScreen extends StatefulWidget {
  const SignInScreen({super.key, required this.api, required this.onSignedIn, this.over = false});
  final Api api;
  final VoidCallback onSignedIn;

  /// Opened over another screen, with a way back.
  final bool over;

  @override
  State<SignInScreen> createState() => _SignInScreenState();
}

class _SignInScreenState extends State<SignInScreen> {
  final login = TextEditingController(), email = TextEditingController(), username = TextEditingController();
  final password = TextEditingController();
  bool byEmail = false, signUp = false, busy = false, google = false;
  String? error;

  /// After Google or Apple, the first time: the server's ticket, email, suggested username and whether the email has an
  /// account; and which of the two it was.
  Map<String, dynamic>? outside;
  String by = 'google';

  @override
  void initState() {
    super.initState();
    widget.api.googleOn().then((on) => mounted ? setState(() => google = on) : null);
  }

  void done() {
    if (!mounted) return;
    if (widget.over) Navigator.of(context).pop();
    widget.onSignedIn();
  }

  void fail(String code) => setState(() => error = Strings.find('Account_Error_$code') ?? t('Account_Error_failed'));

  /// Google's page opens in the phone's own sign-in window and comes back to mingle://signin with a ticket.
  Future<void> withGoogle() async {
    setState(() {
      busy = true;
      error = null;
      by = 'google';
    });
    try {
      final q = Uri.parse(
        await FlutterWebAuth2.authenticate(url: '$server/api/account/app/google', callbackUrlScheme: 'mingle'),
      ).queryParameters;
      if (q['ticket'] case final ticket?) {
        if (q['linked'] == '1') {
          await widget.api.finishOutside(ticket);
          return done();
        }
        username.text = q['username'] ?? '';
        setState(() => outside = {'ticket': ticket, 'email': q['email'] ?? '', 'hasAccount': q['has'] == '1'});
      } else {
        fail('google');
      }
    } on PlatformException {
      // they closed Google's window
    } on ApiError catch (e) {
      if (mounted) fail(e.code);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> withApple() async {
    setState(() {
      busy = true;
      error = null;
      by = 'apple';
    });
    try {
      // Apple's own sheet, from ios/Runner/AppDelegate.swift.
      final apple = (await const MethodChannel('mingle/apple').invokeMapMethod<String, dynamic>('signIn'))!;
      final next = await widget.api.apple(apple['identityToken'] as String, apple['givenName'] as String?);
      if (next == null) return done();
      username.text = next['username'] as String? ?? '';
      setState(() => outside = next);
    } on PlatformException catch (e) {
      if (mounted && e.code != 'canceled') fail('apple');
    } on ApiError catch (e) {
      if (mounted) fail(e.code);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> finish() async {
    final o = outside!;
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await widget.api.finishOutside(
        o['ticket'] as String,
        username: o['hasAccount'] == true ? null : username.text.trim(),
        password: o['hasAccount'] == true ? password.text : null,
      );
      done();
    } on ApiError catch (e) {
      if (mounted) fail(e.code);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> submit() async {
    setState(() {
      busy = true;
      error = null;
    });
    try {
      signUp
          ? await widget.api.register(email.text.trim(), username.text.trim(), password.text)
          : await widget.api.signIn(login.text.trim(), password.text);
      done();
    } on ApiError catch (e) {
      if (mounted) fail(e.code);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  // The logo's two people meeting: what an account is for.
  static const _meet =
      '''<svg viewBox="0 -8 160 120"><mask id="m" maskUnits="userSpaceOnUse" x="0" y="0" width="160" height="130"><path d="M80 130V74a28 28 0 0 1 56 0v56" stroke="#FFF" stroke-width="27" fill="none"/></mask>
<circle cx="52" cy="10" r="17.5" fill="#FF7A59"/><path d="M24 130V74a28 28 0 0 1 56 0v56" stroke="#FF7A59" stroke-width="27" fill="none"/>
<circle cx="108" cy="10" r="17.5" fill="#FFD43B"/><path d="M80 130V74a28 28 0 0 1 56 0v56" stroke="#FFD43B" stroke-width="27" fill="none"/>
<path d="M24 130V74a28 28 0 0 1 56 0v56" stroke="#FFF3E8" stroke-width="27" fill="none" mask="url(#m)"/></svg>''';

  Widget field(TextEditingController c, String label, {bool secret = false, TextInputType? type, String? hint, bool last = false}) =>
      Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: TextField(
          controller: c,
          obscureText: secret,
          autocorrect: false,
          keyboardType: type,
          textInputAction: last ? TextInputAction.done : TextInputAction.next,
          onSubmitted: last ? (_) => outside == null ? submit() : finish() : null,
          decoration: InputDecoration(labelText: label, helperText: hint, helperMaxLines: 2),
        ),
      );

  @override
  Widget build(BuildContext context) {
    final back = widget.over || byEmail || outside != null
        ? IconButton(
            tooltip: t('Common_Back'),
            icon: const Icon(Icons.arrow_back),
            onPressed: () => byEmail || outside != null
                ? setState(() {
                    byEmail = false;
                    outside = null;
                    error = null;
                  })
                : Navigator.of(context).pop(),
          )
        : null;
    final o = outside;
    if (o != null) return _finishing(back, o);
    return Screen(
      top: Row(
        children: [
          ?back,
          Expanded(child: Text(byEmail ? (signUp ? t('Account_Create') : t('Account_SignIn')) : t('Account_Title'), style: h1)),
        ],
      ),
      body: byEmail
          ? [
              if (signUp) ...[
                field(email, t('Account_Email'), type: TextInputType.emailAddress),
                field(username, t('Account_Username'), hint: t('Account_UsernameHint')),
              ] else
                field(login, t('Account_Login'), type: TextInputType.emailAddress),
              field(password, t('Account_Password'), secret: true, hint: signUp ? t('Account_PasswordHint') : null, last: true),
              if (error != null) Text(error!, style: const TextStyle(color: C.danger)),
              gap(12),
              FilledButton(onPressed: busy ? null : submit, child: Text(signUp ? t('Account_Create') : t('Account_SignIn'))),
              gap(8),
              TextButton(
                onPressed: () => setState(() {
                  signUp = !signUp;
                  error = null;
                }),
                child: Text(signUp ? t('Account_HaveOne') : t('Account_NoneYet')),
              ),
            ]
          : [
              Container(
                padding: const EdgeInsets.fromLTRB(22, 24, 22, 0),
                decoration: BoxDecoration(color: const Color(0xFFA98BFA), borderRadius: BorderRadius.circular(28)),
                clipBehavior: Clip.antiAlias,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      t('Account_Welcome'),
                      style: const TextStyle(color: Color(0xFF14110F), fontSize: 29, fontWeight: FontWeight.w800, height: 1.15),
                    ),
                    gap(8),
                    Text(
                      t('Account_WelcomeSub'),
                      style: const TextStyle(color: Color(0xFF14110F), fontSize: 15, fontWeight: FontWeight.w600),
                    ),
                    gap(16),
                    // Smaller on a short (sideways) screen, so the buttons below still show.
                    Center(child: SvgPicture.string(_meet, height: MediaQuery.sizeOf(context).height < 500 ? 70 : 160)),
                  ],
                ),
              ),
              gap(16),
              if (google) ...[
                // Google's own look, as on the website.
                OutlinedButton.icon(
                  style: OutlinedButton.styleFrom(
                    backgroundColor: Colors.white,
                    foregroundColor: const Color(0xFF1F1F1F),
                    side: const BorderSide(color: Color(0xFF747775)),
                  ),
                  icon: SvgPicture.string(_googleLogo, width: 18, height: 18),
                  label: Text(t('Google_Continue')),
                  onPressed: busy ? null : withGoogle,
                ),
                gap(10),
              ],
              if (Platform.isIOS) ...[
                // Apple's own black button, as its rules ask.
                FilledButton.icon(
                  style: FilledButton.styleFrom(backgroundColor: Colors.black, foregroundColor: Colors.white),
                  icon: const Icon(Icons.apple, size: 22),
                  label: Text(t('Apple_Continue')),
                  onPressed: busy ? null : withApple,
                ),
                gap(10),
              ],
              if (error != null) ...[Text(error!, style: const TextStyle(color: C.danger)), gap(10)],
              OutlinedButton.icon(
                icon: const Icon(Icons.mail_outline),
                label: Text(t('Account_ByEmail')),
                onPressed: () => setState(() => byEmail = true),
              ),
            ],
    );
  }

  /// The first time with Google or Apple: a username for the new account, or the password of the one the email has.
  Widget _finishing(Widget? back, Map<String, dynamic> o) {
    final has = o['hasAccount'] == true;
    return Screen(
      top: Row(
        children: [
          ?back,
          Expanded(child: Text(has ? t('Google_LinkTitle') : t('Google_NewTitle'), style: h1)),
        ],
      ),
      body: [
        Text(o['email'] as String? ?? '', style: mutedStyle),
        gap(12),
        if (has) ...[
          Text(by == 'apple' ? t('Apple_LinkText') : t('Google_LinkText')),
          gap(12),
          field(password, t('Account_Password'), secret: true, last: true),
        ] else
          field(username, t('Account_Username'), hint: t('Account_UsernameHint'), last: true),
        if (error != null) Text(error!, style: const TextStyle(color: C.danger)),
        gap(12),
        FilledButton(onPressed: busy ? null : finish, child: Text(has ? t('Account_SignIn') : t('Account_Create'))),
      ],
    );
  }

  static const _googleLogo =
      '<svg viewBox="0 0 48 48"><path fill="#EA4335" d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z"/><path fill="#4285F4" d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z"/><path fill="#FBBC05" d="M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z"/><path fill="#34A853" d="M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z"/></svg>';
}
