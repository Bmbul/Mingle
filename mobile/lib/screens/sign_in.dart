import 'package:flutter/material.dart';

import '../api.dart';
import '../strings.dart';
import '../ui.dart';

class SignInScreen extends StatefulWidget {
  const SignInScreen({super.key, required this.api, required this.onSignedIn});
  final Api api;
  final VoidCallback onSignedIn;

  @override
  State<SignInScreen> createState() => _SignInScreenState();
}

class _SignInScreenState extends State<SignInScreen> {
  final login = TextEditingController();
  final password = TextEditingController();
  String? error;
  bool busy = false;

  Future<void> signIn() async {
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await widget.api.signIn(login.text.trim(), password.text);
      widget.onSignedIn();
    } on ApiError catch (e) {
      setState(() => error = t('Account_Error_${e.code}'));
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => Screen(
        body: [
          gap(40),
          const Text('Mingle', style: TextStyle(fontSize: 40, fontWeight: FontWeight.w900, color: C.accent)),
          gap(8),
          Text(t('Account_Welcome'), style: h1),
          gap(6),
          Text(t('Account_WelcomeSub'), style: mutedStyle),
          gap(28),
          TextField(
            controller: login,
            autocorrect: false,
            keyboardType: TextInputType.emailAddress,
            textInputAction: TextInputAction.next,
            decoration: InputDecoration(labelText: t('Account_Login')),
          ),
          gap(),
          TextField(
            controller: password,
            obscureText: true,
            onSubmitted: (_) => signIn(),
            decoration: InputDecoration(labelText: t('Account_Password')),
          ),
          if (error != null) ...[gap(), Text(error!, style: const TextStyle(color: C.danger))],
        ],
        foot: FilledButton(onPressed: busy ? null : signIn, child: Text(t('Account_SignIn'))),
      );
}
