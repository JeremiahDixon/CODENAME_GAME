---
name: unity-check
description: Check whether Unity's last script compile in CODENAME_GAME succeeded, and list any CS errors, by reading Editor.log with one bash call. Use after editing any .cs file, before play-testing, or when asked "does it compile?". Cheaper than read_console/editor-state polling.
---

# Compile check (cheap)

After editing C# files:

1. If Unity hasn't recompiled yet, trigger it once: `mcp__UnityMCP__refresh_unity` (no polling loop needed).
2. Run:
   ```bash
   bash "d:/My Unity Games/CODENAME_GAME/.claude/skills/unity-check/check.sh"            # status + errors
   bash "d:/My Unity Games/CODENAME_GAME/.claude/skills/unity-check/check.sh" --warnings # also warnings
   ```
   - Exit 0 + `Tundra build success` → compiled. Exit 1 → `failed` plus deduped `error CS` lines (path:line). Exit 2 → log missing (Unity not running).
   - The "last log write" time tells you whether this is the compile you just caused. If it's older than your edit, Unity hasn't picked the change up yet: refresh and run it again.
3. Use `read_console` only for **runtime** errors and logs (play mode, `[BossTTK]` and so on). Compile errors come from the script.

Do NOT re-read whole files to check edits; Edit/Write already fail on mismatch.
