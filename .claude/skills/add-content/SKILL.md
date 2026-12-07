---
name: add-content
description: Checklists for adding content to CODENAME_GAME, so nothing is missed and you don't have to re-explore the code. Covers a new weapon or passive powerup, an evolution, a StatType, an enemy, a boss, a Constellation star, and a class. Use when the user asks to add or create any of these.
---

# Adding content

Before you start, read [project-map](../project-map/SKILL.md) for paths. When you're done, run the `unity-check` skill, then `playtest` (DevGrant/DevEvolve/DevSpawn).

## Hard rules
- Enums are serialized as ints: **append only, never reorder** (`StatType`, `PowerupEffectType`, `EvolutionKind`, `EnemyLevel`, `PowerupCategory`).
- A ScriptableObject class goes in a file with the same name.
- Numbers go in SO assets. Don't hardcode balance in builders or code beyond first-pass defaults.
- Enemy bodies must never push or block the player. Hit with `CombatQuery` and overlaps, not collisions.
- Player→enemy damage goes through `PlayerDamage.Apply(target, baseDamage, attacker, …)`, which handles crit and freeze. Enemy→player damage goes through `VSPlayer.TakeDamage`, which scales it. Never pre-scale.
- Key prompts: `InputBindings.Format("{Action}")`. Menu focus: `UIInputMode.Focus(go)`. Buttons: `PixelUI.Style(btn)`.
- Sounds and simple FX are synthesized in code (`JuiceSfx`, `WeaponFx`). Don't add audio assets unless the user supplies them.

## New weapon powerup
1. `Powerups/<Name>/<Name>.cs`: a MonoBehaviour modelled on `ArcaneWand/ArcaneWand.cs`. It needs `Configure(IPlayer, count, damage, radius, amount, sprite)`, which is re-called on every level-up so it must be idempotent, and `Evolve()`. Use `WeaponTuning.Interval/Area/ExtraProjectiles(owner, …)` so Hourglass, Area and Double Projectile apply.
2. Append a value to `PowerupEffectType` (with a `<summary>` saying what count/damage/radius/amount mean) and add a `case` in `PowerupEffect.cs` calling `player.GetOrAddAbility<Name>().Configure(...)`.
3. Create the SO: either add it to `Editor/EvolutionBuilder.cs` (the `Make(...)` + `L(...)`/`W(...)` pattern, 5 levels) and run `Tools/CODENAME/Build Evolutions`, or make `Powerups/ScriptableObjects/<Name>SO.asset` directly. Set category to Weapon.
4. Get it into the pool: `Resources/PowerupCatalog.asset` (all levels) or a single scene's PowerupMenu list.

## New passive
Use a `StatModifier` effect on an existing StatType where you can, which needs no code. Otherwise add a StatType (below). Set category to Passive, and add it to the catalog.

## New StatType
Append it to `StatType` in `Player/Stats/Stat.cs`, then read it where it matters: `PlayerStats` accessor → the consumer (VSPlayer, a weapon, PowerupMenu, …). If a Constellation star or a Reliquary item grants it, the tooltip label comes from the stat name unless `StarEffect.label` is set.

## Evolution
Append to `EvolutionKind`, add a case in `Powerups/Evolutions/Evolutions.cs` calling the ability's `Evolve()`, and add the recipe to `EvolutionBuilder` (evolvesFrom = maxed weapon, requires = passive). Re-run Build Evolutions, which also regenerates the melded icon. A Class Ascension sets evolvesFrom = null, classSpecific, and requiresMaxedPassive; the class code checks `PlayerStats.IsAscended`.

## New enemy
1. `Enemies/NewEnemies/<Name>.cs : SimpleEnemy` (implement `Tick()`, SpriteFlipbook animation). Copy a sibling prefab, e.g. `CubeSlime.prefab`.
2. Prefab: layer Enemy (6), set `juiceColor` from the sprite, and set the drops.
3. Put the prefab into some waves (`enemies` + weight) and/or events (swarm, ring, rush, elite) in `Managers-Etc/Spawners/ScriptableObjects/<Level>Spawner.asset`. Also add it to `Editor/WaveTimelineBuilder.cs` so a rebuild keeps it. Pools are per prefab and are made automatically.
4. HP is scaled automatically (Enemy.OnEnable). Give it a base HP comparable to others of the same EnemyLevel.

## New boss
Subclass `Boss` (see `VampireLord.cs`) with an `EnemySO` asset (`Enemies/Scripts/EnemySO.cs`) next to the existing ones in `Enemies/Bosses/<Name>/`, and put it in the spawner's `bossPrefabs` (plus `WaveTimelineBuilder`). Keep the phase gate. Measure `[BossTTK]` with the playtest bot and set `maxHp` so it lands at about 55–85 s with a typical level-20 build. Run `Build Reliquary` afterwards to refresh its bossPool.

## Constellation star
Make the edit in **both** `Resources/Constellation.asset` (directly) **and** `Editor/ConstellationBuilder.cs`. Don't re-run that builder, because it overwrites tuned stars. Ids are PlayerPrefs save keys: keep them stable and unique.

## New class
Use `Player/Classes/Reaper/` as the template (ClassSO + `*Class.cs` + `Player*.prefab`). Then add it to `GameManager.availableClasses` (MainMenu), add a ClassSelectMenu slot and re-run `Build Unlock System`, add its criteria to `Resources/UnlockConfig.asset`, and add a class spoke to the Constellation if wanted. Fill `ClassSO.specialName/specialHint/specialIcon/dashIcon` for the hints and the HUD, and register its ability cooldowns in `VSPlayer.Cooldowns` for AbilityHud.

## Afterwards
Update the matching memory file (slots-evolutions, codename-game-content-pack, …) with what was added and any user decisions.
