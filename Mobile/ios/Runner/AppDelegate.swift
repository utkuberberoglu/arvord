import Flutter
import UIKit
import UserNotifications

@main
@objc class AppDelegate: FlutterAppDelegate, FlutterImplicitEngineDelegate {
  override func application(
    _ application: UIApplication,
    didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]?
  ) -> Bool {
    return super.application(application, didFinishLaunchingWithOptions: launchOptions)
  }

  func didInitializeImplicitFlutterEngine(_ engineBridge: FlutterImplicitEngineBridge) {
    GeneratedPluginRegistrant.register(with: engineBridge.pluginRegistry)
    if let registrar = engineBridge.pluginRegistry.registrar(forPlugin: "BpmPush") {
      BpmPush.register(with: registrar)
    }
    if let registrar = engineBridge.pluginRegistry.registrar(forPlugin: "BpmPhone") {
      BpmPhone.register(with: registrar)
    }
  }
}

/// The phone's own settings the app needs (the channel "bpm/phone", lib/phone.dart): this app's page in Settings, where
/// a permission the person refused is given back. (Android's "Nearby devices" has no iPhone counterpart.)
final class BpmPhone: NSObject, FlutterPlugin {
  static func register(with registrar: FlutterPluginRegistrar) {
    let channel = FlutterMethodChannel(name: "bpm/phone", binaryMessenger: registrar.messenger())
    registrar.addMethodCallDelegate(BpmPhone(), channel: channel)
  }

  func handle(_ call: FlutterMethodCall, result: @escaping FlutterResult) {
    switch call.method {
    case "openSettings":
      if let url = URL(string: UIApplication.openSettingsURLString) { UIApplication.shared.open(url) }
      result(nil)
    case "askBluetooth":
      result(nil)
    default:
      result(FlutterMethodNotImplemented)
    }
  }
}

/// iPhone pushes straight from Apple (user decision 2026-10-28; no Firebase on iOS) - the app's side of the channel
/// "bpm/push" that lib/push/push.dart talks to: the permission, the device token for the server, taps, pushes while the
/// app is in front, the badge, and taking away what was read elsewhere. The text of an alert is fetched before it shows
/// by the notification service extension (ios/NotificationService); a silent push ("channel.read", "notice.read",
/// "task.closed") is handled here even when the app is in the background.
final class BpmPush: NSObject, FlutterPlugin, UNUserNotificationCenterDelegate {
  private let channel: FlutterMethodChannel
  private var token: String?
  private var waitingForToken: [FlutterResult] = []
  private var launchData: [String: String]?

  init(channel: FlutterMethodChannel) {
    self.channel = channel
  }

  static func register(with registrar: FlutterPluginRegistrar) {
    let channel = FlutterMethodChannel(name: "bpm/push", binaryMessenger: registrar.messenger())
    let instance = BpmPush(channel: channel)
    registrar.addMethodCallDelegate(instance, channel: channel)
    registrar.addApplicationDelegate(instance)
    UNUserNotificationCenter.current().delegate = instance
  }

  func handle(_ call: FlutterMethodCall, result: @escaping FlutterResult) {
    let center = UNUserNotificationCenter.current()
    switch call.method {
    case "requestPermission":
      center.requestAuthorization(options: [.alert, .badge, .sound]) { granted, _ in
        DispatchQueue.main.async {
          if granted { UIApplication.shared.registerForRemoteNotifications() }
          result(granted)
        }
      }
    case "isAllowed":
      center.getNotificationSettings { settings in
        DispatchQueue.main.async { result(settings.authorizationStatus == .authorized) }
      }
    case "token":
      if let token = token {
        result(token)
      } else {
        // Asked for again on every start: Apple may give a new one.
        center.getNotificationSettings { settings in
          DispatchQueue.main.async {
            guard settings.authorizationStatus == .authorized else { result(nil); return }
            self.waitingForToken.append(result)
            UIApplication.shared.registerForRemoteNotifications()
          }
        }
      }
    case "setBadge":
      let count = call.arguments as? Int ?? 0
      if #available(iOS 16.0, *) {
        center.setBadgeCount(count)
      } else {
        UIApplication.shared.applicationIconBadgeNumber = count
      }
      result(nil)
    case "removeDelivered":
      remove { userInfo, thread in thread == (call.arguments as? String) }
      result(nil)
    case "removeAll":
      center.removeAllDeliveredNotifications()
      result(nil)
    case "launchData":
      result(launchData)
      launchData = nil
    case "shareSession":
      SharedSession.write(call.arguments as? [String: Any])
      result(nil)
    default:
      result(FlutterMethodNotImplemented)
    }
  }

  // ---- Apple's answers ------------------------------------------------------------------------------------------

  func application(_ application: UIApplication, didRegisterForRemoteNotificationsWithDeviceToken deviceToken: Data) {
    let hex = deviceToken.map { String(format: "%02x", $0) }.joined()
    token = hex
    waitingForToken.forEach { $0(hex) }
    waitingForToken.removeAll()
    channel.invokeMethod("onToken", arguments: hex)
  }

  func application(_ application: UIApplication, didFailToRegisterForRemoteNotificationsWithError error: Error) {
    waitingForToken.forEach { $0(nil) }
    waitingForToken.removeAll()
  }

  /// A silent push: what it is about goes from the notification centre, and the badge follows.
  func application(
    _ application: UIApplication,
    didReceiveRemoteNotification userInfo: [AnyHashable: Any],
    fetchCompletionHandler completionHandler: @escaping (UIBackgroundFetchResult) -> Void
  ) -> Bool {
    let data = BpmPush.dataOf(userInfo)
    switch data["kind"] {
    case "task.closed":
      remove { info, _ in BpmPush.dataOf(info)["stepId"] == data["stepId"] }
    case "notice.read":
      remove { info, _ in BpmPush.dataOf(info)["kind"] == "ticket" }
    case "channel.read":
      remove { _, thread in thread == data["thread"] }
    default:
      completionHandler(.noData)
      return false
    }
    // The badge: the app asks the server (GET api/Me/Badge) when it can run; the next alert's extension sets it too.
    channel.invokeMethod("onSilent", arguments: data)
    completionHandler(.newData)
    return true
  }

  /// The app is in front: it shows its own banner, not the system's.
  func userNotificationCenter(
    _ center: UNUserNotificationCenter,
    willPresent notification: UNNotification,
    withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void
  ) {
    channel.invokeMethod("onForeground", arguments: BpmPush.dataOf(notification.request.content.userInfo))
    completionHandler([])
  }

  func userNotificationCenter(
    _ center: UNUserNotificationCenter,
    didReceive response: UNNotificationResponse,
    withCompletionHandler completionHandler: @escaping () -> Void
  ) {
    let data = BpmPush.dataOf(response.notification.request.content.userInfo)
    // A tap that started the app arrives before Flutter listens: kept for "launchData".
    launchData = data
    channel.invokeMethod("onTap", arguments: data)
    completionHandler()
  }

  // ---- Helpers --------------------------------------------------------------------------------------------------

  private func remove(where goes: @escaping ([AnyHashable: Any], String) -> Bool) {
    let center = UNUserNotificationCenter.current()
    center.getDeliveredNotifications { delivered in
      let ids = delivered
        .filter { goes($0.request.content.userInfo, $0.request.content.threadIdentifier) }
        .map { $0.request.identifier }
      center.removeDeliveredNotifications(withIdentifiers: ids)
    }
  }

  /// The server's data ("bpm" in the push), as strings.
  static func dataOf(_ userInfo: [AnyHashable: Any]) -> [String: String] {
    guard let bpm = userInfo["bpm"] as? [String: Any] else { return [:] }
    return bpm.compactMapValues { "\($0)" }
  }
}

/// The session the notification service extension fetches push texts with: the server, the access token and its end,
/// the refresh token - one keychain item in the group the app and its extension share ("BPMKeychainGroup" in
/// Info.plist, written by the build script), "after first unlock, this device only". Written by the app whenever its
/// tokens change, removed when it signs out. The extension keeps the same item (ios/NotificationService).
enum SharedSession {
  static let service = "bpm.push.session"

  static func write(_ session: [String: Any]?) {
    var query: [CFString: Any] = [kSecClass: kSecClassGenericPassword, kSecAttrService: service, kSecAttrAccount: "session"]
    if let group = Bundle.main.object(forInfoDictionaryKey: "BPMKeychainGroup") as? String, !group.isEmpty {
      query[kSecAttrAccessGroup] = group
    }
    SecItemDelete(query as CFDictionary)
    guard let session = session, let data = try? JSONSerialization.data(withJSONObject: session) else { return }
    query[kSecValueData] = data
    query[kSecAttrAccessible] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
    SecItemAdd(query as CFDictionary, nil)
  }
}
