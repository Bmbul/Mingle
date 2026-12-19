import 'package:flutter/material.dart';
import 'package:flutter_svg/flutter_svg.dart';

import '../api.dart';
import '../strings.dart';
import '../ui.dart';

/// Signing in or making an account, as the website's profile page when signed out: a welcome, then the email form,
/// which switches between signing in and a new account. In the profile tab it is the page itself; elsewhere it opens
/// over the screen when something needs an account (playing online) and closes once signed in.
// shortcut: no Google sign-in and no "forgot password" in the app yet; both work on the website.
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
  bool byEmail = false, signUp = false, busy = false;
  String? error;

  Future<void> submit() async {
    setState(() {
      busy = true;
      error = null;
    });
    try {
      signUp
          ? await widget.api.register(email.text.trim(), username.text.trim(), password.text)
          : await widget.api.signIn(login.text.trim(), password.text);
      if (!mounted) return;
      if (widget.over) Navigator.of(context).pop();
      widget.onSignedIn();
    } on ApiError catch (e) {
      if (mounted) setState(() => error = Strings.find('Account_Error_${e.code}') ?? t('Account_Error_failed'));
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
          onSubmitted: last ? (_) => submit() : null,
          decoration: InputDecoration(labelText: label, helperText: hint, helperMaxLines: 2),
        ),
      );

  @override
  Widget build(BuildContext context) {
    final back = widget.over || byEmail
        ? IconButton(
            tooltip: t('Common_Back'),
            icon: const Icon(Icons.arrow_back),
            onPressed: () => byEmail
                ? setState(() {
                    byEmail = false;
                    error = null;
                  })
                : Navigator.of(context).pop(),
          )
        : null;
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
                    Center(child: SvgPicture.string(_meet, width: 220, height: 160)),
                  ],
                ),
              ),
              gap(16),
              OutlinedButton.icon(
                icon: const Icon(Icons.mail_outline),
                label: Text(t('Account_ByEmail')),
                onPressed: () => setState(() => byEmail = true),
              ),
            ],
    );
  }
}
