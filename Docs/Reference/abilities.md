# Reference analysis: player abilities, character stats and level-up offers

Source project: `VampireSurvivorsClone-main` (MIT, Unity 2021.3.21f1). This was a read-only analysis. Nothing in the reference folder was executed or modified. All paths are relative to the reference root. "file:N" means line N of that file.

Purpose: let a new, original (medieval-themed) game reproduce the **behaviour and numeric defaults** of the reference ability system. Names below are the reference's internal names. The English display names come from `Assets/Localization/Tables/Ability Text/Ability Text_en.asset`.

---

## 0. Conventions used in this report

* **Levels.** An ability is at L0 (not owned) until its first pick, which makes it **L1** (`Ability.Select`, `Assets/Scripts/Character/Abilities/Ability.cs:55-67`). Each further pick adds one level. A value's upgrade array index `[0]` is applied by the **L1→L2** pick, `[1]` by L2→L3, and so on.
* **Float upgrades compound multiplicatively:** `value *= (1 + u)` (`Assets/Scripts/Utilities/UpgradeableValues.cs:46-50`). For example, `damage 5, upgrades [1, 1, 1, 1]` gives 5 → 10 → 20 → 40 → 80. Negative entries shrink the value: `-0.1` means ×0.9.
* **Int upgrades add:** `value += u` (`UpgradeableValues.cs:135-139`).
* **YAML int arrays are hex.** Unity stores `int[]` fields of these classes as little-endian 32-bit hex strings. For example, `upgrades: 01000000010000000100000001000000` = `[1, 1, 1, 1]`, and a blank `upgrades: ` means `[]`. Float arrays are YAML lists.
* **Physics layers** (`ProjectSettings/TagManager.asset`): 6 = "Monster Full", 7 = "Monster Legs", 8 = "Player Full", 9 = "Player Legs", 10 = "Chest".
  * Layer mask `m_Bits: 64` = Monster Full. This is the monster's sprite hitbox, a trigger `BoxCollider2D` that `Monster.Awake` adds to the sprite child (`Assets/Scripts/Monsters/Monster.cs:46-47`).
  * `m_Bits: 128` = Monster Legs, the monster root's `CircleCollider2D`.
  * `m_Bits: 1088` = Monster Full + Chest.
  * The Physics2D collision matrix is all-on (`ProjectSettings/Physics2DSettings.asset:56`), so all target filtering happens in code through these masks.
* **Units.** World units, seconds, radians unless noted. Every weapon sprite is 48 pixels per unit (`Assets/Sprites/Weapons/*.png.meta`, `spritePixelsToUnits: 48`).
* **"Computed" numbers** (per-level tables, periods, hitbox sizes) are my arithmetic from the quoted YAML. The YAML numbers themselves are verbatim. Hitbox sizes come from texture pixel size ÷ 48 × transform scale. The sprites use a Tight mesh (`spriteMeshType: 1`), so the real renderer bounds can be slightly smaller.
* **Unused YAML fields.** The `name:` / `description:` strings (Chinese) inside the ability YAML are legacy serialized fields. No current code reads them; display text comes from `localizedName` / `localizedDescription`.

---

## 1. Architecture

### 1.1 Class hierarchy (Assets/Scripts/Character/Abilities unless noted)

```
Ability (abstract MonoBehaviour)
├─ MeleeAbility (abstract)                 damage, knockback, cooldown, targetLayer, weaponSpriteRenderer
│   ├─ StabAbility                         stabOffset, stabDistance, stabTime
│   │   ├─ DaggerAbility                   + bleedDamage, bleedRate, bleedDuration      (prefab: Dagger Ability)
│   │   └─ FixedDirectionStabAbility       left/right only                               (prefab: Fixed Direction Stab Ability)
│   └─ SlashAbility                        slashAngle, slashOffset, slashTime, scaleInTime (prefab: Bat Ability)
├─ ProjectileAbility                       projectilePrefab, damage, speed, knockback, cooldown
│   ├─ GunAbility                          + projectileCount, firerate                  (prefab: Shuriken Ability!)
│   │   ├─ MachineGunAbility               + rotationSpeed, gunRadius                   (prefab: Machine Gun Ability)
│   │   └─ BazookaGunAbility               + explosionAOE, hoverOffset, targetRadius    (prefab: Bazooka Gun Ability)
│   └─ ShurikenAbility                     + projectileCount, shurikenDelay             (NO prefab uses it)
├─ BoomerangAbility                        boomerang prefab + stats                     (prefabs: Boomerang / Lightsaber / Machete Ability)
├─ BookAbility (+ Book.cs on each orbiter)                                              (prefab: Book Ability, orbiter Book)
├─ ThrowableAbility                        throwable prefab + stats
│   ├─ GrenadeThrowableAbility             + fragmentCount                              (prefab: Grenade Ability)
│   ├─ MolotovAbility                      + duration, fireRadius, fireDamageRate       (prefab: Molotov Ability)
│   └─ GravityWellAbility                  + duration, wellRadius (never read)          (NO prefab)
├─ GarlicAbility                           aura                                         (NO prefab)
├─ RecoveryAbility                                                                      (prefab: Recovery Ability)
├─ LifestealAbility                                                                     (prefab: Lifesteal Ability)
├─ FloatUpgradeAbility<T : UpgradeableFloat>   (global passives)
│   ├─ AOEUpgradeAbility, CooldownUpgradeAbility, DamageUpgradeAbility,
│   │  KnockbackUpgradeAbility, ProjectileSpeedAbilityUpgrade, IceSkatesAbility
└─ IntUpgradeAbility<T : UpgradeableInt>
    ├─ ArmorUpgradeAbility, ProjectileCountUpgradeAbility
```

Projectile-side classes: `Projectile` → `ExplosiveProjectile`, `GravityProjectile` (`Assets/Scripts/Projectiles`). `Boomerang` (`Assets/Scripts/Boomerangs`). `Throwable` → `GrenadeThrowable`, `MolotovThrowable` (+ `MolotovFire`), `GravityThrowable` (`Assets/Scripts/Throwables`).

### 1.2 Ability lifecycle

1. **Run start: every ability is instantiated up front** (`AbilityManager.Init`, `Assets/Scripts/Character/Abilities/AbilityManager.cs:33-59`).
   * Each prefab in the character's `startingAbilities` is instantiated under the Ability Manager. It is `Init`-ed and immediately `Select()`-ed, so it is owned at L1 (lines 41-47).
   * Then every prefab in the **level's** `abilityPrefabs` list is instantiated and `Init`-ed but not owned (lines 50-58). Prefabs already in `startingAbilities` are skipped (line 53), so there are no duplicates.
   * All ability prefab roots are saved inactive (`m_IsActive: 0`), so their `Update` does nothing until owned.
2. **`Ability.Init`** (`Ability.cs:39-53`) uses reflection to find every field whose type implements `IUpgradeableValue`. That includes protected fields inherited from base classes. Each one is registered with the AbilityManager (`AbilityManager.RegisterUpgradeableValue`, `AbilityManager.cs:61-66`).
   * `maxLevel = max(upgrades.Length over those fields) + 1` (`Ability.cs:52`).
3. **`Select()`** (`Ability.cs:55-67`).
   * First time: `owned = true; Use()`. `Use()` calls `RegisterInUse()` on every upgradeable value, which increments an "in use" counter per value type (see 1.3). Each subclass then activates its GameObject and sets itself up.
   * Later times: `Upgrade()`, which advances every value one step along its own array (`UpgradeableValues.cs:32-36`). A value whose array is shorter than the others simply stops changing.
   * In both cases `level++` follows.
4. **Eligibility:** `RequirementsMet() => level < maxLevel` (`Ability.cs:79-82`). Passives override this (section 5).
5. **Rarity weight:** `DropWeight = (float)rarity`. The enum is Common = 50, Uncommon = 25, Rare = 15, Legendary = 9, Exotic = 1 (`Ability.cs:28, 91-98`). Every prefab uses `rarity: 50` except Projectile Speed Upgrade Ability (`rarity: 25`).
6. **Card text** (`Ability.cs:29-37`, `Assets/Scripts/Gameplay/AbilityCard.cs:38-46`).
   * Not owned: the localized description.
   * Owned weapon: one line per value whose *next* upgrade is non-zero, in the form `"<Value name>: +X%"` (float, X = u×100) or `"+N"` (int, ×`projectilesPer` for projectile counts). See `UpgradeableValues.cs:52-56, 141-145, 154-158` and `Assets/Scripts/Utilities/DescriptionUtils.cs`.
   * Button: "Select" when not owned, otherwise `"Upgrade (L -> L+1)"`.

### 1.3 Upgradeable value types (`Assets/Scripts/Utilities/UpgradeableValues.cs`)

| Type | Kind | In-use counter incremented on acquire | Used by |
|---|---|---|---|
| UpgradeableDamage | float × | DamageUpgradeablesCount (l.62) | every weapon's `damage` |
| UpgradeableDamageRate | float × | FireRateUpgradeablesCount (l.67) | `firerate`, `throwRate`, `fireDamageRate` |
| UpgradeableWeaponCooldown | float × | WeaponCooldownUpgradeablesCount (l.72) | every weapon's `cooldown` |
| UpgradeableRecoveryCooldown | float × | RecoveryCooldownUpgradeablesCount (l.77) | Recovery `cooldown` |
| UpgradeableDuration | float × | DurationUpgradeablesCount (l.82) | Molotov `duration` |
| UpgradeableAOE | float × | AOEUpgradeablesCount (l.87) | Bazooka `explosionAOE`, Molotov `fireRadius`, Book `radius` |
| UpgradeableKnockback | float × | KnockbackUpgradeablesCount (l.92) | every weapon's `knockback` |
| UpgradeableProjectileSpeed | float × | ProjectileSpeedUpgradeablesCount (l.97) | ProjectileAbility `speed` |
| UpgradeableRecoveryChance | float × | RecoveryChanceUpgradeablesCount (l.102) | Lifesteal |
| UpgradeableBleedDamage / Rate / Duration | float × | Bleed*UpgradeablesCount (l.107/112/117) | Dagger |
| UpgradeableMovementSpeed | float × | MovementSpeedUpgradeablesCount (l.122) | Character move speed |
| UpgradeableRotationSpeed | float × | RotationSpeedUpgradeablesCount (l.127) | Machine Gun orbit, Book orbit |
| UpgradeableProjectileCount | int + | ProjectileCountUpgradeablesCount (l.153) | all counts. `Value = projectilesPer * value` (l.151) |
| UpgradeableRecovery | int + | RecoveryUpgradeablesCount (l.163) | Recovery, Lifesteal heal amount |
| UpgradeableArmor | int + | ArmorUpgradeablesCount (l.168) | Character armor |

The counters only ever increase. They gate which global passives may be offered (section 5).

### 1.4 Common weapon timing model

Every timed weapon (Melee, Projectile/Gun, Boomerang, Throwable) works the same way:

* On `Use()`, `timeSinceLastAttack = cooldown`, so the **first attack happens on the first frame after acquisition**. See `MeleeAbility.cs:19`, `ProjectileAbility.cs:22`, `BoomerangAbility.cs:26`, `ThrowableAbility.cs:24`.
* In `Update`: `t += dt`. When `t >= cooldown`: `t = Mathf.Repeat(t, cooldown)` and the attack starts. See `MeleeAbility.cs:22-30`, `ProjectileAbility.cs:26-34`, `BoomerangAbility.cs:30-38`, `ThrowableAbility.cs:28-36`.
* The attack coroutine immediately subtracts its own duration from `t`:
  * stab: `stabTime` (`StabAbility.cs:31`)
  * slash: `slashTime` (`SlashAbility.cs:33`)
  * gun burst: `count / firerate` (`GunAbility.cs:20`)
  * boomerangs: `count / throwRate` (`BoomerangAbility.cs:42`)
  * throwables: `count / throwRate` (`ThrowableAbility.cs:40`)
* **So the effective attack period = `cooldown + attack duration`.** The cooldown passive only shrinks the first term.
* Burst shots are spaced `1 / rate` seconds apart (`WaitForSeconds`, scaled time). Everything freezes while the level-up dialog sets `Time.timeScale = 0`.

### 1.5 How damage reaches monsters

* `Monster.TakeDamage(damage, knockback)` (`Monster.cs:105-122`).
  * Does nothing if the monster is not `alive`.
  * Otherwise spawns damage text and subtracts HP.
  * If `knockback != Vector2.zero`: `rb.velocity += knockback * sqrt(rb.drag)` (l.114) and sets `knockedBack = true`.
  * HP ≤ 0 starts `Killed()`.
* Monsters have **no armor**. Monster drag = `acceleration / spd²` (`Monster.cs:82-83`).
* **`Killed()`** (`Monster.cs:132-173`).
  * Sets `alive = false` and **disables only the sprite hitbox** (Monster Full, l.136). The legs collider stays enabled.
  * Plays the death animation (0.15 s hit flash + particles).
  * Only *then* calls `OnKilled.Invoke` and `RemoveAllListeners` (l.170-171), and despawns. `DespawnMonster` removes it from the spatial grid (`Assets/Scripts/Monsters/EntityManager.cs:209`).
  * Practical effect: weapons that query **Monster Full** ignore dying monsters. Weapons that query **Monster Legs** (Molotov) or the **spatial grid** (targeting) still see them during the animation.
* **`Character.OnDealDamage(float)`** (`Assets/Scripts/Character/Character.cs:58`) is raised for every player hit. It feeds damage stats (`Character.cs:84`) and Lifesteal.

---

## 2. Ability inventory

Level pool = `abilityPrefabs` in `Assets/Blueprints/Levels/Level 1.asset:17-36`, which is the blueprint the game scene uses (`Assets/Scenes/Game/Level 1.unity:19397`). `Test Level.asset:17-36` has an identical list.

| Prefab (Assets/Prefabs/Abilities/…) | Script class | English name / description | Rarity | Max level | In Level 1 pool | Starting ability of |
|---|---|---|---|---|---|---|
| Melee Abilities/Fixed Direction Stab Ability | FixedDirectionStabAbility | Sword / "Only attacks to the left and right" | 50 | **1** | **no** | Main Character "Blue" |
| Melee Abilities/Dagger Ability | DaggerAbility | Dagger / "Close-range bleed attack" | 50 | 5 | yes | Test Character 1 |
| Melee Abilities/Bat Ability | SlashAbility | Bat / "Close-range knockback attack" | 50 | 5 | yes | Test Character 2 |
| Boomerang Abilities/Boomerang Ability | BoomerangAbility | Boomerang / "Boomerang attack" | 50 | 5 | **no** | nobody (unused in data) |
| Boomerang Abilities/Lightsaber Ability | BoomerangAbility | Lightsword / "Boomerang attack" | 50 | 5 | yes | Test Character 2 |
| Boomerang Abilities/Machete Ability | BoomerangAbility | Machete / "Boomerang attack" | 50 | 5 | yes | – |
| Projectile Abilities/Machine Gun Ability | MachineGunAbility | AK-47 / "Fast-firing low-damage attack" | 50 | 5 | yes | – |
| Projectile Abilities/Shuriken Ability | **GunAbility** | Shuriken / "Thrown in quick succession" | 50 | 5 | yes | – |
| Projectile Abilities/Bazooka Gun Ability | BazookaGunAbility | Bazooka / "Long-range AOE attack" | 50 | 5 | **no** | Test Character 1 |
| Proximity Abilities/Book Ability (+ Book.prefab) | BookAbility (+ Book) | Axe / "Orbits the player" | 50 | 5 | yes | Test Character 1 |
| Throwable Abilities/Grenade Ability | GrenadeThrowableAbility | Grenade / "Explodes in all directions" | 50 | 5 | yes | Test Character 2 |
| Throwable Abilities/Molotov Ability | MolotovAbility | Molotov / "Creates pools of fire on the ground" | 50 | 5 | yes | Test Character 1 |
| Healing Abilities/Recovery Ability | RecoveryAbility | Recovery / "Recover health over time" | 50 | 5 | yes | – |
| Healing Abilities/Lifesteal Ability | LifestealAbility | Lifesteal / "Chance to gain health on dealing damage" | 50 | 5 | yes | – |
| Upgrade Abilities/AOE Upgrade Ability | AOEUpgradeAbility | AOE+ / "Increased AOE" | 50 | 5 | yes | – |
| Upgrade Abilities/Armor Upgrade Ability | ArmorUpgradeAbility | Armor+ / "Flat damage reduction" | 50 | 5 | yes | – |
| Upgrade Abilities/Cooldown Upgrade Ability | CooldownUpgradeAbility | Cooldown+ / "Decreased attack cooldown" | 50 | 5 | yes | – |
| Upgrade Abilities/Damage Upgrade Ability | DamageUpgradeAbility | Damage+ / "Increased attack damage" | 50 | 5 | yes | – |
| Upgrade Abilities/Ice Skate Ability | IceSkatesAbility | Speed+ / "Increased movement speed" | 50 | 5 | yes | – |
| Upgrade Abilities/Knockback Upgrade Ability | KnockbackUpgradeAbility | Knockback+ / "Increased knockback" | 50 | 5 | yes | – |
| Upgrade Abilities/Projectile Count Upgrade Ability | ProjectileCountUpgradeAbility | Projectiles+ / "Increased projectile count" | 50 | 5 | yes | – |
| Upgrade Abilities/Projectile Speed Upgrade Ability | ProjectileSpeedAbilityUpgrade | Projectile Speed+ / "Increased projectile speed" | **25** | 5 | yes | – |

**Classes with no prefab (dead code in the shipped data):** `GarlicAbility`, `GravityWellAbility`, `ShurikenAbility`. `StabAbility`, `ProjectileAbility`, `MeleeAbility` and `ThrowableAbility` are only used as base classes. A grep for their script GUIDs over all .prefab, .asset and .unity files finds no references.

The level pool lists 19 abilities. **Excluded from the stage reward pool:** Boomerang Ability, Bazooka Gun Ability and Fixed Direction Stab Ability (Sword). This is configured purely by omission from `LevelBlueprint.abilityPrefabs` (`Assets/Scripts/ScriptableObjects/LevelBlueprint.cs:14`, data in `Level 1.asset:17-36`). There is no per-ability flag. A starting ability that is absent from the pool is still owned and can still be upgraded if it has upgrade arrays (the Bazooka can; the Sword has none).

**No slot limit:** the player can own every ability in the pool at the same time. Nothing in `AbilityManager` limits the number of owned abilities.

---

## 3. Weapons: behaviour and numbers

The per-level tables are computed from the YAML arrays using the rules in section 0. "Period" means attack cycle length (cooldown + attack duration, section 1.4). The global passive multipliers (section 5) are *not* included.

### 3.1 Sword: `Melee Abilities/Fixed Direction Stab Ability.prefab` (FixedDirectionStabAbility)

Script GUID `a0c1dc60…` (line 129).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (153) | 50 | – |
| targetLayer (154-156) | m_Bits 64 (Monster Full) | – |
| damage (157-159) | 30 | [] |
| knockback (160-162) | 1 | [] |
| cooldown (163-165) | 1 | [] |
| stabOffset (167) | 0.25 | – |
| stabDistance (168) | 0.25 | – |
| stabTime (169) | 0.25 | – |
| "Weapon" child scale (29) | {x: 2, y: 2} | sprite `Sword.png` 36×8 px → hitbox ≈ 1.5 × 0.333 (computed) |

**Max level 1.** Every upgrade array is empty, so `maxLevel = 0 + 1` and the Sword is never offered again. Period: 1 + 0.25 = **1.25 s**.

Runtime (`StabAbility.cs:16-74`, `FixedDirectionStabAbility.cs:9-50`):
1. `Use()` activates the object and records `weaponSize = weaponSpriteRenderer.bounds.size` once (l.19). It then hides the sprite.
2. At the start of each stab, the direction is fixed as `LookDirection.x > 0 ? right : left` (`FixedDirectionStabAbility.cs:15`). LookDirection is the last non-zero movement input (`Character.cs:115-119`).
3. For `stabTime` seconds, each frame does `Physics2D.OverlapBoxAll`:
   * Box center = player CenterTransform + dir × (weaponSize.x/2 + stabOffset + stabDistance·t/stabTime). The box therefore slides 0.25 u outward and follows the player.
   * Box size = weaponSize, angle = dir, mask = targetLayer.
   * Covered reach from the player's center: about 0.25 → 2.0 u (computed).
4. Each collider is hit **at most once per stab** (a `hitMonsters` list of GameObjects). A hit calls `TakeDamage(damage, dir * knockback)` and then `OnDealDamage(damage)`.
5. Then a 0.25 s retract animation (scale → 0, EaseInQuart, `t += dt*4`) that deals no damage (l.58-68).

Pierce: unlimited. Status effects: none. Death handling: none needed, because dying monsters have their hitbox disabled.

### 3.2 Dagger: `Melee Abilities/Dagger Ability.prefab` (DaggerAbility)

Script GUID `67a0a264…` (line 129).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (153) | 50 | – |
| targetLayer (156) | 64 | – |
| damage (157-159) | 10 | [] |
| knockback (160-162) | 0.3 | [] |
| cooldown (163-165) | 0.5 | [] |
| stabOffset / stabDistance / stabTime (167-169) | 0.3 / 0.5 / 0.25 | – |
| bleedDamage (170-176) | 5 | [1, 1, 1, 1] |
| bleedRate (177-183) | 1.5 | [0.25, 0.25, 0.25, 0.25] |
| bleedDuration (184-190) | 3 | [0.2, 0.2, 0.2, 0.2] |
| "Weapon" child scale (29) | {x: 1.5, y: 1.5} | `LifestealDagger.png` 20×8 px → hitbox ≈ 0.625 × 0.25 |

| Level | bleedDamage | bleedRate (ticks/s) | bleedDuration (s) | ticks = RoundToInt(dur×rate) | tick interval (s) | total bleed per hit |
|---|---|---|---|---|---|---|
| L1 | 5 | 1.5 | 3 | 4.5 → **4** (banker's rounding) | 0.667 | 20 |
| L2 | 10 | 1.875 | 3.6 | 6.75 → 7 | 0.533 | 70 |
| L3 | 20 | 2.34375 | 4.32 | 10.125 → 10 | 0.427 | 200 |
| L4 | 40 | 2.9296875 | 5.184 | 15.1875 → 15 | 0.341 | 600 |
| L5 | 80 | 3.662109375 | 6.2208 | 22.78 → 23 | 0.273 | 1840 |

Direct damage, knockback and cooldown never change with Dagger levels. Period: 0.5 + 0.25 = **0.75 s**. Reach: about 0.3 → 1.425 u from center along the look direction, at any angle.

Runtime:
* Same stab logic as the Sword, but `dir = LookDirection` at any angle (`StabAbility.cs:34`).
* On each stab hit (`DaggerAbility.cs:14-19`), the direct hit is applied, then a **new, independent bleed coroutine** starts, and an `OnKilled` listener is added that stops it. Bleeds **stack without limit and are never refreshed**.
* Bleed coroutine (`DaggerAbility.cs:21-33`):
  * delay = 1/bleedRate and count = `Mathf.RoundToInt(bleedDuration*bleedRate)`, both fixed when the coroutine starts.
  * Each tick: `WaitForSeconds(delay)`, then `TakeDamage(bleedDamage)` with **no knockback**. `bleedDamage` is read live. Then `OnDealDamage(bleedDamage)`.
  * Stops early if `monster.HP <= 0`.
* **Damage+ does not affect bleed**, because UpgradeableBleedDamage is a different type.

### 3.3 Bat: `Melee Abilities/Bat Ability.prefab` (SlashAbility)

Script GUID `41fe75dd…` (line 129).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (153) | 50 | – |
| targetLayer (156) | 64 | – |
| damage (157-159) | 10 | [] |
| knockback (160-166) | 2 | [0.1, 0.1, 0.1, 0.1] |
| cooldown (167-169) | 1.5 | [] |
| slashAngle (171) | 120 (degrees) | – |
| slashOffset (172) | 0.25 | – |
| slashTime (173) | 0.6 | – |
| scaleInTime (174) | 0.2 (code default 0.1, `SlashAbility.cs:12`) | – |
| "Bat" child scale (29) | {x: 2, y: 2} | `Bat.png` 28×10 px → box ≈ 1.167 × 0.417 |

Knockback per level: 2 / 2.2 / 2.42 / 2.662 / 2.9282. Period: 1.5 + 0.6 = **2.1 s**.

Runtime (`SlashAbility.cs:30-88`):
* The look direction is captured at the start of the slash.
* At time t the swing direction is rotated by `θ = slashAngle·(slashTime/2 − t)/slashTime` degrees, i.e. from +60° down to −60° (a clockwise sweep through the look direction).
* Scale multiplier `s(t)`: EaseOutQuad from 0 to 1 over the first `scaleInTime`, 1 in the middle, EaseOutQuad back to 0 over the last `scaleInTime`.
* Box: center = player center + dir × (s·weaponSize.x/2 + slashOffset), size = s·weaponSize, rotated to dir. `OverlapBoxAll` runs every frame.
* Each collider is hit once per slash. Knockback = **current swing direction** × knockback (radial).
* Pierce: unlimited. `DeregisterMonster` (l.69-72) is never subscribed (dead code).

### 3.4–3.6 Boomerang family: BoomerangAbility + `Boomerang` projectile

Shared runtime (`BoomerangAbility.cs:22-62`, `Boomerang.cs:30-236`):
1. Burst: `boomerangCount.Value` throws, spaced 1/`throwRate`. Period = cooldown + count/throwRate.
2. Each throw spawns a pooled Boomerang at the player's CenterTransform with damage, knockback, distance = `throwRadius` and `throwTime`.
3. Target: a uniformly random monster among those whose **feet** are within `throwRadius` of the player's feet, found through the spatial grid (`FindNearbyInRadius`, `Assets/Scripts/Spatial/SpatialHashGrid.cs:90-119`; distance test at l.109). If there are none, a random direction.
4. The boomerang **always flies the full `throwRadius`** in that direction. The clamp to the target distance is commented out (`Boomerang.cs:61-62`).
5. Outbound, over `throwTime` s: `pos = Lerp(start, start + dir·throwRadius, EaseOutQuad(t))` (l.144).
6. Return, over `throwTime` s: `pos = Lerp(apex, player.transform.position(live), EaseInQuad(t))` (l.189). Total flight = 2·throwTime.
7. Every frame it does `Physics2D.CircleCastAll` from the previous to the current position.
   * Radius = max(sprite bounds x, y)/2, measured once in Awake (l.32).
   * Mask = monsterLayer.
8. Hits:
   * A collider is damaged if it has never been hit, or if more than `damageDelay` seconds have passed since its last hit by this boomerang (l.151). So pierce is unlimited, with periodic re-hits.
   * Outbound hits apply knockback = travel direction × knockback (l.155).
   * Return-leg hits apply **no knockback** (l.200).
9. The sprite scales up over the first 20 % of the outbound leg and down over the last 20 % of the return. The hit radius does not change with it.

Ability prefabs (`Boomerang Abilities/*.prefab`, script GUID `38281ec2…`, line 44, `rarity: 50` line 68, monsterLayer 64 line 72):

| Field (lines) | Boomerang Ability | Lightsaber Ability (Lightsword) | Machete Ability |
|---|---|---|---|
| boomerangPrefab (69) | Projectiles/Boomerangs/Enemy Boomerang | Projectiles/Boomerangs/Lightsaber | Projectiles/Boomerangs/Machete |
| throwRadius (73) | 2.5 | 2.5 | 3 |
| throwTime (74) | 1 | 0.75 | 1 |
| throwRate (75-77) | 2, [] | 2, [] | 3, [] |
| damage (78-84) | 10, [1, 1, 1, 1] | 5, [0.5, 0.5, 0.5, 1] | 2, [0.5, 0.5, 0.5, 1] |
| knockback (85-87) | 0, [] | 0.2, [] | 1, [] |
| cooldown (88-90) | 2, [] | 3, [] | 1.75, [] |
| boomerangCount (91-94) | 1, `upgrades: ` (= []), projectilesPer 1 | 1, [], projectilesPer 1 | 1, [], projectilesPer 1 |
| Projectile `rotationSpeed` / `damageDelay` | 4 / 0.2 (`Enemy Boomerang.prefab:67-68`) | 4 / 0.15 (`Lightsaber.prefab:207-208`) | 4 / 0.15 (`Machete.prefab:66-67`) |
| Hit radius (computed) | 14×12 px → ≈ 0.146 | 34×10 px → ≈ 0.354 | 50×15 px × 0.6 (sprite scale, `Machete.prefab:95`) → ≈ 0.3125 |
| Period (computed) | 2.5 s | 3.5 s | 2.083 s |
| Damage L1..L5 | 10 / 20 / 40 / 80 / 160 | 5 / 7.5 / 11.25 / 16.875 / 33.75 | 2 / 3 / 4.5 / 6.75 / 13.5 |

The boomerang count never increases from the ability's own levels, only through Projectiles+. The Lightsaber projectile has a Trail child (visual only). The `Enemy Boomerang` prefab is shared with the Boomerang Monster.

### 3.7 AK-47: `Projectile Abilities/Machine Gun Ability.prefab` (MachineGunAbility)

Script GUID `42366f43…` (line 193).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (217) | 50 | – |
| projectilePrefab (218) | Projectiles/Player Bullet (Small) | – |
| monsterLayer (221) | 1088 (Monster Full + Chest) | – |
| damage (222-228) | 5 | [1, 0.25, 1, 1] |
| speed (229-231) | 5 | [] |
| knockback (232-234) | 0.15 | [] |
| cooldown (235-241) | 2 | [-0.1, -0.1, -0.1, -0.1] |
| projectileCount (242-246) | value 4, `upgrades: 01000000010000000100000001000000` (= [1, 1, 1, 1]), **projectilesPer: 5** | → bullets = 5 × value |
| firerate (247-249) | 7 (shots/s) | [] |
| rotationSpeed (252-254) | 1 (rad/s) | [] |
| gunRadius (255) | 0.7 | – |
| Launch Transform local position (27) | (0.315, 0.063) in the gun's frame | – |

| Level | damage | cooldown | bullets/burst | burst length | period |
|---|---|---|---|---|---|
| L1 | 5 | 2 | 20 | 2.857 s | 4.857 s |
| L2 | 10 | 1.8 | 25 | 3.571 s | 5.371 s |
| L3 | 12.5 | 1.62 | 30 | 4.286 s | 5.906 s |
| L4 | 25 | 1.458 | 35 | 5.0 s | 6.458 s |
| L5 | 50 | 1.3122 | 40 | 5.714 s | 7.027 s |

Runtime (`MachineGunAbility.cs:15-38`, `GunAbility.cs:17-26`):
* The gun continuously orbits the player's center at radius 0.7, with angle `θ = Time.time × rotationSpeed` (counter-clockwise, ~6.28 s per revolution). It **does not aim**.
* Each bullet spawns at the muzzle and flies along the gun's current outward direction. One burst therefore sprays an arc: 2.857 rad (~164°) at L1, ~327° at L5.
* During the cooldown phase the gun visibly spins 360° × (t/cooldown). Visual only.
* Bullets: see `Player Bullet (Small)` in section 4. They travel 5 u/s for 10 u (2 s), are destroyed on the first Monster Full **or Chest** contact (no pierce), and knock back 0.15 along the travel direction.

### 3.8 Shuriken: `Projectile Abilities/Shuriken Ability.prefab` (**GunAbility**, not ShurikenAbility)

Script GUID `a99a6bc2…` (line 44).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (68) | 50 | – |
| projectilePrefab (69) | Projectiles/Shuriken | – |
| monsterLayer (72) | 1088 | – |
| damage (73-79) | 5 | [1, 1, 1, 1] |
| speed (80-82) | 3.5 | [] |
| knockback (83-85) | 0.25 | [] |
| cooldown (86-88) | 0.5 | [] |
| projectileCount (89-92) | 2, `01000000010000000100000001000000` (= [1, 1, 1, 1]), projectilesPer 1 | – |
| firerate (94-96) | 4 | [] |

| Level | damage | count | period (0.5 + count/4) |
|---|---|---|---|
| L1 | 5 | 2 | 1.0 s |
| L2 | 10 | 3 | 1.25 s |
| L3 | 20 | 4 | 1.5 s |
| L4 | 40 | 5 | 1.75 s |
| L5 | 80 | 6 | 2.0 s |

Runtime:
* A burst of `count` shuriken, one every 0.25 s. Each one spawns at the player's CenterTransform and flies in the player's **current LookDirection**, read per shot (`ProjectileAbility.cs:41-46`).
* Projectile: 3.5 u/s, max 10 u (~2.86 s), hit radius 0.2, visual spin 400°/s. Destroyed on first contact (no pierce).

### 3.9 Bazooka: `Projectile Abilities/Bazooka Gun Ability.prefab` (BazookaGunAbility)

Script GUID `7228610a…` (line 5015). Not in the level pool; starting ability of Test Character 1 only.

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (5039) | 50 | – |
| projectilePrefab (5040) | Projectiles/Bazooka Projectile (ExplosiveProjectile) | – |
| monsterLayer (5043) | 1088 | – |
| damage (5044-5050) | 20 | [1, 1, 1, 1] |
| speed (5051-5053) | 0.5 | [] |
| knockback (5054-5056) | 2 | [] |
| cooldown (5057-5063) | 3 | [-0.1, -0.1, -0.1, -0.1] |
| projectileCount (5064-5067) | 1, `01000000010000000100000001000000` (= [1, 1, 1, 1]), projectilesPer 1 | – |
| firerate (5069-5075) | 1 | **[-0.25, -0.25, -0.25, -0.25]** |
| explosionAOE (5079-5085) | 0.5 | [0.2, 0.2, 0.2, 0.2] |
| hoverOffset (5086) | {x: 0.5, y: 0.5} | – |
| targetRadius (5087) | 5 | – |

| Level | damage (explosion) | cooldown | rockets | firerate | rocket spacing 1/fr | period | explosion radius |
|---|---|---|---|---|---|---|---|
| L1 | 20 | 3 | 1 | 1 | 1.0 s | 4.0 s | 0.5 |
| L2 | 40 | 2.7 | 2 | 0.75 | 1.333 s | 5.367 s | 0.6 |
| L3 | 80 | 2.43 | 3 | 0.5625 | 1.778 s | 7.763 s | 0.72 |
| L4 | 160 | 2.187 | 4 | 0.421875 | 2.370 s | 11.668 s | 0.864 |
| L5 | 320 | 1.9683 | 5 | 0.31640625 | 3.160 s | 17.771 s | 1.0368 |

Runtime (`BazookaGunAbility.cs:20-94`, `ExplosiveProjectile.cs:16-66`, `Projectile.cs:63-81`):
1. The gun floats at player center + hoverOffset, bobbing ±0.1 on y with `sin(5t)` (l.33-34).
2. For each rocket in the burst, the aim coroutine:
   * finds the **closest monster (feet) within targetRadius 5 of the gun** (`SpatialHashGrid.FindClosestInRadius`, l.121), else a random direction;
   * rotates the gun for `tMax = 0.45/firerate` (l.53-67);
   * if there is a target, tracks it for another `tMax` (l.68-81), otherwise waits `tMax`;
   * then fires. The total delay before launch is 0.9/firerate.
3. Spawns the rocket at the muzzle (gun-local (0.277, 0.032)). `SetupExplosion(damage, explosionAOE, knockback)` overrides the projectile prefab's explosionDamage, explosionRadius and explosionKnockback. Launches toward the target.
4. Rocket flight: initial speed 0.5, `airResistance: -5` (accelerates +5 u/s²), `maxDistance: 5`. It reaches 5 u after ~1.32 s at ~7.09 u/s if nothing is hit.
5. On the first collision with Monster Full **or Chest**, or on reaching max distance, it explodes. **There is no separate impact damage.**
6. Explosion: the radius grows linearly 0 → explosionAOE over `explosionDuration 0.5` s (`ExplosiveProjectile.cs:41-59`).
   * Every Monster Full collider inside the current radius takes `explosionDamage` once.
   * Knockback is radial, of size `explosionKnockback`.
   * `OnHitDamageable` fires per victim.

The negative `firerate` upgrades make each level fire **slower** and aim slower. See the bugs section.

### 3.10 Axe (orbiting): `Proximity Abilities/Book Ability.prefab` (BookAbility) + `Book.prefab` (Book)

Script GUID `5e8579c0…` (line 44).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (68) | 50 | – |
| bookPrefab (69) | Proximity Abilities/Book | – |
| monsterLayer (72) | 64 | – |
| projectileCount (73-76) | 1, `01000000010000000100000001000000` (= [1, 1, 1, 1]), projectilesPer 1 | – |
| radius (78-84) | 1.35 | [0.1, 0.1, 0.1, 0.1] (**never read by code**) |
| damage (85-91) | 10 | [0.5, 0.33, 0.25, 1] |
| knockback (92-98) | 1 | [0.1, 0.1, 0.1, 0.1] |
| speed (RotationSpeed) (99-105) | 2 (rad/s) | [0.1, 0.1, 0.1, 0.1] |

Book.prefab: root scale `{x: 1.3, y: 1.3}` (l.31). `CircleCollider2D` trigger `m_Radius: 0.17` (l.99-104), so the world hit radius is ≈ 0.221. `Book.rotationSpeed: 4` (l.117) is a 400°/s visual spin. Layer 0.

| Level | orbiters | damage | knockback | orbit speed (rad/s) |
|---|---|---|---|---|
| L1 | 1 | 10 | 1 | 2 |
| L2 | 2 | 15 | 1.1 | 2.2 |
| L3 | 3 | 19.95 | 1.21 | 2.42 |
| L4 | 4 | 24.9375 | 1.331 | 2.662 |
| L5 | 5 | 49.875 | 1.4641 | 2.9282 |

Runtime (`BookAbility.cs:19-64`, `Book.cs:19-30`):
* N orbiters are children of the **player root** (feet). Each frame: `localPosition = (sin(θi + t·speed), cos(θi + t·speed))` with `θi = 2πi/N` (l.42).
  * So the orbit radius is fixed at **1.0 u around the feet**. The CenterTransform is 0.32 above the feet.
  * The orbit runs clockwise, starts at the top, and is evenly spaced.
* Damage happens only in `OnTriggerEnter2D`, filtered to Monster Full: `TakeDamage(damage, knockback × normalized(monster − player))`, then `OnDealDamage`. A monster is hit once per entry into an orbiter's trigger. There is no damage tick while it stays inside, so knockback pushing it out and the next orbiter arriving drives repeat hits.
* New orbiters are added whenever `projectileCount` changes, through the `OnChanged` listener or `Upgrade()` → `RefreshBooks` (l.23, 31-35, 53-57).
* Pierce: unlimited.

### 3.11 Grenade: `Throwable Abilities/Grenade Ability.prefab` (GrenadeThrowableAbility)

Script GUID `8db285db…` (line 44).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (68) | 50 | – |
| throwablePrefab (69) | Projectiles/Throwables/Player Grenade | – |
| monsterLayer (72) | 64 (used by the fragments) | – |
| throwRadius (73) | 3 | – |
| throwRate (74-76) | 4 | [] |
| damage (77-83) | 10 (per fragment) | [0.5, 0.5, 0.5, 0.5] |
| knockback (84-86) | 0.5 | [] |
| cooldown (87-89) | 3 | [] |
| throwableCount (90-93) | 1, `01000000010000000100000001000000` (= [1, 1, 1, 1]), projectilesPer 1 | – |
| fragmentCount (95-98) | 6, `01000000010000000100000001000000` (= [1, 1, 1, 1]), projectilesPer 1 | – |

| Level | damage/fragment | grenades | fragments each | period (3 + n/4) |
|---|---|---|---|---|
| L1 | 10 | 1 | 6 | 3.25 s |
| L2 | 15 | 2 | 7 | 3.5 s |
| L3 | 22.5 | 3 | 8 | 3.75 s |
| L4 | 33.75 | 4 | 9 | 4.0 s |
| L5 | 50.625 | 5 | 10 | 4.25 s |

Runtime (`ThrowableAbility.cs:38-46`, `GrenadeThrowableAbility.cs:11-17`, `Throwable.cs:56-147`, `GrenadeThrowable.cs:25-36`):
1. Burst: one grenade every 0.25 s. Each spawns at the player center and is thrown at a **uniform random point inside a disc of radius 3 around the player's feet**. It is not aimed.
2. Flight is a fake-3D bounce.
   * Ground distance D = min(|target − start|, `maxDistance 5`). Initial vertical speed `vy = sqrt(2·g·throwHeight)` with g = 9.8 (`Assets/Scripts/Utilities/PhysicsConstants.cs`), so 4.427 for throwHeight 1.
   * Horizontal speed `v0 = g·D/(2·vy·H)`, where `H = 1 + Σ_{i=1..N} b^i (1 − i/N)`. For N = 3 bounces and b = 0.7, H = 1.63 and v0 = 0.679·D.
   * After the k-th bounce: vertical speed ×b, horizontal speed `= v0·(N−k)/N`. The flight stops at the N-th ground contact, which lands exactly at D (~1.98 s airborne).
   * Then it rolls for `delayTime 0.3` s (rolling speed v0/N, ×0.95 per frame) and explodes.
   * The throwable itself deals **no contact damage**.
3. Explosion: `fragmentCount` projectiles spawn in a ring, direction `(sin θ, cos θ)` with `θ = 2πi/n` (first one straight up). Each fragment is `Player Bullet (Medium)`:
   * speed `fragmentSpeed 4`, `airResistance 5`, so it stops after 0.8 s / ~1.6 u;
   * damage = grenade damage, knockback 0.5 along its direction, no pierce.
   * Hits are relayed to the player's `OnDealDamage`.

### 3.12 Molotov: `Throwable Abilities/Molotov Ability.prefab` (MolotovAbility)

Script GUID `51d2abbf…` (line 44).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (68) | 50 | – |
| throwablePrefab (69) | Projectiles/Throwables/Molotov | – |
| monsterLayer (72) | **128 (Monster Legs)** | – |
| throwRadius (73) | 2 | – |
| throwRate (74-76) | 4 | [] |
| damage (77-83) | 3 (per tick) | [1, 1, 1, 1] |
| knockback (84-86) | 0.1 | [] |
| cooldown (87-89) | 2 | [] |
| throwableCount (90-93) | 1, `01000000010000000100000001000000` (= [1, 1, 1, 1]), projectilesPer 1 | – |
| duration (95-101) | 3 | [0.2, 0.2, 0.2, 0.2] |
| fireRadius (102-108) | 0.5 | [0.2, 0.2, 0.15, 0.15] |
| fireDamageRate (109-115) | 3 (ticks/s) | [0.1, 0.1, 0.1, 0.1] |

| Level | dmg/tick | bottles | duration | radius | tick rate | ticks = CeilToInt(dur×rate) | max dmg per target per pool | period |
|---|---|---|---|---|---|---|---|---|
| L1 | 3 | 1 | 3 | 0.5 | 3 | 9 | 27 | 2.25 s |
| L2 | 6 | 2 | 3.6 | 0.6 | 3.3 | 12 (11.88) | 72 | 2.5 s |
| L3 | 12 | 3 | 4.32 | 0.72 | 3.63 | 16 (15.68) | 192 | 2.75 s |
| L4 | 24 | 4 | 5.184 | 0.828 | 3.993 | 21 (20.70) | 504 | 3.0 s |
| L5 | 48 | 5 | 6.2208 | 0.9522 | 4.3923 | 28 (27.32) | 1344 | 3.25 s |

Runtime (`MolotovAbility.cs:13-27`, `MolotovThrowable.cs:15-45`, `MolotovFire.cs:11-41`):
1. Target: a random monster (feet) within throwRadius 2 of the player's feet (spatial grid), else a random point inside a disc of radius 2. Throw distance is capped at `maxDistance 3`.
2. Flight: `maxBounceCount 1`, `bounciness 0.5`, `delayTime 0`. It lands after one arc (~0.90 s) and ignites immediately.
3. The fire pool stays where it lands.
   * It grows to radius `fireRadius` over 1/3 s (EaseOutQuart).
   * It then runs `CeilToInt(duration × fireDamageRate)` ticks. Each tick is an `OverlapCircleAll(fireRadius, Monster Legs)` that damages every monster for `damage` with radial knockback 0.1 and raises `OnDealDamage`. Ticks are 1/fireDamageRate apart, and the first tick is at full size.
   * It shrinks over 0.25 s and despawns.
   * Several pools can exist at once.

### 3.13 Recovery: `Healing Abilities/Recovery Ability.prefab` (RecoveryAbility)

Script GUID `1f2c5cb3…` (line 44).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (68) | 50 | – |
| recovery (69-71) | 1 (HP, int) | `01000000010000000100000001000000` (= [1, 1, 1, 1]) |
| cooldown (72-74) | 10 (UpgradeableRecoveryCooldown) | [] |

Heal per 10 s: 1 / 2 / 3 / 4 / 5 HP at L1..L5.

Runtime (`RecoveryAbility.cs:19-27`): the timer starts at 0, so the first heal comes 10 s after the pick. Each heal calls `Character.GainHealth(recovery)`, which clamps to max HP. **Cooldown+ does not affect it**, because the cooldown is a different type.

### 3.14 Lifesteal: `Healing Abilities/Lifesteal Ability.prefab` (LifestealAbility)

Script GUID `7257463f…` (line 44).

| Field (lines) | Value | Upgrades |
|---|---|---|
| rarity (68) | 50 | – |
| recovery (69-71) | 1 (HP) | `01000000010000000100000001000000` (= [1, 1, 1, 1]) |
| recoveryChance (72-78) | 0.025 | [0, 1, 0, 1] |

| Level | heal | chance per damage event |
|---|---|---|
| L1 | 1 | 2.5 % |
| L2 | 2 | 2.5 % |
| L3 | 3 | 5 % |
| L4 | 4 | 5 % |
| L5 | 5 | 10 % |

Runtime (`LifestealAbility.cs:13-26`): it listens to `Character.OnDealDamage`. Every damage event rolls `Random.Range(0, 1) < chance` and on success heals `recovery`.

Events that count, one each: every melee hit, every bleed tick, every Axe hit, every Molotov tick per monster, every projectile, fragment or boomerang hit, and every Bazooka explosion victim. The heal is a flat amount, not a percentage of damage.

### 3.15 Unused classes (no prefab)

* **GarlicAbility** (`GarlicAbility.cs`). An aura that reparents to the player.
  * Every `1/damageRate` s it damages all monsters within `radius` (`OverlapCircleAll`, radial knockback).
  * It also deals one extra hit the first time a monster's collider enters its trigger. It tracks monsters in `hitMonsters` and removes them on kill.
  * No numbers exist.
* **GravityWellAbility.** A ThrowableAbility with `duration` and `wellRadius` fields that are never read. It would just throw a plain Throwable.
* **ShurikenAbility.** Sequential shots in the look direction, `shurikenDelay` apart, with period cooldown + count·delay. It has been superseded: the Shuriken prefab uses GunAbility.
* **ProjectileAbility** used directly: one projectile per cooldown in the look direction.

---

## 4. Projectile / throwable / boomerang prefabs (`Assets/Prefabs/Projectiles/**`)

| Prefab | Script | Serialized values (lines) | Collider | Used by |
|---|---|---|---|---|
| Player Bullet (Small) | Projectile | maxDistance 10, rotationSpeed 0, airResistance 0 (237-239) | trigger circle r 0.05 (223) | AK-47 |
| Shuriken | Projectile | maxDistance 10, rotationSpeed 4, airResistance 0 (69-71) | r 0.2 (55); sprite scale 0.75 | Shuriken |
| Player Bullet (Medium) | Projectile | maxDistance 4, rotationSpeed 0, airResistance 5 (152-154) | r 0.075 (138) | Grenade fragments |
| Bazooka Projectile | ExplosiveProjectile | maxDistance 5, rotationSpeed 0, airResistance -5, explosionLayerMask 64, explosionRadius 0.5, explosionDamage 45, explosionKnockback 1, explosionDuration 0.5 (9965-9975) | r 0.05 (9951) | Bazooka. Radius, damage and knockback are overwritten by SetupExplosion |
| Throwables/Player Grenade | GrenadeThrowable | maxDistance 5, maxBounceCount 3, throwHeight 1, bounciness 0.7, delayTime 0.3, initialRotationSpeed 2, fragmentPrefab Player Bullet (Medium), fragmentSpeed 4, fragmentCount 10 (overwritten) (152-160) | r 0.05 (137), no damage | Grenade |
| Throwables/Molotov | MolotovThrowable + MolotovFire | maxDistance 3, maxBounceCount 1, throwHeight 1, bounciness 0.5, delayTime 0, initialRotationSpeed 3 (5181-5186) | r 0.05 (5166) | Molotov |
| Boomerangs/Enemy Boomerang | Boomerang | rotationSpeed 4, damageDelay 0.2 (67-68) | r 0.05 trigger (not used for hits; hits use CircleCast) | Boomerang Ability + Boomerang Monster |
| Boomerangs/Lightsaber | Boomerang | rotationSpeed 4, damageDelay 0.15 (207-208) | as above | Lightsword |
| Boomerangs/Machete | Boomerang | rotationSpeed 4, damageDelay 0.15 (66-67) | as above | Machete |
| Bullet, Shotgun Pellet, Throwables/Boss Grenade, Throwables/Gravity Well | various | – | – | enemies only (ranged monster, boss, Gravity Monster) |
| Default Projectile, Explosive Projectile, Gravity Projectile, Boss Grenade Fragment | various | – | – | not referenced anywhere |

Common `Projectile` behaviour (`Projectile.cs`):
* Moves `speed·dt` along its direction each frame and loses `airResistance·dt` of speed. It ends when distance ≥ maxDistance or speed ≤ 0 (l.67).
* The off-screen despawn is commented out (l.73-76).
* On a trigger with a collider in its target layer, it disables its collider. If the collider's parent is IDamageable, it deals `TakeDamage(damage, knockback·direction)` and raises OnHitDamageable. Otherwise it "hits nothing". **Either way it is destroyed: no pierce** (l.83-124).
* After a hit it plays the destruction particles for the particle system's duration, then returns to the pool.

---

## 5. Global passive upgrades

All passives are FloatUpgradeAbility or IntUpgradeAbility (`FloatUpgradeAbility.cs`, `IntUpgradeAbility.cs`). Each prefab's `upgrades` array starts at line 69. All have script line 44 and rarity on line 68.

| Passive (English) | Class | Target value type | `upgrades` (YAML) | Rarity | Max level | Offered only if |
|---|---|---|---|---|---|---|
| Damage+ | DamageUpgradeAbility | UpgradeableDamage | [0.1, 0.1, 0.1, 0.1, 0.15] | 50 | 5 | DamageUpgradeablesCount > 0 |
| Cooldown+ | CooldownUpgradeAbility | UpgradeableWeaponCooldown | [-0.15, -0.15, -0.15, -0.1, -0.15] | 50 | 5 | WeaponCooldownUpgradeablesCount > 0 |
| AOE+ | AOEUpgradeAbility | UpgradeableAOE | [0.15, 0.15, 0.15, 0.15, 0.15] | 50 | 5 | AOEUpgradeablesCount > 0 |
| Armor+ | ArmorUpgradeAbility | UpgradeableArmor (int) | `0100000001000000010000000100000001000000` = [1, 1, 1, 1, 1] | 50 | 5 | ArmorUpgradeablesCount > 0 (always) |
| Speed+ (Ice Skate) | IceSkatesAbility | UpgradeableMovementSpeed | [0.1, 0.1, 0.1, 0.1, 0.1] | 50 | 5 | MovementSpeedUpgradeablesCount > 0 (always) |
| Knockback+ | KnockbackUpgradeAbility | UpgradeableKnockback | [0.1, 0.1, 0.1, 0.1, 0.15] | 50 | 5 | KnockbackUpgradeablesCount > 0 |
| Projectiles+ | ProjectileCountUpgradeAbility | UpgradeableProjectileCount (int) | `0100000001000000010000000100000001000000` = [1, 1, 1, 1, 1] | 50 | 5 | ProjectileCountUpgradeablesCount > 0 |
| Projectile Speed+ | ProjectileSpeedAbilityUpgrade | UpgradeableProjectileSpeed | [0.1, 0.1, 0.1, 0.1, 0.15] | **25** | 5 | ProjectileSpeedUpgradeablesCount > 0 |

### 5.1 Mechanics

* **Pick k (k = 0..4)** calls `abilityManager.UpgradeValue<T, …>(upgrades[k])` (`FloatUpgradeAbility.cs:16-26`, `IntUpgradeAbility.cs:16-26`, `AbilityManager.cs:68-75`). It applies `Upgrade(u)` to **every registered value of type T**: `value *= (1+u)` for floats, `value += u` for ints.
* Eligibility is `level < upgrades.Length` (5) **and** the type's in-use counter > 0 (for example `DamageUpgradeAbility.cs:5-10`). The counters only count abilities the player **owns**, because they are incremented in `Use()`. The Character's move speed and armor are registered "in use" in `Character.Init` (`Character.cs:97-104`), so Armor+ and Speed+ are always eligible.
* **Multiplicative and compounding.** It stacks multiplicatively with the weapon's own per-level multipliers. Order does not matter. Final value = base × Π(1 + weapon upgrades) × Π(1 + passive upgrades).
* **It affects abilities acquired later: yes.** Every level-pool ability is instantiated and its values registered at run start (`AbilityManager.cs:50-58`, `Ability.cs:45-50`). A passive therefore pre-buffs weapons the player does not own yet. When one is picked later, its `value` already includes the passive.
* **Card text:** `"<localized description>: +X%"` (or `+N` for ints) for the *next* level (`FloatUpgradeAbility.cs:33-36`).

Cumulative multiplier after picks 1..5 (computed):

| Passive | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|
| Damage+, Knockback+, Projectile Speed+ | ×1.1 | ×1.21 | ×1.331 | ×1.4641 | ×1.683715 |
| Cooldown+ | ×0.85 | ×0.7225 | ×0.614125 | ×0.5527125 | ×0.469805625 |
| AOE+ | ×1.15 | ×1.3225 | ×1.520875 | ×1.74900625 | ×2.0113571875 |
| Speed+ (movespeed field) | ×1.1 | ×1.21 | ×1.331 | ×1.4641 | ×1.61051 |
| Armor+ | +1 | +2 | +3 | +4 | +5 |
| Projectiles+ | +1 | +2 | +3 | +4 | +5 (× projectilesPer) |

### 5.2 What each passive touches

| Ability | Damage+ | Cooldown+ | AOE+ | Knockback+ | Projectiles+ | Projectile Speed+ |
|---|---|---|---|---|---|---|
| Sword / Dagger / Bat | damage (not Dagger bleed) | cooldown | – | knockback | – | – |
| Boomerang / Lightsword / Machete | damage | cooldown | – | knockback (0 stays 0) | boomerangCount | – |
| AK-47 | damage | cooldown | – | knockback | +5 bullets per pick (projectilesPer 5) | speed |
| Shuriken | damage | cooldown | – | knockback | +1 shuriken | speed |
| Bazooka | damage (= explosion damage) | cooldown | explosionAOE | knockback (explosion) | +1 rocket | speed (initial 0.5 only) |
| Axe (Book) | damage | – (none) | radius (**no effect**, never read) | knockback | +1 orbiter | – |
| Grenade | damage (each fragment) | cooldown | – | knockback | **+1 grenade AND +1 fragment** (both are ProjectileCount) | – (fragmentSpeed is a plain float) |
| Molotov | damage (per tick) | cooldown | fireRadius | knockback | +1 bottle | – |
| Recovery / Lifesteal | – | – (RecoveryCooldown is a separate type) | – | – | – | – |

* Speed+ touches only the Character's move speed. It also calls `Character.UpdateMoveSpeed()` (`IceSkatesAbility.cs:5-9`); see 7.3.
* Armor+ touches only the Character's armor.
* No passive targets DamageRate (fire, throw or tick rates), Duration, RotationSpeed, Bleed\*, Recovery, RecoveryChance or RecoveryCooldown.
* **Recovery and lifesteal are not global passives in this project.** They are standalone abilities (3.13, 3.14) whose values only change with their own levels.

---

## 6. Level-up offer logic (`Assets/Scripts/Character/Abilities/AbilityManager.cs`)

### 6.1 Trigger

* Leveling up runs `Character.LevelUpCoroutine` (`Character.cs:157-172`). It does `currentLevel++` **before** opening the dialog, so offers use the new level.
* It then calls `AbilitySelectionDialog.Open()` (`Assets/Scripts/UI/AbilitySelectionDialog.cs:30-51`). That sets `Time.timeScale = 0`, calls `SelectAbilities()`, and spawns cards with a `cardPopupDelay` stagger of 0.1 s per card (scene value, `Level 1.unity:8616`).
* Several level-ups from one gem are queued and shown one at a time.

### 6.2 SelectAbilities (lines 80-120), exactly

```
availOwned = remove from ownedAbilities every ability with RequirementsMet()   (l.85, 162-178)
availNew   = remove from newAbilities   every ability with RequirementsMet()   (l.86)
total      = 3 + (Random.Range(0,1) < FourthChance ? 1 : 0)                    (l.89)
repeat min(availOwned.Count, 2) times:                                          (l.92-97)
    if Random.Range(0,1) < OwnedChance:  offer += Pull(availOwned)
k = min(total - offer.Count, availNew.Count);  repeat k: offer += Pull(availNew) (l.100-105)
while offer.Count < total and availOwned not empty: offer += Pull(availOwned)   (l.108-111)
put all unpicked availNew / availOwned back into newAbilities / ownedAbilities  (l.114-117)
return offer   // display order: owned-preference picks, then new picks, then owned fillers (no shuffle)
```

* **FourthChance** = `1 − 1/Luck` (l.213-216).
* **OwnedChance** = `1 + 0.3·x − 1/Luck`, where the **parity factor** x = 2 if `CurrentLevel % 2 == 0`, else 1 (l.204-208).
* **Pull** (l.183-198) is weighted sampling without replacement. It takes `r = Random.Range(0, ΣDropWeight)` and returns the first ability whose running cumulative weight exceeds `r`, removing it from the pool. Weights: 50 for all, 25 for Projectile Speed+.
* `Random.Range(0, 1) < chance` is used for both chances (l.221-224). A chance ≥ 1 is effectively always true.
* The line 108 loop condition `i - selectedAbilities.Count < availableOwnedAbilities.Count` always evaluates as `0 < Count`. It works only because each Pull shrinks the pool. Intent: "fill while owned upgrades remain".

| Luck | FourthChance | OwnedChance (odd level) | OwnedChance (even level) |
|---|---|---|---|
| 1 ("Blue", Test 1) | 0 (always 3 cards) | 0.3 | 0.6 |
| 2 (Test 2) | 0.5 | 0.8 | 1.1 (always) |

### 6.3 Eligibility, max level and duplicates

* Weapons and healers are offered while `level < maxLevel`. Max level is 5 for every pool ability (four-entry arrays + 1). The Sword is level 1/1 and never offered.
* Passives are offered while `level < 5` and their in-use counter > 0.
* Each ability is a **single instance** that lives in exactly one place: `newAbilities` (not owned), `ownedAbilities`, or the currently displayed list. Pull removes from the working pool, so **one offer never contains duplicates**.
* Starting abilities are never put in `newAbilities` (l.53). `FastList.Add` also rejects duplicates (`Assets/Scripts/Utilities/FastList.cs:22-26`).
* After a choice: `AbilityCard.Selected()` → `ability.Select()` → `Close()`. `Close()` runs `ReturnAbilities(displayedAbilities)` (`AbilitySelectionDialog.cs:72-80`, `AbilityManager.cs:122-135`), which sends each card back to `ownedAbilities` if it is now owned, otherwise to `newAbilities`.
* Example. "Blue" at the first level-up (level 2):
  * The Sword is maxed, so there are no owned candidates.
  * The 3 cards are drawn uniformly (all weight 50) from 16 candidates: the 11 pool weapons/healers plus the 5 passives eligible from the Sword's value types (Damage+, Knockback+, Cooldown+, Armor+, Speed+).
  * AOE+, Projectiles+ and Projectile Speed+ stay hidden until a weapon with that value type is owned.

### 6.4 Pool exhaustion

* If fewer abilities are eligible than `total`, fewer cards are shown (1–2).
* If **none** are eligible on a level-up, no dialog is shown. Instead a **Failsafe Chest** spawns 1 unit above the player (`AbilitySelectionDialog.cs:44-50`, failsafe chest from `Level 1.unity:8615` → `Assets/Blueprints/Chests/Failsafe Chest.asset`). Its loot table entries: coin `coinType 50` dropChance 0.25, magnet 0.25, health 0.25, bomb 0.25.
* "Blue" can make 95 picks in total (19 pool abilities × 5).
* **Ability chests.** `Boss Chest.asset` has `abilityChest: 1` and is dropped by Mini Boss and Final Boss. Opening it calls `Open(false)`: a normal offer with no failsafe. If `HasAvailableAbilities()` is false, it drops loot instead (`Assets/Scripts/Gameplay/Chest.cs:64-70`). `Default Chest` and `Failsafe Chest` are `abilityChest: 0`.

---

## 7. Character stats

Field definitions: `Assets/Scripts/ScriptableObjects/CharacterBlueprint.cs:8-19`. All three blueprints are offered in the main menu (`Main Menu.unity:1418-1421`).

| Blueprint (Assets/Blueprints/Characters) | name | owned | cost | hp | recovery | armor | movespeed | luck | acceleration | startingAbilities |
|---|---|---|---|---|---|---|---|---|---|---|
| Main Character Blueprint (l.15-31) | Blue | 1 | 999 | 100 | 0 | 0 | 1.15 | 1 | 50 | Fixed Direction Stab Ability |
| Test Character Blueprint 1 (l.15-34) | Test | 1 | 999 | 50 | 0 | 0 | 1 | 1 | 50 | Bazooka Gun, Molotov, Book, Dagger |
| Test Character Blueprint 2 (l.15-33) | Test | 0 | 799 | 110 | 0 | 0 | 1.15 | 2 | 50 | Bat, Lightsaber, Grenade |

### 7.1 Luck

Luck is used **only** in the offer formulas (section 6). It does not affect drops, crits or anything else. Luck ≤ 1 gives a FourthChance ≤ 0.

### 7.2 Armor (`Character.cs:184-209`)

* Flat reduction applied to every incoming hit:
  * `if armor >= damage: damage = min(damage, 1)`. So a hit is never reduced below 1 unless it was already below 1, and a 0-damage knockback stays 0.
  * Otherwise `damage -= armor`.
* Armor is an int: blueprint armor plus Armor+ (+1 per pick, max +5).
* After mitigation the hit also applies knockback to the player: `rb.velocity += knockback·sqrt(drag)`.

### 7.3 Movement speed (`Character.cs:97-100, 115-123, 257-260`)

* Each FixedUpdate: `velocity += moveDir·acceleration·dt`. Drag `rb.drag = acceleration / movespeed²`.
* Box2D linear damping makes the terminal speed `acceleration/drag = movespeed²` u/s:
  * "Blue": 1.15² = **1.3225 u/s**. Test 1: 1.0.
  * Each Speed+ pick multiplies movespeed by 1.1, so top speed rises ×1.21. Top speeds by pick: 1.600, 1.936, 2.343, 2.835, 3.430 u/s.
* The main menu shows `movespeed/1.15 × 100 %` (`Assets/Scripts/Main Menu/CharacterCard.cs:53`).

### 7.4 Max health

* Max health is `characterBlueprint.hp`. Nothing raises it.
* `GainHealth` clamps to it (`Character.cs:244-250`). It is used by Recovery, Lifesteal and pickups.
* Starting HP = max. The blueprint's `recovery` field is **never read**, so there is no innate regen.

### 7.5 Other player data used by abilities (scene `Level 1.unity`)

* The player uses the `Character` component (not `MainCharacter`, which is an empty subclass).
* CenterTransform local offset (0, 0.32) (l.20423 block). Projectiles, boomerangs and throwables spawn here, and melee boxes are measured from here. Book orbit, throw targets and the targeting search center use the root (feet).
* Look direction = last non-zero, normalized movement input (`Character.cs:115-119`). The initial value is `Vector2.right`. No separate aim input is bound; only `SetMoveDirection` is wired.

---

## 8. Bugs and quirks noticed

| # | Where | Issue | Effect |
|---|---|---|---|
| 1 | `BookAbility.cs:13, 42` | `radius` (UpgradeableAOE 1.35, +10 % per level) is never read. The orbit radius is hard-coded to 1 (unit circle under the player root). | The Axe's radius upgrades and **AOE+ do nothing for it**. Owning the Axe still makes AOE+ eligible (`RegisterInUse`), and the card still shows "AOE: +10%". |
| 2 | `Bazooka Gun Ability.prefab:5069-5075` | `firerate` upgrades are `-0.25` ×4. | Each level fires rockets **slower** (spacing 1 → 3.16 s) and aims slower (0.9/firerate). The period grows from 4 s to ~17.8 s at L5, which cancels much of the rocket-count gain. Probably a sign error. |
| 3 | `BazookaGunAbility.cs:56, 62` | `tScaled = t/tMax` is computed but `EaseOutBack(t)` uses raw seconds. | The aim easing never completes when tMax < 1 and overshoots when tMax > 1 (L4–L5). Visual only, because the launch vector is computed separately. |
| 4 | `FixedDirectionStabAbility.cs:15` | `LookDirection.x > 0 ? right : left`. | Moving straight up or down (x == 0) always stabs **left**, while the sprite faces right (`Character.cs:112` flips only for x < 0). |
| 5 | `MolotovFire.cs:26-29` + `MolotovThrowable.cs:40-45` | Fire hits Monster Legs colliders, which stay enabled during the death animation (`Monster.cs:136` disables only the hitbox). | `TakeDamage` is ignored for dead monsters (`Monster.cs:107`), but `OnDealDamage` still fires. That inflates the damage stat and gives free Lifesteal procs on corpses. |
| 6 | `DaggerAbility.cs:28-31` | If a bleeding monster is killed by something else, the next tick still raises `OnDealDamage` before the `HP <= 0` break. `OnKilled` fires only after the death animation (`Monster.cs:170`). | Phantom damage and Lifesteal rolls. |
| 7 | `DaggerAbility.cs:18` | Every hit adds a new closure to `monster.OnKilled`, removed only on death. | Listeners pile up on long-lived targets (bosses). |
| 8 | `AbilityManager.cs:185, 190, 196-197` | `Random.Range(float, float)` is max-inclusive. If `r == Weight`, nothing satisfies `r < cumulative`. | `PullAbility` logs an error and returns null, giving a null card and a NullReferenceException in `AbilityCard.Init`. Astronomically rare. |
| 9 | `AbilityManager.cs:108` | The loop condition is effectively `availOwned.Count > 0` (see 6.2). | Works by accident. Port the intent, not the expression. |
| 10 | `AbilitySelectionDialog.cs:30-51` | A re-entrant `Open()` while already open overwrites `displayedAbilities` without returning the previous cards. | Those abilities would vanish from all pools for the rest of the run. Possible only if a chest's `Open(false)` (`Chest.cs:70`) and a level-up `Open()` land on the same frame. |
| 11 | `LevelManager.cs:32-35` | Starting abilities are `Select()`-ed in `AbilityManager.Init` **before** `Character.Init` registers move speed and armor. | Latent: a passive used as a starting ability would have no effect, and `IceSkatesAbility.Select` would throw a NullReferenceException in `UpdateMoveSpeed` (`Character.cs:259`, `movementSpeed` still null). No current blueprint does this. |
| 12 | `BoomerangAbility.cs:60-61` | The `OnHitDamageable` listener is added after `Throw()`, whose coroutine runs its first cast synchronously. | A monster hit on the very first frame is not reported to `OnDealDamage` (stats and Lifesteal). |
| 13 | `Projectile.cs:109-124` + masks 1088 | AK-47, Shuriken and Bazooka also target the Chest layer. A chest is not IDamageable, so the shot goes to `HitNothing`. | Chests **absorb bullets and detonate rockets**. |
| 14 | `Projectile.cs:115` | Uses `collider.transform.parent.TryGetComponent` without a null check. | A NullReferenceException if a target-layer collider has no parent. It does not happen with the current prefabs. |
| 15 | `Projectile.cs:14, 67, 73-76` | `despawnTime` and off-screen despawn are commented out. | Projectiles live until max distance, speed 0 or a hit. |
| 16 | `Throwable.cs:119-120` | Rolling speed ×0.95 and spin ×0.99 **per frame**. | Grenade roll distance depends on frame rate (small effect). |
| 17 | `Throwable.cs:138-147` | `ComputeThrowTime` sums b^1..b^N instead of b^0..b^(N−1). | `ThrowTime` is wrong. Only a boss uses it (`GrenadeBossAbility.cs:52`); no player ability does. |
| 18 | `Throwable.cs:44` | The `timeInAir` argument of `Setup` is ignored. | Harmless. |
| 19 | `StabAbility.cs:28-69` | If the period drops below stab + retract time (0.5 s), the coroutines fight over the shared weapon sprite. Example: Dagger with max Cooldown+, 0.2349 + 0.25 = 0.485 s. | The visual can be hidden or mis-scaled. Damage is unaffected. |
| 20 | `GravityWellAbility.cs`, `GarlicAbility.cs`, `ShurikenAbility.cs`, `SlashAbility.cs:69-72` | Dead code or unused fields. The Shuriken prefab uses `GunAbility`. | – |
| 21 | `CharacterBlueprint.cs:12` | `recovery` is never read. | No innate regen despite the field. |
| 22 | (possible, unverified) `Projectile.cs:109-124` | The collider is disabled inside `OnTriggerEnter2D`. If two contacts arrive in the same physics step, both could be processed. | A double hit and a double pool release (ObjectPool `collectionCheck` exception). Not confirmed. |
| 23 | Cosmetic | AOE Upgrade uses the built-in placeholder sprite (`image: {fileID: 10913…}`). The English string "Profectile Speed" has a typo (`Upgradeable Values_en.asset:50`). | – |

---

## 9. Porting checklist for the new game

* Instantiate and register **every** pool ability at run start so passives pre-buff unowned weapons, or reproduce the same result another way.
* Keep the float compounding (`×(1+u)`) and the int additive models. Keep `projectilesPer` (the AK-47 gets +5 bullets per count step).
* Period = cooldown + burst duration. The first attack fires on the frame the weapon is acquired.
* Offer: 3 cards plus a fourth with chance `1 − 1/luck`. Up to 2 owned-upgrade slots, each with chance `1 + 0.3·x − 1/luck` (x = 2 on even levels). Fill the rest with new abilities by rarity weight, then with owned ones. No duplicates. If nothing is eligible, spawn the failsafe chest.
* Rounding: the Dagger uses **banker's rounding** (`RoundToInt(4.5) = 4`); the Molotov uses `CeilToInt`.
* Movement: terminal speed = movespeed² under the drag model. If you use a direct speed instead, convert (Blue = 1.3225 u/s).
* Decide whether to fix bugs 1–6 deliberately rather than copying them, for example a working Axe radius, a positive Bazooka fire rate, and keeping the last horizontal facing for the left/right weapon.
