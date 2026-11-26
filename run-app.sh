#!/usr/bin/env bash
# Собирает MenuBarHider.app, ставит в /Applications, запускает и показывает лог
# (~/Library/Logs/MenuBarHider.log, копия — в bin/run.log). Остановить показ лога: Ctrl+C.
# На macOS 27 прятать иконки получается только у приложения из /Applications.
set -euo pipefail
cd "$(dirname "$0")"

LOG="$HOME/Library/Logs/MenuBarHider.log"

pkill -x MenuBarHider 2>/dev/null && sleep 1 || true

./build-app.sh

echo "▶ Ставлю в /Applications…"
rm -rf /Applications/MenuBarHider.app
cp -R dist/MenuBarHider.app /Applications/

mkdir -p bin "$(dirname "$LOG")"
: > "$LOG"
echo "▶ Запускаю. Лог:"
# Через open, а не напрямую: тогда разрешение «Универсальный доступ» спрашивается
# у самого MenuBarHider, а не у Терминала.
open /Applications/MenuBarHider.app
tail -n +1 -F "$LOG" | tee bin/run.log
