# Known-defect verification: VampireSurvivorsClone (reference project)

**Reference root:** `C:/Users/jhad1/Downloads/VampireSurvivorsClone-main/VampireSurvivorsClone-main` (Unity 2021.3.21f1, MIT).
**Paths below are relative to that root. `file:N` means line N, `file:N-M` means lines N to M.**
**Method:** static, read-only analysis. Nothing in the reference folder was executed, built, imported or opened in Unity.

- All scripts in `Assets/Scripts/**` were read. Values come from `.asset`, `.prefab` and `.unity` YAML. Script GUIDs were mapped through the `.cs.meta` files.
- Image formats were checked by their magic bytes.
- GUIDs that are not present in the repository were looked up in the built-in `com.unity.2d.sprite` package of a locally installed Unity **6000.4.3f1**. That install sits outside the reference folder and was only read. It is newer than the reference's 2021.3.21f1. Built-in package GUIDs are normally stable, but they were **not** verified against 2021.3.21f1 itself.
- Statements about runtime timing (races, coroutine interleaving) are derived from the code. They were not observed.

---

## 0. Verdict summary

| # | Reported defect | Verdict | Severity | Primary evidence |
|---|---|---|---|---|
| 1 | Hero purchase subtracts coins but does not save ownership | **Confirmed** | High | `Assets/Scripts/Main Menu/CharacterCard.cs:101-105`, `Assets/Scripts/ScriptableObjects/CharacterBlueprint.cs:9` |
| 2 | Book orbit-radius upgrades change data but not the orbit | **Confirmed** | Medium | `Assets/Scripts/Character/Abilities/BookAbility.cs:13,42` |
| 3 | Boomerang-throwing enemies have a melee timer that never advances | **Confirmed**. The melee attack is also blocked by a wrong layer mask | Medium | `Assets/Scripts/Monsters/BoomerangMonster.cs:11,54,57` |
| 4 | Enemy pool reuse creates another permanent center transform each time | **Confirmed** | Medium | `Assets/Scripts/Monsters/Monster.cs:78-80` |
| 5 | Spawn-direction weighting cancels its own weights | **Confirmed** | Medium | `Assets/Scripts/Monsters/EntityManager.cs:233-246` |
| 6 | Ranged enemies keep their previous attack state after respawning | **Confirmed**. Throwing enemies too; other timers also persist | Medium | `Assets/Scripts/Monsters/RangedMonster.cs:21-27`, `ThrowingMonster.cs:21-27` |
| 7 | Enemy cleanup increments player kill statistics | **Confirmed in code, latent in shipped content** (the only cleanup caller is commented out) | Low | `Assets/Scripts/Monsters/Monster.cs:172`, `EntityManager.cs:148-155`, `LevelManager.cs:83` |
| 8 | Thrown-weapon flight-time parameters are accepted and ignored | **Confirmed**. The computed `ThrowTime` is also wrong | Low-Medium | `Assets/Scripts/Throwables/Throwable.cs:44,53,138-147` |
| 9 | Projectiles damage again during destruction, or return to the pool twice | **Partially confirmed**: damage after expiry is confirmed; the double pool return is latent (masked) | Medium | `Assets/Scripts/Projectiles/Projectile.cs:63-124`, `ExplosiveProjectile.cs:23-66` |
| 10 | Boss telegraphs, shadows, direction indicators or area-effect sprites are missing | **Mostly refuted** as missing assets (they resolve to built-in 2D package shapes). **Partially confirmed**: the gravity-well disk and the look indicator are never shown, and one placeholder texture is missing | Low | see section 10 table |
| 11 | Image extensions do not match actual file formats | **Confirmed** (1 file: a WebP saved as `.png`) | Low-Medium | `Assets/Sprites/UI/PlayButton.png`, `Assets/Scenes/Game/Level 1.unity:1626` |
| 12 | Gameplay scenes require a previous menu selection and fail when opened directly | **Confirmed** | Medium | `Assets/Scripts/Character/Character.cs:74`, `Abilities/AbilityManager.cs:41` |
| 13 | UI initialization shows stale purchase text or incorrect prices | **Confirmed in code, masked in the shipped scene** | Low | `Assets/Scripts/Main Menu/CharacterCard.cs:55,66,124`, `Assets/Prefabs/UI/Character Card/Character Card.prefab:2579` |
| 14 | Editor-only code breaks a player build | **Refuted** (not reproducible from source) | n/a | `Assets/Scripts/Utilities/CharacterSetGenerator.cs:1,6,41`, `ProjectSettings/EditorBuildSettings.asset:7-13` |
| 15 | Closing one paused window resumes another paused state | **Confirmed in code**. Reachable through keyboard or gamepad UI navigation; pointer paths are masked by overlay order | Medium | `Assets/Scripts/UI/AbilitySelectionDialog.cs:76`, `UI/PauseMenu.cs:27-28`, `Gameplay/LevelManager.cs:102,110` |
| 16 | Repeated events pay out the same run more than once | **Confirmed in code** (no idempotency guard; reachable through #15 or a same-frame race) | Medium | `Assets/Scripts/Gameplay/LevelManager.cs:100-114` |

Section 17 lists additional defects found during this pass. The most serious are: the boomerang-monster melee layer mask, the boss charge speed scaling with distance, the off-by-one in `ComputeThrowTime`, books surviving player death, and the `-1` index crash paths caused by Unity's inclusive float `Random.Range`.

---

## 1. Hero purchase subtracts coins but fails to save ownership: CONFIRMED

**Evidence**

| Where | What |
|---|---|
| `Assets/Scripts/Main Menu/CharacterCard.cs:97-115` | `Selected()`: `int coinCount = PlayerPrefs.GetInt("Coins");` (101), `PlayerPrefs.SetInt("Coins", coinCount - characterBlueprint.cost);` (104), then `characterBlueprint.owned = true;` (105) |
| `Assets/Scripts/ScriptableObjects/CharacterBlueprint.cs:9-10` | `public bool owned = false;` / `public int cost = 999;` are fields on a **ScriptableObject asset** |
| Whole `Assets/Scripts` tree | The only PlayerPrefs key is `"Coins"` (CharacterCard.cs:101,104; LevelManager.cs:103-104,111-112; CoinDisplay.cs:14,19). No ownership key exists and `PlayerPrefs.Save()` is never called. |
| `Assets/Blueprints/Characters/Main Character Blueprint.asset:15-17` | `name: Blue`, `owned: 1`, `cost: 999` |
| `Assets/Blueprints/Characters/Test Character Blueprint 1.asset:15-17` | `name: Test`, `owned: 1`, `cost: 999` |
| `Assets/Blueprints/Characters/Test Character Blueprint 2.asset:15-17` | `name: Test`, `owned: 0`, `cost: 799` |
| `Assets/Scenes/Game/Main Menu.unity:1418-1421` | The CharacterSelector lists exactly these three blueprints (GUIDs 138b0858..., 02309cd8..., afa99349...) |

**Root cause.** Ownership is stored only by mutating a ScriptableObject in memory. In a player build, asset data reloads from its serialized value at every launch (`owned: 0` for Test Character 2). The coin deduction, however, persists in PlayerPrefs. In the Editor, the mutated asset survives play sessions and can be written back into the `.asset`. `Test Character Blueprint 1.asset` is `owned: 1` with the default `cost: 999`, which fits that history, but this cannot be proven.

**Impact.** In a build: buy Test Character 2 for 799, quit, relaunch. The 799 coins are gone and the hero is locked again. Coins are written with `SetInt` and never `Save()`d, so they depend on Unity's automatic flush (by default on application quit). A crash or killed process can lose them.

**Correct behaviour for a reimplementation.**
- Persist a set of owned hero IDs in the same save record as the coin balance.
- Write the deduction and the unlock as one atomic save, then flush.
- Treat the data-asset flag only as "unlocked by default". Effective ownership = `defaultUnlocked || savedOwned`.
- Never mutate shared data assets at runtime.

---

## 2. Book ("grimoire") orbit-radius upgrades do not change the orbit: CONFIRMED

**Evidence**

| Where | What |
|---|---|
| `Assets/Scripts/Character/Abilities/BookAbility.cs:13` | `[SerializeField] protected UpgradeableAOE radius;`. No other line in the class reads `radius`. |
| `BookAbility.cs:37-44` | `books[i].transform.localPosition = new Vector3(Mathf.Sin(theta + Time.time*speed.Value), Mathf.Cos(theta + Time.time * speed.Value), 0);` (42). This is a **unit circle**: the radius is always 1 local unit. Books are children of the player (`Instantiate(bookPrefab, playerCharacter.transform)`, :61). |
| `BookAbility.cs:23,31-35,53-57` | Only `projectileCount.OnChanged` is subscribed. `Upgrade()` only adds books. |
| `Assets/Scripts/Character/Abilities/Ability.cs:44-52` | Reflection registers every `IUpgradeableValue` field, including `radius`, with the AbilityManager. `Use()` calls `RegisterInUse()` (:69-72), which does `AOEUpgradeablesCount++` (`Assets/Scripts/Utilities/UpgradeableValues.cs:84-88`). |
| `UpgradeableValues.cs:46-50` | Each upgrade does `value *= (1+upgrade); OnChanged.Invoke();`. The data changes and the event fires, but nobody listens. |
| `Assets/Scripts/Character/Abilities/AOEUpgradeAbility.cs:5-10`, `FloatUpgradeAbility.cs:16-26`, `AbilityManager.cs:68-75` | The global "AOE" passive multiplies **all** registered `UpgradeableAOE`, including the book radius. `RequirementsMet` needs `AOEUpgradeablesCount > 0` (:8), so owning the Book alone makes the AOE passive appear in the offer pool even though it cannot affect books. |
| `Assets/Prefabs/Abilities/Proximity Abilities/Book Ability.prefab:73-105` | `projectileCount: value: 1, upgrades: 01000000010000000100000001000000` (int32 LE = [1,1,1,1]). `radius: value: 1.35, upgrades: 0.1 ×4`. `damage: value: 10, upgrades: 0.5, 0.33, 0.25, 1`. `knockback: value: 1, upgrades: 0.1 ×4`. `speed: value: 2, upgrades: 0.1 ×4` |
| `Assets/Prefabs/Abilities/Upgrade Abilities/AOE Upgrade Ability.prefab:69-74` | `upgrades: 0.15 ×5` |
| `Assets/Prefabs/Abilities/Proximity Abilities/Book.prefab:31,117` | Book `m_LocalScale: {x: 1.3, y: 1.3, z: 1}`, `rotationSpeed: 4` (sprite self-spin) |

Both the Book Ability and the AOE Upgrade Ability are in the Level 1 ability pool (`Assets/Blueprints/Levels/Level 1.asset`, `abilityPrefabs`). Test Character 1 starts with the Book.

**Root cause.** `Update()` hard-codes the orbit as a unit circle and never multiplies by `radius.Value`. The level-up card still advertises "AOE: +10%", generated by `UpgradeableFloat.GetUpgradeDescription`.

**Correct behaviour.**
- Orbit radius = `radius.Value`, read every frame or refreshed on `OnChanged`.
- Data-intended progression: 1.35, then 1.485, 1.6335, 1.79685, 1.976535 over Book levels 2-5, multiplied by 1.15 per AOE passive level.
- Integrate the angle (`angle += speed*dt`) instead of using `Time.time*speed`; see A6.

---

## 3. Boomerang-throwing enemies have a melee timer that never advances: CONFIRMED (plus a second, independent fault)

**Evidence**

| Where | What |
|---|---|
| `Assets/Scripts/Monsters/BoomerangMonster.cs:11` | `protected float timeSinceLastMeleeAttack;` |
| `BoomerangMonster.cs:52-59` | `if (((monsterBlueprint.targetLayer & (1 << col.collider.gameObject.layer)) != 0) && timeSinceLastMeleeAttack >= 1.0f/monsterBlueprint.atkspeed)` (54) → `playerCharacter.TakeDamage(monsterBlueprint.atk); timeSinceLastMeleeAttack = 0;` (56-57) |
| Whole class and its base `Monster` | Nothing increments the timer. For comparison: `MeleeMonster.cs:17-22` adds `Time.deltaTime` in Update, and `BossMonster.cs:29-33` does the same. |
| `Assets/Blueprints/Monsters/Boomerang/Boomerang Monster.asset` | `hp: 45` (16), `atk: 10` (17), `atkspeed: 2` (20) → threshold 0.5 s, never reached. Also `movespeed: 0.7` (21), `acceleration: 5` (22), `targetLayer m_Bits: 256` (45), `boomerangDamage: 5` (46), `boomerangAttackSpeed: 0.3` (47), `range: 2.5` (48), `throwRange: 3` (49), `throwTime: 1.2` (50) |

**Second fault: wrong layer.** The melee check uses `targetLayer` (`m_Bits: 256`, layer 8 "Player Full" per `ProjectSettings/TagManager.asset`). `OnCollisionStay2D` only fires for solid contacts. The player's solid collider sits on layer 9 "Player Legs": in `Assets/Scenes/Game/Level 1.unity`, the player object "角色" has layer 9 and a non-trigger CircleCollider2D `&856782956`. The layer-8 "Full Hitbox" is a **trigger** BoxCollider2D (`&571655682`). So even with a working timer, the mask never matches. MeleeMonster correctly uses `meleeLayer` 512 (layer 9).

**Related.**
- `BoomerangMonster.FixedUpdate` (:23-44) has **no `alive` guard**. During its death sequence of about 0.3 s it keeps steering and can throw a boomerang. Ranged and Throwing monsters guard with `if (alive)` at `RangedMonster.cs:32` and `ThrowingMonster.cs:32`.
- `timeSinceLastBoomerangAttack` is not reset in `Setup` (:15-21).

**Correct behaviour.**
- The melee timer advances by `dt` every tick (or use timestamps).
- Contact is checked against the player's body/contact layer.
- While touching, deal `atk` 10 every `1/atkspeed` = 0.5 s.
- No attacks or steering after death. All timers reset on spawn.

---

## 4. Enemy pool reuse creates another permanent center transform each time: CONFIRMED

**Evidence**
- `Assets/Scripts/Monsters/Monster.cs:78-80`, inside `Setup()`:
  - `centerTransform = (new GameObject("Center Transform")).transform;`
  - `centerTransform.SetParent(transform);`
  - `centerTransform.position = transform.position + (Vector3)monsterHitbox.offset;`
- `Setup()` runs on every pool reuse: `EntityManager.SpawnMonster`, `Assets/Scripts/Monsters/EntityManager.cs:195-201`, after `MonsterPool.Get()` in `Assets/Scripts/Gameplay/Pools/MonsterPool.cs:16-19`.
- The previous object is never destroyed (no `Destroy` of it anywhere). `OnReturnedToPool` only deactivates (`MonsterPool.cs:38-41`).

**Scale.** Level 1's spawn-rate keyframes (`Assets/Blueprints/Levels/Level 1.asset:60-76`, `levelTime: 600` at :15) integrate to about **2,134 regular spawns per full 600 s run**. That is the same number of "Center Transform" GameObjects created. All but the first per pooled instance are orphans. They pile up under reused monsters, costing memory and transform-hierarchy update time on every move. Boss abilities read `monster.CenterTransform` (the newest anchor), so behaviour still works; only the leak grows.

**Correct behaviour.** Create the center/aim anchor once (prefab child or `Awake`) and only reposition it in `Setup`. Pool reuse must allocate nothing.

---

## 5. Spawn-direction weighting cancels its own weights: CONFIRMED

**Evidence: `Assets/Scripts/Monsters/EntityManager.cs:229-272`**
- `sideWeights = { Dot(v̂, left), Dot(v̂, up), Dot(v̂, right), Dot(v̂, down) }` (233-239). For any unit `v̂ = (x, y)` this is `(-x, y, x, -y)`, so **ΣsideWeights = 0 for every direction**.
- `float extraWeight = sideWeights.Sum()/playerDirectionSpawnWeight;` (240), which is always `0`.
- Every side with weight `<= 0` is set to `extraWeight / badSideCount` = `0` (241-246).
- Cumulative selection follows (247-260). This function is used whenever `playerCharacter.Velocity != Vector2.zero` (:188).
- Scene values: `playerDirectionSpawnWeight: 5` (`Assets/Scenes/Game/Level 1.unity:13983`), `monsterSpawnBufferDistance: 0.5` (:13982).

**Actual behaviour while the player moves**

| Move direction (normalized) | Weights L/U/R/D after the code | Spawn probability |
|---|---|---|
| (1, 0) right | 0 / 0 / 1 / 0 | right edge 100% |
| (0.7071, 0.7071) up-right | 0 / 0.7071 / 0.7071 / 0 | up 50%, right 50% |
| (0.9, 0.436) | 0 / 0.436 / 0.9 / 0 | up 32.6%, right 67.4% |

Monsters never spawn behind or to the sides of a moving player, and the tuning value 5 has no effect.

**Crash edges in the same function.**
- Unity's float `Random.Range(0f, total)` can return `total` itself. Then no `rand < cumulative` test passes and `sideIndex` stays `-1`.
- If `playerDirectionSpawnWeight` were 0, `0/0` gives NaN weights with the same result.
- `-1 % 2 == 0` is false, so line 268-269 indexes `sideDirections[-1]` and throws IndexOutOfRangeException.

**Correct behaviour.** This is recommended, inferring the intent from the field name.
- `w_i = max(0, dot(v̂, side_i))`.
- Give each non-forward side `(Σw)/(k·n_nonforward)` with `k = playerDirectionSpawnWeight`. With k = 5: forward sides about 83.3%, the others about 16.7% combined.
- When the player is idle, use a uniform side.
- Pick with a guaranteed fallback (last positive index) and guard `total <= 0`.

---

## 6. Ranged enemies keep their previous attack state after respawning: CONFIRMED

**Evidence**

| Where | What |
|---|---|
| `Assets/Scripts/Monsters/RangedMonster.cs:16-19` | `timeSinceLastAttack`, `state`, `outOfRangeTime`, `projectileIndex` |
| `RangedMonster.cs:21-27` (`Setup`) | Resets only `outOfRangeTime = 0;` (26). `state` and `timeSinceLastAttack` survive pooling. |
| `RangedMonster.cs:37-71` | `Walking` applies acceleration; `Shooting` applies **no** movement, fires when `timeSinceLastAttack >= 1/atkspeed`, and returns to `Walking` only after `outOfRangeTime > timeAllowedOutsideRange` |
| `Assets/Scripts/Monsters/ThrowingMonster.cs:16-27,37-70` | Identical pattern; `Setup` also resets only `outOfRangeTime` |
| `Assets/Scripts/Monsters/Monster.cs:70-72,86` | Base `Setup` restarts the **walk animation** and stops coroutines, but never touches subclass state |
| `Assets/Blueprints/Monsters/Ranged/射擊小兵.asset` | `hp: 25` (16), `atk: 4` (17), `atkspeed: 0.5` (20), `movespeed: 0.9` (21), `projectileSpeed: 3` (49), `range: 2` (50), `timeAllowedOutsideRange: 2` (51) |
| `Assets/Blueprints/Monsters/Throwing/Gravity Monster.asset` | `atkspeed: 0.3` (20), `range: 3.25` (43), `timeAllowedOutsideRange: 1` (44) |

**Scenario.** These enemies are usually killed while in `Shooting`, because they stop within 2 units to fire. The recycled instance then appears off-screen still in `Shooting`. It stands still while playing the walk animation, fires from off-screen once the carried-over timer crosses 2 s, and only starts walking after more than 2 s out of range (more than 1 s for the Gravity monster).

The same stale-timer class affects `MeleeMonster.timeSinceLastAttack` (`MeleeMonster.cs:9`, not reset in `Setup` :11-15) and `BoomerangMonster.timeSinceLastBoomerangAttack`.

**Correct behaviour.** `Setup`/`OnSpawn` resets every per-life field: `state = Walking`, attack timers to 0 (or a configured first-shot delay), `outOfRangeTime = 0`, and the animation matching the state.

---

## 7. Enemy cleanup increments player kill statistics: CONFIRMED IN CODE, LATENT IN SHIPPED CONTENT

**Evidence**
- `Assets/Scripts/Monsters/Monster.cs:132`: `Killed(bool killedByPlayer = true)`. Loot is correctly gated by `if (killedByPlayer) DropLoot();` (140-141).
- `Monster.cs:170-172`: `OnKilled.Invoke(this); OnKilled.RemoveAllListeners(); entityManager.DespawnMonster(monsterIndex, this, true);`. The `true` is hard-coded, so the parameter is ignored.
- `Assets/Scripts/Monsters/EntityManager.cs:203-211`: `if (killedByPlayer) statsManager.IncrementMonstersKilled();`, which feeds the "enemies routed" stat (`Assets/Scripts/UI/GameOverDialog.cs:21`).
- The cleanup caller is `EntityManager.KillAllMonsters()` (`EntityManager.cs:148-155`, `StartCoroutine(monster.Killed(false))`, bosses excluded). Its only call site is **commented out**: `Assets/Scripts/Gameplay/LevelManager.cs:83` `//entityManager.KillAllMonsters();`. So the shipped game never reaches the bug.

**Other side effects on the non-player path.**
- `ThrowingMonster.Killed` (`ThrowingMonster.cs:83-87`) still launches its gravity-well throwable.
- All `OnKilled` listeners fire for removals the player did not cause: `DaggerAbility.cs:18`, `GarlicAbility.cs:80`, and the final-boss `LevelPassed` hook at `LevelManager.cs:86`.

**Correct behaviour.** Pass `killedByPlayer` through to despawn. A cleanup or recycle must be silent: no kill count, no loot, no death-throw attacks, and no "killed" event (raise a separate "despawned" event if needed).

---

## 8. Thrown-weapon flight-time parameters are accepted and ignored: CONFIRMED

**Evidence**

| Where | What |
|---|---|
| `Assets/Scripts/Throwables/Throwable.cs:44` | `Setup(int throwableIndex, Vector2 position, float damage, float knockback, float timeInAir, LayerMask targetLayer)`. `timeInAir` is never read. |
| `Throwable.cs:53` | `throwTime = ComputeThrowTime();`, derived only from prefab fields |
| `Assets/Scripts/Monsters/EntityManager.cs:408,411` | `SpawnThrowable(..., float speed, ...)` names the same parameter `speed` and forwards it as `timeInAir` |
| Callers | `ThrowableAbility.cs:50` passes `0`; `GrenadeThrowableAbility.cs:13` passes `0`; `MolotovAbility.cs:15` passes `0`; `ThrowingMonster.cs:78` passes `-909` (magic number); `GrenadeBossAbility.cs:14` declares `protected float timeInAir;`, never assigns it, and passes it (0) at :50 |
| Real flight driver | Prefab fields `maxDistance`, `maxBounceCount`, `throwHeight`, `bounciness`, `delayTime` (`Throwable.cs:11-16`), integrated in `ThrowRoutine` (:66-124) with `PhysicsConstants.g = 9.8` (`Assets/Scripts/Utilities/PhysicsConstants.cs:3`) |

**Throwable prefab values**

| Prefab | Lines | maxDistance | maxBounceCount | throwHeight | bounciness | delayTime | Used by |
|---|---|---|---|---|---|---|---|
| `Assets/Prefabs/Projectiles/Throwables/Boss Grenade.prefab` | 152-156 | 5 | 3 | 1 | 0.7 | 0.3 | Grenade Boss Ability (Final Boss) |
| `Player Grenade.prefab` | 152-156 | 5 | 3 | 1 | 0.7 | 0.3 | Grenade Ability |
| `Gravity Well.prefab` | 10002-10006 | 5 | 4 | 1 | 0.5 | 0.5 | Gravity (throwing) monster |
| `Molotov.prefab` | 5181-5185 | 3 | 1 | 1 | 0.5 | 0 | Molotov Ability |

**The exposed `ThrowTime` is also wrong.** This is a separate defect, listed as A4 in section 17. `ComputeThrowTime()` (:138-147) sums `bounciness^i · 2·vy/g` for **i = 1..maxBounceCount**. `ThrowRoutine` actually flies arcs **i = 0..maxBounceCount-1**: it breaks at `bounceCount >= maxBounceCount` (:94-95). So `ThrowTime = bounciness × real airborne time`, and it ignores `delayTime`. Enemy target leading uses it: `ThrowingMonster.cs:79` and `GrenadeBossAbility.cs:52` do `target += playerVelocity * ThrowTime`. Analytic values, with `vy = sqrt(2·9.8·1) = 4.42719` and first arc `T0 = 2·vy/g = 0.903508 s`:

| Throwable | ThrowTime (code) | Real airborne | Detonation (airborne + delayTime) |
|---|---|---|---|
| Boss/Player Grenade (3, 0.7) | 1.385078 s | 1.978682 s | ≈ 2.278682 s |
| Gravity Well (4, 0.5) | 0.847039 s | 1.694077 s | ≈ 2.194077 s |
| Molotov (1, 0.5) | 0.451754 s | 0.903508 s | 0.903508 s |

The Euler integration is frame-rate dependent, so real values vary slightly.

**Correct behaviour.** Either drop the parameter, or honour it by solving the arc for the requested time. Expose a `ThrowTime` that equals the real time to impact or detonation, and use that for leading.

---

## 9. Projectiles damage again during destruction or return to their pool twice: PARTIALLY CONFIRMED

**Evidence: base `Projectile`, `Assets/Scripts/Projectiles/Projectile.cs`**
- `Move()` (63-81) ends with `HitNothing()` (80) when distance, time or speed runs out, and **does not disable `col`**.
- `HitNothing()` calls `DestroyProjectile()` (90-98), which runs `DestroyProjectileAnimation()` (100-107). That hides the sprite, plays the particles, waits `destructionParticleSystem.main.duration`, then calls `DespawnProjectile`. The trigger collider **stays enabled** throughout.
- `CollisionCheck()` (109-124) has no "already consumed" guard. On contact it disables the collider (113) and calls `HitDamageable` (83-88), which deals damage and starts a **second** destroy coroutine.

**Evidence: `Assets/Scripts/Projectiles/ExplosiveProjectile.cs`**
- Both `HitDamageable` and `HitNothing` (23-33) start a **new** `Explosion()` coroutine.
- Each explosion (35-66) damages everything it overlaps with its own fresh `damagedColliders` dictionary, then despawns (65).

**Live invisible-collider window after natural expiry**

| Projectile (used by) | Window | Source |
|---|---|---|
| Bullet (ranged monster), Player Bullet (Small) (Machine Gun), Player Bullet (Medium) (player grenade fragments), Shotgun Pellet (boss shotgun and boss grenade fragments), Shuriken | **0.3 s** | nested `Bullet Destruction` `lengthInSec` override `value: 0.3` (`Bullet.prefab:357-358`, `Player Bullet (Small).prefab:357-358`, `Player Bullet (Medium).prefab:357-358`, `Shotgun Pellet.prefab:357-358`, `Shuriken.prefab:273-274`) |
| Bazooka Projectile (Bazooka Gun, Test Character 1's starting kit) | **about 1.0 s** (`explosionDuration: 0.5` at `Bazooka Projectile.prefab:9975`, plus an extra wait up to particle `lengthInSec` override `1` at :10093-10094) | `ExplosiveProjectile.cs:58-63` |

Shotgun Pellet and Player Bullet (Medium) have `maxDistance: 4` and `airResistance: 5` (`Shotgun Pellet.prefab:152-155`). They stop mid-field (speed 4 reaches 0 after 0.8 s, at 1.6 units) and then sit invisible with an active trigger for 0.3 s. **Walking into an invisible pellet deals full damage.** An expired Bazooka rocket can be re-triggered and deal a **second full explosion**.

**Double pool return.** The second coroutine does call `DespawnProjectile` a second time. In the shipped code, the first `Release()` deactivates the GameObject (`Assets/Scripts/Gameplay/Pools/ProjectilePool.cs:38-41`), which stops the still-pending coroutine on the same object. So `ObjectPool`'s `collectionCheck` exception (`collectionCheck = true`, `Pool.cs:10`) is not reached. This is latent: it is masked only by coroutine teardown on deactivation.

**Same-step multi-overlap.** If one physics step reports two targets, nothing stops `CollisionCheck` from running twice and damaging both. Whether the engine delivers the second buffered callback after `col.enabled = false` was not verified.

**Correct behaviour.**
- A projectile has one terminal state: hit or expired.
- On entering it, immediately disable collision and set `consumed = true`; ignore any later contact.
- Release to the pool exactly once per spawn. Use an idempotent release keyed by a spawn-generation token.
- Destruction visuals must never deal damage.

---

## 10. Boss telegraphs, shadows, direction indicators or area-effect sprites missing: MOSTLY REFUTED, PARTIALLY CONFIRMED

None of these sprite textures are in the repository. Three of the four GUIDs resolve to Unity's **built-in `com.unity.2d.sprite` default shapes**. That package is installed: `Packages/packages-lock.json:52-57`, version `1.0.0`, `"source": "builtin"`, a dependency of `com.unity.feature.2d`. GUIDs and sprite internal IDs match exactly in the local Unity 6000.4.3f1 copy of the package. Inside Unity these references are therefore **not missing**.

| Visual | Object / field | Sprite reference | Resolves to | Actually shown? |
|---|---|---|---|---|
| Boss charge telegraph | `Assets/Prefabs/Monsters/Boss Abilities/Charge Boss Ability.prefab` "Charge Indicator" SpriteRenderer (block :35, sprite :76, `m_Enabled: 0` :42, transform `m_LocalScale: {x: 1, y: 0.2, z: 1}` :29); field `chargeIndicator` :132 | `{fileID: 7482667652216324306, guid: 311925a002f4447b3a28927169b83ea6}` | built-in `.../DefaultAssets/Textures/v2/Square.png` (internalID 7482667652216324306) | Yes. Enabled by `ChargeBossAbility.cs:59-82` |
| Bomb screen flash | `Assets/Scenes/Game/Level 1.unity` "Flash" SR `&1892598812` = `EntityManager.flashSpriteRenderer` (:13999), sprite at :19874 | same Square | built-in Square | Yes (`EntityManager.cs:157-168`) |
| Monster shadows | "Shadow" SR in Default Melee (:76), Ranged (:107), Boomerang (:107), Throwing (:107), Boss (:4888) Monster prefabs | `{fileID: -2413806693520163455, guid: a86470a33a6bf42c4b3595704624658b}` | built-in `Textures/v2/Circle.png` | Yes |
| Player shadow | Level 1 "Circle" SR (sprite :8734) | v2 Circle | built-in | Yes |
| Molotov fire disk | `Molotov.prefab` "Fire" SR (:5090) | v2 Circle | built-in | Yes (`MolotovThrowable.cs:31`) |
| **Gravity-well disk** | `Gravity Well.prefab` "Well" SR (block :4943, sprite :4984) | v2 Circle | built-in | **No.** The SR has `m_Enabled: 0` (:4950) and nothing enables it. `GravityThrowable.cs:23` only activates the GameObject (`m_IsActive: 0` :4925), so only the particles show. |
| **Look-direction indicator** | Level 1 "Look Direction Indicator" SR (block :631, sprite :672); `Character.lookIndicator` (:2820), `lookIndicatorRadius: 0.5` (:2821) | `{fileID: -2413806693520163455, guid: ebe73ca9363db456bacf42c025bb4847}` | built-in `Textures/Circle.png` (v1) | **No.** The GameObject has `m_IsActive: 0` (:615) and is never activated. `Character.cs:111` only moves it. |
| Placeholder sprites | "Sprite / Hitbox" SR in Default Ranged, Boomerang and Throwing prefabs (:192, fileID 406707250); `Ability Card.prefab:885` (fileID -717459884) | guid `b641e7726ee744a76996893918a3166b` | **Unresolved**: not in the repo and not in the built-in 2D package | Overwritten at runtime (`Monster.cs:70` via `SpriteAnimator.Init`; `AbilityCard.cs:50`), so no visible effect |
| Exp-gem pickup sound | `Assets/Prefabs/Exp Gem/經驗球.prefab:60` (`collectedAudio.clip`, a stale serialized field no longer in code), :198 (AudioSource mixer group) | guids `1cc34cd39f4e34929ae51c22b318d5d5`, `26be8b92935b94cbfac347da6aae8252` | **Unresolved** | No current code plays audio |

There is no grenade landing marker in code for any thrower. The Boss Grenade has only its own drop shadow, whose sprite resolves.

**Correct behaviour.** For a non-Unity or re-themed build, author primitive white shapes and tint them in code. Reference values:
- Charge line: grows over `chargeUpTime: 0.4` to `chargeDistance: 5`, thickness via y-scale `0.2`. Colour `defaultColor {1,1,1,1}`, then a warning/default/warning flash of `chargeDelay/3` each (`chargeDelay: 0.5`, warning `{r: 1, g: 0.2028302, b: 0.2028302, a: 1}`). Prefab lines :132-140.
- Monster shadows: black, `a: 0.4627451` (Melee Shadow), scale `0.4 × 0.1`.
- Player shadow: black, `a: 0.2901961`.
- Gravity disk: `{r: 0.58035755, g: 0.21960784, b: 0.90588236, a: 0.50980395}`.
- Fire disk: `{r: 0.9056604, g: 0.43780375, b: 0.21787111, a: 0.50980395}`.
- Decide deliberately whether the gravity disk and the look indicator should be visible. Both are invisible in the reference.

---

## 11. Image extensions do not match actual file formats: CONFIRMED (one file)

**Evidence**
- All 58 images under `Assets/` were checked by signature: 57 `.png` and 1 `.jpeg` (`Assets/Textures/Noise/PerlinNoise512.jpeg`, a real JPEG).
- **One mismatch:** `Assets/Sprites/UI/PlayButton.png` is 1,138 bytes with header `RIFF....WEBPVP8L`, i.e. **lossless WebP**.
- Its meta (`PlayButton.png.meta:2`, guid `781ae4cff7ef64699a1a57ccc7a420cc`, `textureType: 8` sprite) is referenced only as `PauseMenu.playSprite` (`Assets/Scenes/Game/Level 1.unity:1626`). The paired `pauseSprite` (:1625) is a genuine PNG (`Assets/Sprites/UI/PauseButton.png`).
- Unity 2021.3 does not import WebP, so the texture import fails and `playSprite` is null. `PauseMenu.cs:22` then assigns it when pausing, and the pause button renders as a plain untextured rectangle while paused.

**Correct behaviour.** Ship genuine PNGs, and validate format by signature in the asset pipeline or CI.

---

## 12. Gameplay scene requires a previous menu selection and fails when opened directly: CONFIRMED

**Evidence**
- The only cross-scene hand-off is a static property: `Assets/Scripts/Main Menu/CrossSceneData.cs:5`. It is set only in `CharacterSelector.StartGame` (`CharacterSelector.cs:32`, followed by `SceneManager.LoadScene(1)` at :33).
- `Assets/Scripts/Character/Character.cs:74` (`Awake`): `characterBlueprint = CrossSceneData.CharacterBlueprint;`, which is null when Level 1 is opened directly.
- `LevelManager.Start → Init` (`Assets/Scripts/Gameplay/LevelManager.cs:48-51,24-45`):
  - `entityManager.Init` succeeds.
  - `abilityManager.Init` throws NullReferenceException at `AbilityManager.cs:41` (`playerCharacter.Blueprint.startingAbilities`). The rest of `Init` never runs: dialog, character and background setup, the death hook, initial gems and chest.
- Afterwards, every frame:
  - `Character.FixedUpdate` NRE at `Character.cs:122` (`characterBlueprint.acceleration`).
  - `InfiniteBackground.Update` NRE at `InfiniteBackground.cs:52` (`playerTransform` null).
  - Any hit on the player NREs at `Character.cs:189` (`armor` null).
  - `LevelManager.Update` keeps spawning monsters regardless.
- Build list: index 0 `Main Menu.unity`, index 1 `Level 1.unity` (`ProjectSettings/EditorBuildSettings.asset:8-13`).

**Correct behaviour.** The gameplay scene must self-bootstrap with a default hero (a serialized fallback) when no selection exists. Keep the selection in the save or in a bootstrap service rather than in a static set only by the menu.

---

## 13. UI initialization shows stale purchase text or incorrect prices: CONFIRMED IN CODE, MASKED IN THE SHIPPED SCENE

**Evidence**
- `Assets/Scripts/Main Menu/CharacterCard.cs:55` calls `UpdateButtonText();` **before** `initialized = true;` (:66). The guard `if (!initialized) return;` (:124) therefore turns `Init`'s label update into a no-op.
- After that, the label is only written by the `buyLocalization.StringChanged` handler (subscribed in `OnEnable`, :32-35, handler :117-120) or after a purchase (:106).
- The prefab placeholder is `Assets/Prefabs/UI/Character Card/Character Card.prefab:2579`, `m_text: "\u8CFC\u8CB7 ($999)"` ("購買 ($999)"), on "Buy/Select Button/Text (TMP)". That component, `&1436705786153459664`, is `buttonText` (:250).
- The button **colour** is set correctly in `Init` (:56: `selectColor {0, 0.6901961, 0.39215687, 1}` / `buyColor {0.8509804, 0.1764706, 0.14117648, 1}`, prefab :270-271).

**Why the shipped menu mostly hides it.**
- The selector ("Character Tiles") lives under the "Dialog Box (Character Selection)" prefab instance (`Assets/Scenes/Game/Main Menu.unity:2978`). Its root is overridden to `m_IsActive: 0` (:3125-3131). Cards are instantiated inactive in `MainMenu.Start`, so their `OnEnable` runs later, when the dialog opens. That is after `Init`, so the handler fires with `initialized == true` and writes the right text.
- What remains: a brief placeholder flash if the string table is still loading on first open.
- If cards are active at `Init` time (any layout where they are visible immediately), the label stays "購買 ($999)". That is the wrong price for the 799 hero, "Buy" for owned heroes, and Chinese in every locale. The colour still says "select".
- Also cosmetic: a `$` glyph is hard-coded (:132) although the currency is coins.

**Correct behaviour.** Render the label from current state as the last step of initialization and again on locale change, for both the buy and select strings. Format the price with the coin currency.

---

## 14. Editor-only code breaks a player build: REFUTED (not reproducible from source)

**Evidence**
- The only `UnityEditor` usage outside `Assets/Editor/` is `Assets/Scripts/Utilities/CharacterSetGenerator.cs`. The whole file is wrapped in `#if UNITY_EDITOR` (:1) ... `#endif` (:41); its `using UnityEditor.Localization;` is at :6.
- That MonoBehaviour is used only in `Assets/Scenes/Character Set Generation/Character Set Generation.unity`, which is **not** in the build list (`ProjectSettings/EditorBuildSettings.asset:7-13` lists only Main Menu and Level 1).
- `Assets/Editor/Scripts/LootDrawer.cs`, `EnumDataContainerDrawer.cs` and `LootTableDrawer.cs` (fully commented) sit in an `Editor` folder. There are no `.asmdef` files, so they compile into the editor-only predefined assembly.
- No other runtime file references `UnityEditor` types, `[MenuItem]`, `AssetDatabase` and so on. `activeInputHandler: 2` (Both, `ProjectSettings/ProjectSettings.asset:920`), so the legacy `Input.*` calls (`EscapeToQuit.cs:16`, `TouchJoystick.cs:47`) are also safe.

**Residual risks (not build breakers).**
- If "Character Set Generation" were added to the build, its component would become a "missing script" warning.
- Many runtime calls use synchronous localization (`GetLocalizedString()` in `Ability.cs:27-35`, `AbilityCard.cs:45`, `GameOverDialog.cs:19`, `UpgradeableValues.cs:61-167`). Synchronous completion is not supported on WebGL. This was not verified, and it is a platform concern rather than editor-only code.
- A build was not attempted (forbidden).

**Correct behaviour.** Keep editor tooling in editor-only assemblies. If an editor-only MonoBehaviour must exist, keep its scene out of builds.

---

## 15. Closing one paused window resumes another paused state: CONFIRMED IN CODE

**Every writer of `Time.timeScale`.** There is no pause owner, counter or stack.

| Writer | Sets | Coordination |
|---|---|---|
| `Assets/Scripts/UI/PauseMenu.cs:20-21` / `:27-28` | 0 on pause / **1 on unpause** | Skipped only if `timeIsFrozen` (:12,14) |
| `Assets/Scripts/UI/AbilitySelectionDialog.cs:34` / `:76` | 0 on open / **1 on close** | Sets `pauseMenu.TimeIsFrozen = true/false` (:35/:77); **ignores whether PauseMenu is `paused`** |
| `Assets/Scripts/Gameplay/LevelManager.cs:102` (GameOver), `:110` (LevelPassed) | 0 | Does **not** set `TimeIsFrozen`, so PauseMenu can unfreeze it |
| `LevelManager.cs:118` (Restart), `:124` (ReturnToMainMenu) | 1 | (reloads the scene) |

**Defective paths.**
- (a) `AbilitySelectionDialog.Close()` sets 1 while the Pause Menu is still open, so the game runs under the pause overlay.
- (b) Unpausing the Pause Menu after GameOver or LevelPassed sets 1, so the game resumes behind the game-over dialog. This also enables #16.

**Reachability in the shipped UI.**
- Safe Area child order (`Assets/Scenes/Game/Level 1.unity:7875-7883`): … Ability Selection Dialog, Pause Menu, **Play/Pause Button**, Game Over Dialog (last, on top).
- Pointer input is masked. The Pause Menu's full-screen "Background" (anchors 0..1 at :1444-1445, `m_SizeDelta: {x: 240, y: 240}` :1447, `m_RaycastTarget: 1` :1463) covers the ability cards. The Game Over Dialog root is a full-screen Image (`Assets/Prefabs/UI/Game Over Dialog.prefab:1686-1687`, `m_Color` alpha `0.49019608` :1712, `m_RaycastTarget: 1` :1713) covering the pause button.
- Keyboard and gamepad navigation are **not** masked by raycast blockers. The EventSystem has `m_sendNavigationEvents: 1` (:521) with a StandaloneInputModule (Horizontal/Vertical/Submit, from :497).
  - After the pause button has been clicked (it becomes selected), navigating to an ability card behind the Pause Menu and pressing Submit runs `AbilityCard.Selected → Close()`, which resumes time while paused.
  - Pressing Submit twice on the still-selected pause button during the game-over dialog resumes the game.

**Correct behaviour.** Use a single pause service with a reference-counted or stacked set of pause reasons: menu, level-up, game-over. `timeScale` is 1 only when the set is empty, and game-over is a terminal reason that nothing else can clear. UI behind a modal must not receive navigation or submit.

---

## 16. Repeated events pay out the same run more than once: CONFIRMED IN CODE

**Evidence**
- `Assets/Scripts/Gameplay/LevelManager.cs:100-106` (`GameOver`, hooked to `playerCharacter.OnDeath` at :36) and `:108-114` (`LevelPassed`, hooked to `finalBoss.OnKilled` at :86).
- Each one independently runs `PlayerPrefs.SetInt("Coins", PlayerPrefs.GetInt("Coins") + statsManager.CoinsGained)` and opens the dialog.
- There is no "run settled" flag; StatsManager is never reset or locked.
- Each event fires at most once by itself:
  - `Character.TakeDamage` → `DeathAnimation` sets `alive = false` at once (`Character.cs:186,199-201,220`).
  - `Monster.Killed` invokes `OnKilled` and then `RemoveAllListeners` (`Monster.cs:170-171`).
- **Both can fire in one run:**
  1. Whichever finishes first sets `timeScale = 0`, which freezes the other's coroutine: the player death takes about 1.5 s (`Character.cs:227-240`), the boss death about 0.3 s (`Monster.cs:148-157`; death particles `lengthInSec: 0.3`, `Assets/Prefabs/Monsters/Monster Death Particles.prefab:44`). Any later `timeScale = 1` (#15 path b) resumes the frozen coroutine, so the second payout happens and the dialog flips between "passed" and "lost".
  2. Both coroutines can also complete in the **same frame**. Damage keeps flowing during the player's death animation: projectiles in flight, and books that survive death (A5). In that case both run before the freeze matters.
- Even without a double payout, the outcome is not atomic. A boss killed by surviving books during the player's death animation yields "Level Passed" with a dead hero.

**Correct behaviour.** A single end-of-run state machine with states Running → Won or Lost, entered exactly once. The first terminal event wins and later ones are ignored. Pay out once, in the same transaction that marks the run settled, and persist (flush) immediately.

---

## 17. Additional defects found (not in the list)

### 17.1 More serious

| ID | Defect | Evidence | Correct behaviour |
|---|---|---|---|
| A1 | Boomerang-monster melee checks `targetLayer` (Player Full, layer 8, a trigger) in `OnCollisionStay2D`, which only reports the solid Player Legs collider (layer 9). The mask can never match. | `BoomerangMonster.cs:54`; `Boomerang Monster.asset:43-45` (`m_Bits: 256`); Level 1 colliders `&856782956` (solid, layer 9) and `&571655682` (trigger, layer 8) | Check melee against the body/contact layer (as `MeleeMonster` does with `meleeLayer` 512) |
| A2 | Boomerang monster keeps moving and throwing while dying (no `alive` guard) | `BoomerangMonster.cs:23-44` vs `RangedMonster.cs:32`, `ThrowingMonster.cs:32` | Dead enemies stop all behaviour |
| A3 | Boss charge dash: `direction` is the **unnormalized** boss-to-player vector, so dash acceleration is proportional to the distance (`Δv/s = |d|·chargeSpeed·acceleration = |d|·6·5`). The telegraph always draws a fixed 5-unit line, and the dash stops after `chargeDistance·chargeCutoff = 3.5` units or 2 s. Most likely unintended. | `ChargeBossAbility.cs:61,64,91`; `BossMonster.cs:41-44`; `Charge Boss Ability.prefab:135-140` (`chargeUpTime: 0.4`, `chargeDelay: 0.5`, `chargeCooldown: 1`, `chargeDistance: 5`, `chargeSpeed: 6`, `chargeCutoff: 0.7`); `Final Boss.asset` `acceleration: 5` | Normalize the direction; dash at a fixed speed along the telegraphed line |
| A4 | `Throwable.ComputeThrowTime` is off by one exponent (sums i = 1..N instead of 0..N-1) and omits `delayTime`, so enemy grenade and gravity-well leading undershoots (table in section 8) | `Throwable.cs:138-147` vs `:66-124`; used at `ThrowingMonster.cs:79`, `GrenadeBossAbility.cs:52` | Return the real time to detonation |
| A5 | **Books survive the player's death and keep dealing damage.** They are parented to the player, but death destroys only the ability GameObjects, and `Book.OnTriggerEnter2D` still calls the destroyed `BookAbility.Damage`. They can kill the final boss during the 1.5 s death animation (triggering LevelPassed with a dead hero, and the #16 race). | `BookAbility.cs:61`; `AbilityManager.cs:137-143`; `Character.cs:223`; `Book.cs:24-30` | Parent orbiters to the ability, or destroy them with it; stop all player damage sources on death |
| A6 | Book orbit phase jumps whenever rotation speed is upgraded, because the angle is `θ + Time.time·speed`. At t = 300 s a +0.2 change jumps 60 rad. | `BookAbility.cs:41-42` | Integrate `angle += speed·dt` |
| A7 | Unity's inclusive float `Random.Range` can produce index `-1`. (1) Spawn side, `EntityManager.cs:249-270`: IndexOutOfRange. (2) `AbilityManager.PullAbility` (`:185-197`) returns null, giving an NRE at `AbilityCard.cs:50`. (3) `MonsterSpawnTable.SelectMonster` returns -1 (`MonsterSpawnTable.cs:64-75`), giving a KeyNotFoundException at `LevelManager.cs:68`. Each case has very low probability per call but is called thousands of times per run. (`BossMonster.Act` handles -1, `:67-71`.) | as listed | Weighted pick with `rand < total` (exclusive) or a last-valid fallback |

### 17.2 Lower severity, latent, or data quirks

| ID | Defect | Evidence |
|---|---|---|
| A8 | Only `miniBosses[0]` is ever spawned, and the mini-boss's own `bossPrefab` is ignored (it is spawned from the final-boss pool). Level 1 uses the same prefab for both, so this is latent. | `LevelManager.cs:75-79`; `EntityManager.cs:87-94`; `Level 1.asset:52-58` (`spawnTime: 300`) |
| A9 | Monster spawning is capped at one per frame (`if` plus `Mathf.Repeat`), so the effective rate is `min(rate, fps)` | `LevelManager.cs:65-72` |
| A10 | A re-entrant `AbilitySelectionDialog.Open()` (chest ability plus level-up in the same frame) overwrites `displayedAbilities` without returning them, permanently dropping those abilities from the pools | `AbilitySelectionDialog.cs:39,74`; `AbilityManager.cs:80-120`; `Chest.cs:69-70`; `Character.cs:157-171` |
| A11 | After the player's death, a Dagger bleed `OnKilled` delegate calls `StopCoroutine` on the destroyed `DaggerAbility`. This likely throws inside `Monster.Killed` before `DespawnMonster`, leaving a "ghost" monster (post-death only; the exception behaviour was not verified). | `DaggerAbility.cs:18,35-38`; `Monster.cs:170-172` |
| A12 | Gravity monster has `acceleration: 0`, so drag = 0 (`Monster.cs:83`) and knockback × `sqrt(0)` = 0 (`Monster.cs:102,114`). It never walks, ignores knockback, and glides undamped if shoved. The design intent is ambiguous. | `Gravity Monster.asset:22` |
| A13 | Default Chest loot: Health has `dropChance: 1` before Bomb `0.43`, so the cumulative total passes 1 and **Bomb can never drop**. The effective table is 25% coin bag (50), 12% red potion, 11% magnet, 52% health. | `Assets/Blueprints/Chests/Default Chest.asset` `lootTable`; `LootTable.cs:58-78` |
| A14 | `EscapeToQuit` calls `DontDestroyOnLoad` on a Main-Menu object, which duplicates every time the menu loads | `EscapeToQuit.cs:9-12`; present in `Main Menu.unity` |
| A15 | Exp-gem trail not cleared on reuse (`emitting` toggled, no `Clear()`), giving a streak from the previous position | `ExpGem.cs:33-35` |
| A16 | `Projectile.CollisionCheck` dereferences `collider.transform.parent` and NREs on any root-level collider in the target mask (latent with the current layers) | `Projectile.cs:115` |
| A17 | Runtime writes to shared material assets (death wipe, background), which dirty `.mat` files in the Editor; same class as #1 | `Character.cs:221,230-236`; `InfiniteBackground.cs:30-34` |
| A18 | Ranged monsters stop updating the spatial grid while shooting, so grid-targeted weapons can miss knocked-back shooters (Molotov `MolotovAbility.cs:18`, boomerangs `BoomerangAbility.cs:55`, Bazooka `BazookaGunAbility.cs:45`) | `RangedMonster.cs:51-70` (UpdateClient only at :41) |
| A19 | Cosmetic: both test heroes are named `Test`; the price uses `$`; game-over damage stats print raw floats | `Test Character Blueprint 1.asset:15`, `2.asset:15`; `CharacterCard.cs:132`; `GameOverDialog.cs:22-23` |

### 17.3 Behaviour pitfalls a reimplementation should reproduce deliberately (not necessarily defects)

- **Top speed is `movespeed²`, not `movespeed`.** Drag is set to `acceleration / spd²` (`Monster.cs:82-83`, with spd randomized ±0.1; player in `Character.cs:257-260`). Box2D linear damping gives terminal speed `acceleration / drag = spd²`.
  - Main character: `movespeed: 1.15` → about 1.3225 u/s.
  - The hero card shows `movespeed/1.15·100 %` (`CharacterCard.cs:53`), a linear figure that disagrees with the squared real ratio (Test hero `movespeed: 1` shows 87% but reaches about 75.6%).
- Knockback is scaled by `sqrt(drag)`: `Monster.cs:102,114`, `Character.cs:181,197`.
- Spatial grid: `gridSize: {x: 10, y: 10}`, `gridDimensions: {x: 10, y: 10}` (`Level 1.unity:13997-13998`). `GetCellIndex` scales by `dimensions-1` and clamps everything outside the bounds into the edge cells (`SpatialHashGrid.cs:214-223`). Queries stay correct because of the distance filter (:109), but edge cells get crowded.

---

## Appendix A: resolution of GUIDs not found in the repository

55 referenced GUIDs have no `.meta` in `Assets/` or `Packages/` (package sources are not committed):
- 2 are Unity built-in resources (`0000000000000000e000000000000000`, `...f000...`).
- 47 appear only as `m_Script` references. These are package MonoBehaviours (uGUI, TextMeshPro, Input System, Localization, Addressables, Adaptive Performance) and are expected to be absent.
- 6 are asset references:

| GUID | fileID(s) | Referenced by | Resolution |
|---|---|---|---|
| `311925a002f4447b3a28927169b83ea6` | 7482667652216324306 | Charge Indicator, Flash | built-in 2D sprite `Textures/v2/Square.png` |
| `a86470a33a6bf42c4b3595704624658b` | -2413806693520163455 | monster/player shadows, Gravity Well "Well", Molotov "Fire" | built-in `Textures/v2/Circle.png` |
| `ebe73ca9363db456bacf42c025bb4847` | -2413806693520163455 | Look Direction Indicator | built-in `Textures/Circle.png` (v1) |
| `b641e7726ee744a76996893918a3166b` | 406707250, -717459884 | monster "Sprite / Hitbox" placeholders, Ability Card image placeholder | **missing** (multi-sprite texture) |
| `1cc34cd39f4e34929ae51c22b318d5d5` | 8300000 | exp gem `collectedAudio.clip` (stale field) | **missing** AudioClip |
| `26be8b92935b94cbfac347da6aae8252` | 3429652863477582620 | exp gem AudioSource mixer group | **missing** AudioMixer |

All other sprite references that resolve to repository textures were checked against their sprite-sheet internal IDs (1,389 type-3 references). No broken sub-asset IDs were found.

## Appendix B: per-life state that must be reset on spawn (reference fields)

| Class | Fields reset in reference `Setup` | Fields NOT reset (defect) |
|---|---|---|
| `Monster` | health, alive, animator, hitbox, drag, velocity, coroutines (`Monster.cs:57-87`) | creates a new center transform each time (#4) |
| `MeleeMonster` | (none) | `timeSinceLastAttack` |
| `RangedMonster` | `outOfRangeTime` | `state`, `timeSinceLastAttack` (#6) |
| `ThrowingMonster` | `outOfRangeTime` | `state`, `timeSinceLastAttack` (#6) |
| `BoomerangMonster` | `outOfRangeTime` (unused) | `timeSinceLastBoomerangAttack`; melee timer never advances (#3) |
| `BossMonster` | instantiates abilities, starts `Act` | inherits #4 |
| `Projectile` | position, trail, damage, speed, layer, `col.enabled = true`, new `OnHitDamageable` | no consumed flag (#9) |
