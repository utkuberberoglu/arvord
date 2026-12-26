#!/usr/bin/env bash
# Builds a company's iPhone app (and, with --android, its Android app too) on a Mac - user decision 2026-10-28: every
# company publishes its own app, privately (Apple Business Manager Custom App, Managed Google Play).
#
# The product's Mobile/ folder never changes: it is copied to a temporary folder, the company's files are applied there
# (Mobile/company/ by default - the customer's folder: company.json, logo.png, icon.png, google-services.json, ca.pem,
# key.properties, ExportOptions.plist), then it is built and the folder removed. The server's address is not one of
# them: it is written in one place, the app's own Mobile/assets/settings.json -> serverUrl (user decision 2026-11-05),
# which the app reads in every build; this script does not. Out: an .ipa for App Store Connect
# (TestFlight, then the Custom App) and, with --android, the APK and App Bundle.
#
#   release/build-mobile.sh
#   release/build-mobile.sh --company ~/acme/company --build-number 12 --android
#
# Needs Xcode, CocoaPods (it brings the xcodeproj gem) and Flutter. Signing is Xcode's automatic signing with the
# company's Apple team (appleTeamId); the Mac's Xcode must be signed in to an account in that team (Mobile/README.md).
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
mobile="$root/Mobile"
company="$mobile/company"
out="$root/release/out/mobile"
build_number=""
android=0
flutter="${FLUTTER:-flutter}"

while [ $# -gt 0 ]; do
  case "$1" in
    --company) company="$2"; shift 2 ;;
    --out) out="$2"; shift 2 ;;
    --build-number) build_number="$2"; shift 2 ;;
    --android) android=1; shift ;;
    *) echo "Unknown option: $1" >&2; exit 64 ;;
  esac
done

[ -f "$company/company.json" ] || { echo "No company.json in $company. Copy Mobile/company.example to Mobile/company and fill it in (Mobile/README.md)." >&2; exit 1; }

value() { /usr/bin/python3 -c "import json,sys; print(json.load(open(sys.argv[1])).get(sys.argv[2]) or '')" "$company/company.json" "$1"; }
name="$(value name)"
[ -n "$name" ] && [ -n "$(value iosBundleId)" ] && [ -n "$(value appleTeamId)" ] || { echo "company.json needs name, iosBundleId and appleTeamId." >&2; exit 1; }

# White text on the brand colour must stay readable (DESIGN.md: at least 4.5:1).
/usr/bin/python3 - "$(value brandColor)" <<'PY'
import sys
h = sys.argv[1].lstrip('#')
if len(h) == 6:
    def lin(c):
        c = int(c, 16) / 255
        return c / 12.92 if c <= 0.03928 else ((c + 0.055) / 1.055) ** 2.4
    l = 0.2126 * lin(h[0:2]) + 0.7152 * lin(h[2:4]) + 0.0722 * lin(h[4:6])
    contrast = 1.05 / (l + 0.05)
    if contrast < 4.5:
        sys.exit(f"brandColor #{h} is too light: white text on it has {contrast:.1f}:1 contrast, at least 4.5:1 is needed.")
PY

work="$(mktemp -d -t bpm-mobile)"
trap 'rm -rf "$work"' EXIT
echo "Copying Mobile to $work ..."
rsync -a --exclude build --exclude .dart_tool --exclude .gradle --exclude Pods --exclude /company --exclude .idea "$mobile/" "$work/"

cp "$company/company.json" "$work/assets/company.json"
for image in logo.png icon.png; do
  [ -f "$company/$image" ] && cp "$company/$image" "$work/assets/company/$image"
done
if [ -f "$company/ca.pem" ]; then
  mkdir -p "$work/android/app/src/main/res/raw"
  cp "$company/ca.pem" "$work/android/app/src/main/res/raw/company_ca.pem"
  sed -i '' 's#<!-- bpm:company-ca -->#<certificates src="@raw/company_ca" />#' "$work/android/app/src/main/res/xml/network_security_config.xml"
fi

# The app icon from icon.png (1024 x 1024, no transparency): iPhone's sizes, and Android's.
icon="$work/assets/company/icon.png"
if [ -f "$icon" ]; then
  set_dir="$work/ios/Runner/Assets.xcassets/AppIcon.appiconset"
  for file in "$set_dir"/*.png; do
    size="$(sips -g pixelWidth "$file" | awk '/pixelWidth/ {print $2}')"
    sips -z "$size" "$size" "$icon" --out "$file" >/dev/null
  done
  for pair in mdpi:48 hdpi:72 xhdpi:96 xxhdpi:144 xxxhdpi:192; do
    sips -z "${pair#*:}" "${pair#*:}" "$icon" --out "$work/android/app/src/main/res/mipmap-${pair%%:*}/ic_launcher.png" >/dev/null
  done
fi

cd "$work"
"$flutter" pub get
ruby ios/tools/configure_company.rb assets/company.json release
args=(--release)
[ -n "$build_number" ] && args+=(--build-number="$build_number")

# The .ipa for App Store Connect (TestFlight, then the Custom App). ExportOptions.plist: the company's, or app-store.
export_options="$company/ExportOptions.plist"
if [ ! -f "$export_options" ]; then
  export_options="$work/ExportOptions.plist"
  cat > "$export_options" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>method</key><string>app-store-connect</string>
  <key>teamID</key><string>$(value appleTeamId)</string>
  <key>signingStyle</key><string>automatic</string>
</dict></plist>
PLIST
fi
"$flutter" build ipa "${args[@]}" --export-options-plist="$export_options"

version="$(awk '/^version:/ {print $2}' pubspec.yaml)"
safe="$(echo "$name" | sed -E 's/[^A-Za-z0-9]+/-/g; s/^-|-$//g')"
mkdir -p "$out"
cp build/ios/ipa/*.ipa "$out/$safe-$version.ipa"
echo "Built: $out/$safe-$version.ipa"

if [ "$android" -eq 1 ]; then
  [ -f "$company/google-services.json" ] && cp "$company/google-services.json" android/app/google-services.json || echo "warning: no google-services.json - no Android pushes" >&2
  android_args=("${args[@]}")
  [ -f "$company/key.properties" ] && android_args+=(-PbpmKeyProperties="$company/key.properties") || echo "warning: no key.properties - signed with the debug key, for trying only" >&2
  "$flutter" build apk "${android_args[@]}"
  "$flutter" build appbundle "${android_args[@]}"
  cp build/app/outputs/flutter-apk/app-release.apk "$out/$safe-$version.apk"
  cp build/app/outputs/bundle/release/app-release.aab "$out/$safe-$version.aab"
  echo "Built: $out/$safe-$version.apk and .aab"
fi
