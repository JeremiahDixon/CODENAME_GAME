---
name: project-map
description: File map for CODENAME_GAME (Unity 2D roguelite survivor). For each system it lists the script, the asset that holds the tunable numbers, and the builder menu items. Use BEFORE searching or exploring the codebase, when asked where something lives, or when tuning balance ("make X stronger", "boss too easy", "level up slower").
---

# CODENAME_GAME map

All paths are under `Assets/`. Scenes: `Scenes/MainMenu/MainMenu.unity`, plus levels `Scenes/VS.unity` (Dark Forest, Mushroom Boss), `VS 2` (Heat, Air Boss) and `VS 3` (Crimson Crypt, Count Vladric).
Rule: **tune numbers in assets/scenes, not code.** Most builders won't overwrite tuned values (exceptions are noted below).

## Core loop
| System | Code | Tunables |
|---|---|---|
| Game flow, class select, gold, scene load | `Managers-Etc/GameManager.cs` (`Instance`, `SelectClass`, `LoadScene`, `SpawnPlayer`) | MainMenu scene GameManager |
| Per-level refs | `Core/GameplayContext.cs` (`Current.Spawner/PlaySystem/PowerupMenu/HudRoot`) | each level scene |
| XP + level curve | `PlaySystemManager.cs` (`ExperienceRequired`, need = 120 + 205·(L−1)) | serialized **in code AND in VS / VS 2 / VS 3 scenes**: change both |
| Spawning: wave timeline (min/max alive, weighted mix) + events (Swarm/Ring/Rush/Elite), run clock, boss at 600 s | `Managers-Etc/Spawners/MobSpawner.cs`, `MobSpawnerSO.cs`, `SpawnWarning.cs` (banner + edge pulse); elites/forced moves in `Enemy.cs` + `EliteAura.cs` | `Managers-Etc/Spawners/ScriptableObjects/{DarkForest,Heat,Crypt}Spawner.asset` (authored by `Editor/WaveTimelineBuilder.cs`) |
| Enemy time scaling | `Core/Progression/EnemyScaling.cs`, `EnemyScalingSO.cs` | `…/ScriptableObjects/{DarkForest,Heat,Crypt}Scaling.asset` |
| Events | `Core/GameEvents.cs` | — |
| Object pools | `Core/PrefabPool.cs` | — |

## Player
- `Player/VSPlayer.cs`: movement, melee combo (`autoCombo`, Finisher), dash, TakeDamage (enemy damage is scaled **here only**; armour is a % block capped at 0.75), revive, regen, `Cooldowns`.
- `Player/IPlayer.cs` (`GetOrAddAbility<T>()`), `Player/Stats/{PlayerStats,Stat,Health}.cs`. The `StatType` enum is in `Stat.cs` (**append only**, serialized as ints).
- Classes: `Player/Classes/ClassSO.cs` + folders `Soldier with shadows/`, `Orc with shadows/`, `Reaper/`, `Tinkerer/` (each has `*Class.cs`, `*SO.asset` with HP/str/hpPerLevel/cooldowns, and a `Player*.prefab`).
- Damage out: `Combat/PlayerDamage.cs` (crit), `Combat/CombatQuery.cs`. Enemy bodies never block the player (Physics2D Player(3)↔Enemy(6) is off; hits use queries).
- Input: `Managers-Etc/InputSystem_Actions.inputactions`, rebinding `Core/Input/InputBindings.cs`. Show prompts with `InputBindings.Format("{Dash}")` and never hardcode a key.

## Enemies
- `Enemies/Scripts/Enemy.cs` (HP scaled in OnEnable, `juiceColor`, drops), `EnemyLevel.cs` (Basic/Intermediate/Advanced/Legendary/Shooter).
- Newer enemies: `Enemies/NewEnemies/` on `SimpleEnemy.cs` (SpriteFlipbook, no Animator).
- Bosses: `Enemies/Bosses/Boss.cs` (phase gate `LimitDamage`, `LastFightReport`), SOs `MushroomBoss/MushroomBoss.asset`, `AirBoss/AirBossSO.asset`, `VampireLord/CountVladricSO.asset` (`maxHp` sets the boss length).

## Powerups / build
- `Powerups/PowerupSO.cs` (category Passive/Weapon/Evolution/Fallback, evolvesFrom/requires), `PowerupEffect.cs` (`PowerupEffectType` enum + the switch that applies each one; **append only**).
- Each weapon has its own folder (`ArcaneWand/`, `HolyWater/`, `FrostRune/`, `PhantomBlade/`, `MeteorTome/`, `RingOfFire/`, `StormScroll/`, `ThornMail/`, `SacredLantern/`) with a MonoBehaviour that has `Configure(...)` + `Evolve()`.
- Assets: `Powerups/ScriptableObjects/*SO.asset`. Shared FX: `Powerups/Shared/WeaponFx.cs`. Evolutions: `Powerups/Evolutions/Evolutions.cs` + `Icons/`.
- Offer and slot logic: `Scenes/Playing/UI Stuff/PowerupMenu.cs`. Pool = the scene's list + `Resources/PowerupCatalog.asset`.
- Items: `Items/HealthPods/HealthPod.cs` (`TryClaimDrop` gating), `Items/Experience/ExperienceOrb.cs`, `Items/Gold/Gold.cs`, `Items/ItemCollectScript.cs`.

## Meta progression (MainMenu)
- Unlocks: `Core/Progression/{Unlocks,PlayerProgress,UnlockConfig}.cs`, criteria in `Resources/UnlockConfig.asset`.
- Constellation tree: `Core/Progression/Constellation/`, data in `Resources/Constellation.asset`, UI `Scenes/MainMenu/Constellation/ConstellationScreen.cs`. Star ids are save keys, so never rename them.
- Reliquary/Candles: `Core/Progression/Reliquary/` (content in `ReliquaryDefaults.cs`, numbers in `Resources/ReliquaryConfig.asset`), UI `Scenes/MainMenu/Reliquary/`.

## UI / feel
- Pixel UI: `Core/UI/PixelUIStyle.cs` (`PixelUI.Style(btn)`), `PixelUIKit.cs`, `UIInputMode.cs` (use `UIInputMode.Focus(go)`, never `SetSelectedGameObject`). Font: Jersey 10. All buttons are blue; red only for armed Banish.
- HUD: `Core/UI/{AbilityHud,PowerupSlotsHud}.cs`, `Managers-Etc/UIStuff/{BossTimer,ExperienceBar,EndScreen}.cs`, `Core/Progression/Reliquary/RunHud.cs`.
- Juice: `Core/FX/Juice/{Juice,HitFlash,JuiceSfx}.cs` (constants at the top). Sounds are synthesized in code; `Sounds & Music/SoundManager.cs`.
- Settings: `Core/Settings/{GameSettings,SettingsMenu,KeybindsPanel}.cs`. Hints: `Core/Onboarding/OnboardingHints.cs`.
- Dev: `Core/Dev/{DevTools,DevCheats}.cs` (F1 overlay), `Editor/DevQuickPlay.cs`.

## Builders (`Tools/CODENAME/…`, `Assets/Editor/`)
| Menu | Re-run safe? |
|---|---|
| Build Constellation | **No**: overwrites star data. Edit `Resources/Constellation.asset` directly and mirror the change in the builder |
| Build Evolutions | Yes: creates missing SOs, keeps tuned levels |
| Build Reliquary | Yes |
| Build Unlock System | Yes (won't overwrite the config) |
| Build Wave Timelines | Yes (only fills empty spawners). **Rebuild Wave Timelines (overwrite)** resets all three to the builder's numbers |
| Build Pixel UI | Yes (restyles scene buttons and fonts) |

## Gotchas
- A ScriptableObject class must be in a file with the same name, or the asset saves with `m_Script: 0`.
- If an editor script opens a scene (`OpenScene(Single)`), load SOs/prefabs after the open, or references save as `{fileID: 0}`.
- UI overlay panels need alpha 1 (linear colour space leaks text from below).
- After `SetTile` from an editor script, call `TilemapCollider2D.ProcessTilemapChanges()` + `CompositeCollider2D.GenerateGeometry()`.
- Play mode dirties `Fonts/Jersey10/Jersey10 SDF.asset`, so revert it.
