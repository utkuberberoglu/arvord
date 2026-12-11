# The mobile app

The product on the phone for a company's employees: Home, processes and their flow, the process forms (in a web view),
chat, ticket notifications and work tracking (projects, their tickets and a simple board, new tickets, the whole ticket
page), meetings and the person's own settings. It talks only to the company's own
server (the same API as the web) and is published **privately** by each company, in its own Apple and Google accounts,
for its own employees. Designers and administration stay on the web.

- Code: Flutter (BSD-3); the packages are MIT / BSD / Apache; the font is Plus Jakarta Sans (OFL). The app's
  **Open source licences** page (Me → About) lists them all.
- Licence: `LICENSE` — the company may change the code for its own use and publish the app under its own
  name for its own employees; it may not sell or pass the app (or a changed version) to anyone else.
- Not open source, and unavoidable: on Android, push notifications reach the phone through Google Play services (closed
  source, part of the phone like Apple's own service on the iPhone). A phone without Google Play services gets no pushes.
- Each company needs its own **Apple Developer Program** membership (yearly fee, paid to Apple) for the iPhone app and a
  **Google Play Console** account (one-time fee) for Android.

## Who builds it

By default the provider builds each company's app on its Mac, as a member of the company's Apple team and Google
Play account (or with their API keys). A company may build it itself with the same scripts. Either way the product's
files never change: the scripts copy `Mobile/` to a temporary folder, apply the company there and build.

## The company folder: `Mobile/company/`

The setup package brings `Mobile/company/` once, from `Mobile/company.example/`; after that it is the company's and an
update never touches it. Nothing in it goes into git.

| File | What | Where it comes from |
|---|---|---|
| `company.json` | The app's name, the server, colours, ids (below) | Filled in by hand |
| `logo.png` | Shown on the start, sign-in and lock screens: 1024 × 1024, square, may be transparent | The company's design |
| `icon.png` | The app icon: 1024 × 1024, **no transparency**, nothing important near the edges | The company's design |
| `google-services.json` | Android pushes (Firebase) | Firebase console, below |
| `key.properties` + the `.jks` file it names | The Android upload key | Made once, below — **back it up** |
| `ca.pem` | Only if the server's certificate is from the company's own certificate authority | The company's IT |
| `ExportOptions.plist` | Only to change how the iPhone `.ipa` is exported (default: App Store Connect) | Xcode |

`company.json`:

```json
{
  "name": "Acme",                                  // the app's name under its icon and on its screens
  "brandColor": "#1E3A8A",                         // buttons and selections; white text on it must reach 4.5:1
  "brandPressedColor": "#172554",                  // optional: the pressed shade (else derived)
  "privacyPolicyUrl": "https://acme.com/privacy",  // shown in the app, needed by both stores
  "storeUrl": "",                                  // optional: where "Update required" sends people
  "iosBundleId": "com.acme.bpm",                   // the iPhone app's id (its extension gets ".NotificationService")
  "androidApplicationId": "com.acme.bpm",          // the Android app's id - never changes once published
  "appleTeamId": "ABCDE12345",                     // the company's Apple team (Membership details)
  "apnsSandbox": false                             // the server: true only for builds run from Xcode
}
```

(JSON has no comments: the ones above are only for this page.) There is no server address in it: that is written in
one place, `Mobile/assets/settings.json`; see "The server".

### Android upload key (once per company)

```powershell
& "C:\Program Files\Android\Android Studio\jbr\bin\keytool.exe" -genkeypair -v -keystore Mobile\company\upload.jks `
    -keyalg RSA -keysize 2048 -validity 10000 -alias upload
```

`Mobile/company/key.properties`:

```
storeFile=C:/path/to/Mobile/company/upload.jks
storePassword=...
keyAlias=upload
keyPassword=...
```

Keep the `.jks` and its passwords in the company's password safe and a backup: with **Play App Signing** (the default
for new apps) a lost upload key can be reset through Google, without it the app can never be updated. Without
`key.properties` the build is signed with the debug key — only for trying, never for Google Play.

## The server

- **Reachable from the phones:** the phones are often outside the company network. The server needs an https address
  with a real certificate (or the company's own CA in `ca.pem`), from the internet or through the company's VPN.
- **The app's server is written in one place** (user decision 2026-11-05): `Mobile/assets/settings.json`, yours (an
  update never changes it; a first install brings it empty):

  ```json
  { "serverUrl": "https://arvord.acme.com" }
  ```

  `https://`, the server's name and an optional port, nothing after it - the same address people open the web pages at
  (the server's `Server:Address`, root `README.md` "Addresses"). Every build reads it: `release/build-mobile.*`,
  `flutter run`, Xcode. Empty or wrong, the app only says what to fill in; when it differs from the server's own
  `Server:Address`, the app says so when it starts ("This app was made for ..."). Change it, then build the app again.
- **Push keys** go into the server's `BackEnd/WebApp.API/App_Data/push/` (never into `appsettings.json`; back them up
  with `App_Data`). Without them the server sends no pushes, says so once at startup, and the app does not ask for the
  notification permission.
  - **iPhone — `apns.p8` + `apns.json`:** Apple Developer → Certificates, Identifiers & Profiles → Keys → **+** → Apple Push
    Notifications service (APNs) → download the `.p8` (**it can be downloaded only once**). `apns.json`:
    `{ "keyId": "<the key's id>", "teamId": "<appleTeamId>", "bundleId": "<iosBundleId>", "sandbox": false }`. One key
    serves every app of the team.
  - **Android — `fcm.json`:** Firebase console → the company's project → Project settings → Service accounts → **Generate
    new private key** → save the file as `fcm.json`.
- **Behind a proxy:** `Push:Proxy` (e.g. `http://proxy.acme.local:8080`) when the server reaches the internet only through
  a proxy; `ReverseProxy:Addresses` when the server itself sits behind a reverse proxy or a load balancer.
- **Meetings on phones:** the media ports (UDP 50000–60000, TCP 7881) must be open. For mobile networks and strict
  firewalls turn on the media server's TURN relay: `Meetings:TurnDomain` + `Meetings:TurnUdpPort` (e.g. 3478), and for TLS
  `Meetings:TurnTlsPort` with `TurnCertFile` / `TurnKeyFile` (PEM).
- `Auth:IssuerName`: the name authenticator apps show above the two-step code (the company's name).

### Firebase (Android pushes)

1. <https://console.firebase.google.com> → Add project (the company's Google account; Analytics not needed).
2. Add app → Android → package name = `androidApplicationId` → download `google-services.json` into `Mobile/company/`.
3. Project settings → Service accounts → Generate new private key → the server's `App_Data/push/fcm.json`.

## Building

```powershell
# Android (Windows or Mac): APK (to try) and App Bundle (for Google Play) in release\out\mobile\
powershell -ExecutionPolicy Bypass -File release\build-mobile.ps1 -BuildNumber 12
```

```bash
# iPhone (Mac: Xcode, CocoaPods, Flutter), and Android too with --android
release/build-mobile.sh --build-number 12 --android
```

- The **version** is `Mobile/pubspec.yaml` → `version:` (the product's); the **build number** goes up with every upload
  to a store (`-BuildNumber` / `--build-number`).
- The Mac's Xcode must be signed in (Settings → Accounts) to an Apple ID in the company's team; signing is automatic.
- The scripts check `company.json` (https, the ids, the brand colour's contrast) and stop with the reason.

## Publishing privately

### iPhone — Apple Business Manager, Custom App

1. App Store Connect → Apps → **+** New App: the bundle id (`iosBundleId`), name, SKU.
2. Upload the `.ipa`: Xcode → Window → Organizer, or the Transporter app. It appears in **TestFlight** first: try it there
   (internal testers need no review).
3. App Information / Pricing and Availability → **Private distribution** → the company's **Apple Business Manager
   Organization ID** (Apple Business Manager → Preferences → Enrollment Information). Only that company sees the app.
4. App Privacy (the privacy "nutrition label"): the app collects the work account's name and e-mail (the company's data,
   linked to the person, not used for tracking) and the content people write (messages, forms) — all kept on the
   company's own server; no third-party analytics, no advertising.
5. Encryption: the app uses only standard HTTPS (the build already says `ITSAppUsesNonExemptEncryption = false`).
6. App Review: a test account on a server Apple can reach (a demo company), and a note that the app is for the company's
   employees only.
7. The company's IT gets the app in Apple Business Manager → Apps and Books, and gives it to the employees (MDM or redeem
   codes).

### Android — Managed Google Play

1. Google Play Console → Create app → upload the `.aab`.
2. Make it a **private app** for the company's managed Google Play organisation (Advanced settings → Managed Google Play
   → the organisation's id) — or the company's EMM console publishes it directly as a private app.
3. Data safety: as for Apple above.
4. The company's IT approves it for the employees in its EMM / managed Google Play.

### Test builds before the stores

The APK from `build-mobile.ps1` can be installed directly (the phone allows "Install unknown apps"). The provider keeps
test APKs on the product's GitHub Releases (`gh release create mobile-<version> release/out/mobile/*.apk`).

## Every year

Apple and Google raise their minimum SDK versions every year; an app that is not rebuilt stops being accepted (and,
later, offered). Rebuild with the product's current Flutter version at least once a year (the version the product was
tested with is in `pubspec.lock` / the release note), and send a new build number.

## Development

- `C:\flutter\bin\flutter.bat run` on the Android emulator talks to the API on the developer's machine through
  `https://10.0.2.2:7288` (`assets/company.json`); a debug build accepts the API's development certificate for the app's
  own calls, and the web view needs it installed on the emulator (a user certificate). On an iPhone use the machine's
  address in a copy of `assets/company.json`.
- After the backend's DTOs change: `dart run tool/generate_models.dart http://localhost:5264/swagger/v1/swagger.json`
  (the API running) — the models are never written by hand.
- `Mobile/CLAUDE.md` has the structure and the rules.

## A first real-phone check (per company, before the stores)

1. Sign in (and two-step sign-in), lock and unlock.
2. Start a process and act on a task from the phone; a 409 when someone else acted first.
3. A push for a task, a direct message and a ticket notification — app in front, in the background and closed — each
   opening the right screen; reading it on the web takes it away on the phone.
4. Attach a photo (HEIC on iPhone) in chat and in a form.
5. A meeting between two phones and the web; the host's controls.
6. Projects: a project's tickets with its filters, the board (hold a card to move it), New ticket with a required custom
   field, and on a ticket Watch, a label, a link, Log work and Start a process (the process shows the ticket).
7. Sign out: no more pushes on that phone.
