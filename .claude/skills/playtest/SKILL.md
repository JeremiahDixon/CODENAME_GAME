---
name: playtest
description: Ready-made recipe for play-testing CODENAME_GAME through UnityMCP. It covers entering a level with a chosen class, advancing frames while Unity is unfocused, cheats and dev hooks, measuring boss kill time, and cleaning up afterwards. Use whenever you need to verify gameplay, balance, UI or a new powerup or enemy in play mode.
---

# Play-test via UnityMCP

Load the tools in one call: `ToolSearch select:mcp__UnityMCP__manage_scene,mcp__UnityMCP__manage_editor,mcp__UnityMCP__execute_code,mcp__UnityMCP__read_console`.
Compile first (skill `unity-check`).

## 1. Enter a level (the reliable path)
Gameplay scenes only spawn a player when they are entered from MainMenu.
1. `manage_scene` open `Assets/Scenes/MainMenu/MainMenu.unity` (save the open scene first if it's dirty).
2. `manage_editor` play.
3. `execute_code` (retry once if it fails during the domain reload; check `Time.frameCount > 5`):
   ```csharp
   GameManager.Instance.SelectClass("Soldier");   // Soldier | Orc | Reaper | Tinkerer (locks are bypassed here)
   GameManager.Instance.LoadScene("VS");          // VS (Dark Forest) | VS 2 (Heat) | VS 3 (Crypt)
   ```
DevQuickPlay (`Tools/CODENAME/Dev Quick Play`) sometimes stays in MainMenu, so prefer the path above.

## 2. Advance time while Unity is unfocused
Play mode stalls while Unity is unfocused, so step frames by hand:
```csharp
UnityEditor.EditorApplication.isPaused = true;
for (int i = 0; i < 300; i++) UnityEditor.EditorApplication.Step();
return Time.frameCount + " t=" + GameplayContext.Current.Spawner.PlayTime;
```
- One Step is about 0.02 s of unscaled time. Real-time UI tweens finish after a few steps, so don't read missed banners as bugs.
- execute_code is CodeDom (C# 6): no `?.` on Unity objects, no `is not`, no local functions. Put larger logic in an Editor script and run it with `execute_menu_item`.
- Simulated keyboard and gamepad input doesn't reach actions in the unfocused editor. Drive the game through methods or reflection instead.

## 3. Cheats & hooks (all public)
```csharp
DevCheats.GodMode = true; DevCheats.OneHitKills = true;
DevCheats.SpawningPaused = true; DevCheats.AutoPickPowerups = true; DevCheats.SkipPowerups = true;
var ctx = GameplayContext.Current;        // .Spawner .PlaySystem .PowerupMenu .Player via GameManager.Instance.Player
ctx.PlaySystem.DevLevelUp();              // .Level, .TotalExperience
ctx.Spawner.DevAddPlayTime(570f);         // boss spawns at 600 s; .TimeUntilBoss
ctx.Spawner.DevSpawn(EnemyLevel.Advanced);   // first roster prefab of that EnemyLevel
ctx.Spawner.DevSpawnFromWave(); ctx.Spawner.DevNextWave();
ctx.Spawner.DevTriggerEvent(SpawnEventType.Ring);   // Swarm|Ring|Rush|Elite, with the 2.5 s warning
ctx.Spawner.DevWaveInfo / .DevNextEvent / .ActiveEnemyCount   // strings + count for logging
ctx.PowerupMenu.DevGrant(powerupSO);      // returns false if the slots are full
ctx.PowerupMenu.DevEvolve(evolutionSO);
boss.DevDamage(n);                        // skips the phase gate
Reliquary.DevGrantAll(); Reliquary.DevCompleteWeb("Soldier");
```
Load an SO in play mode with `UnityEditor.AssetDatabase.LoadAssetAtPath<PowerupSO>("Assets/Powerups/ScriptableObjects/XSO.asset")`.

## 4. Measuring
- Boss kill time: after the boss dies, read `Boss.LastFightReport` or grep the console for `[BossTTK]`.
- To measure balance, use a god-mode bot that only auto-fires. It doesn't dodge, so real fights run longer; say so when you report numbers.
- XP orbs cap at 200 on the ground. A bot that doesn't vacuum orbs plateaus, which is not a game bug.

## 5. Cleanup (always)
- Exit play mode.
- `git checkout -- "Assets/Fonts/Jersey10/Jersey10 SDF.asset"` if play mode dirtied it (dynamic atlas). Check with `git status --short | grep -i jersey`.
- Screenshots need a project-relative `output_folder` such as `Captures`. Delete only the files you created, because Captures/ holds tracked files.
- Leave PlayerPrefs alone, unless a test unlocked or cleared levels the user didn't ask for. If it did, use DevTools Levels tab › "Reset progress + unlocks" (ask first).
