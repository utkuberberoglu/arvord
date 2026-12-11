import Foundation
import UserNotifications

/// The iPhone's notification service extension (user decision 2026-10-28): Apple brings only a content-free nudge
/// (its kind and ids, and a plain text); before it shows, this fetches what it says from the company's server as the
/// person - GET api/Me/PushText?kind=&id= (the server's PushTextService, the one place for the words) - and the number
/// for the app's icon (GET api/Me/Badge). It has about 30 seconds; whatever it could not get, the plain text stays.
/// The session comes from the keychain item the app shares with it (SharedSession in Runner/AppDelegate.swift).
final class NotificationService: UNNotificationServiceExtension {
  private var deliver: ((UNNotificationContent) -> Void)?
  private var content: UNMutableNotificationContent?

  override func didReceive(_ request: UNNotificationRequest, withContentHandler contentHandler: @escaping (UNNotificationContent) -> Void) {
    deliver = contentHandler
    content = request.content.mutableCopy() as? UNMutableNotificationContent
    let data = (request.content.userInfo["bpm"] as? [String: Any])?.compactMapValues { "\($0)" } ?? [:]
    guard let content = content, let kind = data["kind"], let id = data["id"], var session = Session.read() else {
      contentHandler(request.content)
      return
    }
    Task {
      if let text = await session.get("Me/PushText", query: ["kind": kind, "id": id]) {
        if let title = text["title"] as? String, !title.isEmpty { content.title = title }
        if let body = text["body"] as? String, !body.isEmpty { content.body = body }
      }
      if let badge = await session.get("Me/Badge", query: [:]), let count = badge["count"] as? Int {
        content.badge = NSNumber(value: count)
      }
      session.save()
      self.finish()
    }
  }

  override func serviceExtensionTimeWillExpire() {
    finish()
  }

  private func finish() {
    guard let deliver = deliver, let content = content else { return }
    self.deliver = nil
    deliver(content)
  }
}

/// The app's shared session, and the two calls the extension makes with it (a refresh when the access token ended).
private struct Session {
  var server: URL
  var access: String?
  var accessUntil: Date?
  var refresh: String
  private var changed = false

  static let service = "bpm.push.session"

  static func read() -> Session? {
    var query = baseQuery()
    query[kSecReturnData] = true
    query[kSecMatchLimit] = kSecMatchLimitOne
    var item: CFTypeRef?
    guard SecItemCopyMatching(query as CFDictionary, &item) == errSecSuccess,
          let data = item as? Data,
          let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
          let serverText = json["server"] as? String, let server = URL(string: serverText),
          let refresh = json["refresh"] as? String else { return nil }
    let until = (json["accessUntil"] as? String).flatMap { ISO8601DateFormatter().date(from: $0) }
    return Session(server: server, access: json["access"] as? String, accessUntil: until, refresh: refresh)
  }

  /// A new access token is written back, so the next push (and the app) start from it.
  func save() {
    guard changed else { return }
    var query = Session.baseQuery()
    let json: [String: Any] = [
      "server": server.absoluteString,
      "access": access ?? "",
      "accessUntil": accessUntil.map { ISO8601DateFormatter().string(from: $0) } ?? "",
      "refresh": refresh,
    ]
    guard let data = try? JSONSerialization.data(withJSONObject: json) else { return }
    SecItemUpdate(query as CFDictionary, [kSecValueData: data] as CFDictionary)
    query.removeAll()
  }

  /// A GET answered with the server's envelope: its data, or nil.
  mutating func get(_ path: String, query: [String: String]) async -> [String: Any]? {
    if access == nil || (accessUntil ?? .distantPast) < Date().addingTimeInterval(30) {
      guard await renew() else { return nil }
    }
    var (status, json) = await call(path, query: query)
    if status == 401, await renew() {
      (status, json) = await call(path, query: query)
    }
    return status == 200 ? json?["data"] as? [String: Any] : nil
  }

  private func call(_ path: String, query: [String: String]) async -> (Int, [String: Any]?) {
    var parts = URLComponents(url: server.appendingPathComponent("api/\(path)"), resolvingAgainstBaseURL: false)!
    if !query.isEmpty { parts.queryItems = query.map { URLQueryItem(name: $0.key, value: $0.value) } }
    var request = URLRequest(url: parts.url!, timeoutInterval: 10)
    request.setValue("application/json", forHTTPHeaderField: "Accept")
    if let access = access { request.setValue("Bearer \(access)", forHTTPHeaderField: "Authorization") }
    return await send(request)
  }

  private mutating func renew() async -> Bool {
    var request = URLRequest(url: server.appendingPathComponent("api/Auth/Refresh"), timeoutInterval: 10)
    request.httpMethod = "POST"
    request.setValue("application/json", forHTTPHeaderField: "Content-Type")
    request.httpBody = try? JSONSerialization.data(withJSONObject: ["refreshToken": refresh])
    let (status, json) = await send(request)
    guard status == 200, let data = json?["data"] as? [String: Any], let token = data["accessToken"] as? String else { return false }
    access = token
    accessUntil = Date().addingTimeInterval(TimeInterval((data["expiresIn"] as? Int) ?? 0))
    if let next = data["refreshToken"] as? String, !next.isEmpty { refresh = next }
    changed = true
    return true
  }

  private func send(_ request: URLRequest) async -> (Int, [String: Any]?) {
    guard let (body, response) = try? await URLSession.shared.data(for: request),
          let http = response as? HTTPURLResponse else { return (0, nil) }
    return (http.statusCode, try? JSONSerialization.jsonObject(with: body) as? [String: Any])
  }

  private static func baseQuery() -> [CFString: Any] {
    var query: [CFString: Any] = [kSecClass: kSecClassGenericPassword, kSecAttrService: service, kSecAttrAccount: "session"]
    if let group = Bundle.main.object(forInfoDictionaryKey: "BPMKeychainGroup") as? String, !group.isEmpty {
      query[kSecAttrAccessGroup] = group
    }
    return query
  }
}
