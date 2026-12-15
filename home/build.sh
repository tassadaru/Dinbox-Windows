#!/usr/bin/env bash
# Builds DinboxHome.apk, the small home-screen app that opens Dinbox when Android starts.
#   home/build.sh <output folder> <versionCode> <versionName>
# Needs the Android SDK (ANDROID_HOME, with build-tools and a platform) and a JDK. GitHub's
# ubuntu-latest runner has both; the workflow builds it there.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="${1:?output folder}"
code="${2:?versionCode}"
name="${3:?versionName}"
sdk="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-}}"
[ -d "$sdk" ] || { echo "Set ANDROID_HOME to an Android SDK." >&2; exit 1; }
tools="$(ls -d "$sdk"/build-tools/*/ | sort -V | tail -1)"
platform="$(ls -d "$sdk"/platforms/android-*/ | sort -V | tail -1)"
jar="$platform/android.jar"
echo "build-tools: $tools"
echo "platform:    $platform"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$out" "$work/classes" "$work/dex"

"$tools/aapt2" link -o "$work/base.apk" -I "$jar" --manifest "$here/AndroidManifest.xml" \
  --min-sdk-version 21 --target-sdk-version 34 --version-code "$code" --version-name "$name"
javac --release 11 -encoding UTF-8 -nowarn -classpath "$jar" -d "$work/classes" \
  $(find "$here/src" -name '*.java')
"$tools/d8" --release --min-api 21 --lib "$jar" --output "$work/dex" $(find "$work/classes" -name '*.class')
cp "$work/base.apk" "$work/unaligned.apk"
(cd "$work/dex" && zip -q -X "$work/unaligned.apk" classes.dex)
"$tools/zipalign" -f -p 4 "$work/unaligned.apk" "$work/aligned.apk"

# A fresh throwaway key for each build: Dinbox for Windows reinstalls Dinbox Home when its signature
# changes (it keeps no data), so no secret signing key is needed.
keytool -genkeypair -keystore "$work/key.jks" -storepass dinboxhome -keypass dinboxhome -alias home \
  -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Dinbox Home" >/dev/null 2>&1
"$tools/apksigner" sign --ks "$work/key.jks" --ks-pass pass:dinboxhome --key-pass pass:dinboxhome \
  --out "$out/DinboxHome.apk" "$work/aligned.apk"
"$tools/apksigner" verify --verbose "$out/DinboxHome.apk" | grep -E '^Verifie[ds]|scheme'
echo "$code" > "$out/DinboxHome.txt"
ls -la "$out"
