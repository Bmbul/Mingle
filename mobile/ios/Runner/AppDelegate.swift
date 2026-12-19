import AuthenticationServices
import Flutter
import UIKit

@main
@objc class AppDelegate: FlutterAppDelegate {
  override func application(
    _ application: UIApplication,
    didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]?
  ) -> Bool {
    GeneratedPluginRegistrant.register(with: self)
    if let registrar = registrar(forPlugin: "MingleApple") {
      let apple = AppleSignIn()
      FlutterMethodChannel(name: "mingle/apple", binaryMessenger: registrar.messenger()).setMethodCallHandler { call, result in
        call.method == "signIn" ? apple.start(result) : result(FlutterMethodNotImplemented)
      }
      self.apple = apple
    }
    return super.application(application, didFinishLaunchingWithOptions: launchOptions)
  }

  private var apple: AppleSignIn?
}

/// Apple's own sign-in sheet; answers the app with Apple's identity token and, the first time, the first name.
/// "canceled" when the person closed it.
final class AppleSignIn: NSObject, ASAuthorizationControllerDelegate, ASAuthorizationControllerPresentationContextProviding {
  private var pending: FlutterResult?

  func start(_ result: @escaping FlutterResult) {
    pending = result
    let request = ASAuthorizationAppleIDProvider().createRequest()
    request.requestedScopes = [.email, .fullName]
    let controller = ASAuthorizationController(authorizationRequests: [request])
    controller.delegate = self
    controller.presentationContextProvider = self
    controller.performRequests()
  }

  func authorizationController(controller: ASAuthorizationController, didCompleteWithAuthorization authorization: ASAuthorization) {
    guard let credential = authorization.credential as? ASAuthorizationAppleIDCredential,
          let data = credential.identityToken, let token = String(data: data, encoding: .utf8) else {
      return finish(FlutterError(code: "failed", message: nil, details: nil))
    }
    finish(["identityToken": token, "givenName": credential.fullName?.givenName as Any])
  }

  func authorizationController(controller: ASAuthorizationController, didCompleteWithError error: Error) {
    let canceled = (error as? ASAuthorizationError)?.code == .canceled
    finish(FlutterError(code: canceled ? "canceled" : "failed", message: error.localizedDescription, details: nil))
  }

  func presentationAnchor(for controller: ASAuthorizationController) -> ASPresentationAnchor {
    UIApplication.shared.connectedScenes.compactMap { $0 as? UIWindowScene }.flatMap(\.windows).first { $0.isKeyWindow } ?? ASPresentationAnchor()
  }

  private func finish(_ value: Any?) {
    pending?(value)
    pending = nil
  }
}
