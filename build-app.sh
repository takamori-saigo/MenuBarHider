#!/usr/bin/env bash
# Собирает MenuBarHider.app в папку dist/ (macOS, Apple Silicon или Intel).
set -euo pipefail
cd "$(dirname "$0")"

ARCH="$(uname -m)"
if [ "$ARCH" = "arm64" ]; then RID="osx-arm64"; else RID="osx-x64"; fi

APP_NAME="MenuBarHider"
APP="dist/${APP_NAME}.app"

echo "▶ dotnet publish ($RID)…"
dotnet publish -c Release -r "$RID" --self-contained true -o "bin/publish/$RID" -p:UseAppHost=true

echo "▶ Собираю бандл…"
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R "bin/publish/$RID/." "$APP/Contents/MacOS/"

# LSUIElement — приложение живёт только в строке меню: без иконки в Dock и в ⌘Tab.
cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>${APP_NAME}</string>
  <key>CFBundleDisplayName</key><string>${APP_NAME}</string>
  <key>CFBundleIdentifier</key><string>dev.takamori.menubarhider</string>
  <key>CFBundleVersion</key><string>1.0</string>
  <key>CFBundleShortVersionString</key><string>1.0</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleExecutable</key><string>${APP_NAME}</string>
  <key>LSMinimumSystemVersion</key><string>11.0</string>
  <key>LSUIElement</key><true/>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSPrincipalClass</key><string>NSApplication</string>
</dict>
</plist>
PLIST

# Ad-hoc подпись, но с постоянным designated requirement (только bundle id).
# Иначе после каждой пересборки macOS считает приложение новым и забывает
# выданное разрешение «Универсальный доступ».
echo "▶ Подписываю (ad-hoc)…"
codesign --force --deep --sign - \
  --identifier dev.takamori.menubarhider \
  --requirements '=designated => identifier "dev.takamori.menubarhider"' \
  "$APP" || echo "⚠ codesign не удался — разрешения macOS могут сбрасываться после пересборки"

echo "✓ Готово: $APP"
echo "  Запуск: open \"$APP\"   (можно перетащить в /Applications)"
