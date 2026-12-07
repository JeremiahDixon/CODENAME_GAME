#!/usr/bin/env bash
# Reports the result of Unity's most recent script compile by reading Editor.log.
# Usage: bash check.sh            -> last build status (+ errors if it failed)
#        bash check.sh --warnings -> also list CS warnings from that build
LOG="$(cygpath -u "${LOCALAPPDATA:-C:/Users/$USERNAME/AppData/Local}" 2>/dev/null || echo "$HOME/AppData/Local")/Unity/Editor/Editor.log"
[ -f "$LOG" ] || { echo "Editor.log not found at $LOG"; exit 2; }
last=$(grep -n '\*\*\* Tundra build' "$LOG" | tail -1)
[ -z "$last" ] && { echo "No compile found in this editor session."; exit 0; }
n=${last%%:*}
prev=$(grep -n '\*\*\* Tundra build' "$LOG" | tail -2 | head -1 | cut -d: -f1)
[ "$prev" = "$n" ] && prev=1
echo "${last#*:}"
echo "(log line $n of $(wc -l < "$LOG"); last log write: $(date -r "$LOG" '+%H:%M:%S'))"
sed -n "${prev},${n}p" "$LOG" | grep -E 'error CS' | sed 's/^.*Assets/Assets/' | sort -u | head -40
[ "$1" = "--warnings" ] && sed -n "${prev},${n}p" "$LOG" | grep -E 'warning CS' | sed 's/^.*Assets/Assets/' | sort -u | head -40
case "$last" in *failed*) exit 1;; esac
exit 0
