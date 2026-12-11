# Reference Analysis: Enemies, Bosses, Spawning and Wave Data

Reference project: `VampireSurvivorsClone-main` (MIT, Unity 2021.3.21f1).
All paths are relative to the reference root `C:/Users/jhad1/Downloads/VampireSurvivorsClone-main/VampireSurvivorsClone-main`.
Method: files were only read (YAML and C#). Nothing was executed, built or opened in Unity.
Numbers are quoted exactly as they appear in the YAML. Anything computed from them is marked **(derived)**.
Role labels (T1 Melee, Ranged Shooter, etc.) are neutral names you can re-theme. The original asset names are listed next to them.

---

## 0. Conventions and lookup data

### 0.1 Physics layers (`ProjectSettings/TagManager.asset:7-39`)

| Index | Layer name | What uses it |
|---|---|---|
| 6 | Monster Full | Monster child `Sprite / Hitbox`. It gets a trigger BoxCollider2D at runtime (`Monster.cs:46-47`). Player weapons hit this. |
| 7 | Monster Legs | Monster root (non-trigger CircleCollider2D + Rigidbody2D) and the monster `Shadow` child |
| 8 | Player Full | Player child `Full Hitbox`: trigger BoxCollider2D size (0.5, 0.7), local y 0.329 (`Assets/Scenes/Game/Level 1.unity:1747, 1754-1760`) |
| 9 | Player Legs | Player root `角色`: non-trigger CircleCollider2D r 0.25, trigger CircleCollider2D r 0.4 at offset (0, 0.3), Rigidbody2D mass 99999 (`Level 1.unity:2582-2610, 2791-2800`) |
| 10 | Chest | Chest prefab root `寶箱`: non-trigger circle r 0.1, trigger box (0.35, 0.18), kinematic Rigidbody2D (`Assets/Prefabs/Chest/寶箱.prefab:16, 62-106`) |

LayerMask values used in the enemy data:

| m_Bits | Layers |
|---|---|
| 512 | Player Legs (9) |
| 256 | Player Full (8) |
| 1280 | Player Full (8) + Chest (10) |
| 320 | Player Full (8) + Monster Full (6) |

Other physics settings:
- 2D physics: every layer collides with every layer (`m_LayerCollisionMatrix` is all `f`), `m_QueriesHitTriggers: 1`, `m_AutoSyncTransforms: 0` (`ProjectSettings/Physics2DSettings.asset:42-56`).
- Fixed timestep: 0.02 s (`ProjectSettings/TimeManager.asset:6`).
- Unity 2D: `OnCollision*2D` fires only for non-trigger pairs. If either collider is a trigger, `OnTrigger*2D` fires instead.

### 0.2 GUID to asset resolution (every enemy-related reference)

| GUID | Asset |
|---|---|
| 1f1ae058c390b426495056b39e15d543 | `Assets/Scripts/ScriptableObjects/Monsters/MeleeMonsterBlueprint.cs` |
| 33049c3ba50a14ac2a73f663757e4fbb | `.../RangedMonsterBlueprint.cs` |
| 886213a69dd33422f94e65656863fa3e | `.../ThrowingMonsterBlueprint.cs` |
| c2482e0a3354246199a4819e8c09cfaf | `.../BoomerangMonsterBlueprint.cs` |
| f2d5e26e1683b468ab18460096a144c8 | `.../BossMonsterBlueprint.cs` |
| b94449d710f83429796c060423fde854 | `Assets/Scripts/ScriptableObjects/LevelBlueprint.cs` |
| 37536bfe5593547289059f7ed4dff33e | `Assets/Scripts/Monsters/MeleeMonster.cs` |
| 5efb7a6479ed04f9b98b0e36bdb7d267 | `Assets/Scripts/Monsters/RangedMonster.cs` |
| 14fcb5dc5efc34164a8283c36d6ec035 | `Assets/Scripts/Monsters/ThrowingMonster.cs` |
| d67a91446ad7843d0a0651874fb315ba | `Assets/Scripts/Monsters/BoomerangMonster.cs` |
| c5257868ca17f431483360dcf35d2517 | `Assets/Scripts/Monsters/BossMonster.cs` |
| 4b8b0cd707b3649148fef4f103528451 | `.../Boss Abilities/WalkBossAbility.cs` |
| c1ffc7b57a84542e5a67e039a012d6b0 | `.../Boss Abilities/ChargeBossAbility.cs` |
| d7969d252981444d3a16734902ec1463 | `.../Boss Abilities/ShotgunBossAbility.cs` |
| cd21876e230c846f3bdd5c5759db1ad5 | `.../Boss Abilities/GrenadeBossAbility.cs` |
| 8506ea46f3b044166909c352e97a246f | `.../Boss Abilities/BulletHellBossAbility.cs` |
| f811c188e630842a2b86bbc69a1d2cda | `Assets/Scripts/Utilities/SpriteAnimator.cs` |
| ed3433aa194444a658c9ce2afbf52af0 | `Assets/Scripts/Projectiles/Projectile.cs` |
| c96321f89031444d9809613fe139897f | `Assets/Scripts/Throwables/GravityThrowable.cs` |
| 552d866e39f584deb8286d6545b66736 | `Assets/Scripts/Throwables/GrenadeThrowable.cs` |
| 230b876a9e97346e2baf98439c9e0098 | `Assets/Scripts/Boomerangs/Boomerang.cs` |
| 12adb3a92ed404612906d2c1fe4b586e | `Assets/Prefabs/Monsters/Default Melee Monster.prefab` |
| dfcf798c11f284752815ead20a8dbaeb | `Assets/Prefabs/Monsters/Default Ranged Monster.prefab` |
| b21d49c07805e4c2c8cab56371c5aad6 | `Assets/Prefabs/Monsters/Default Boomerang Monster.prefab` |
| f221b6d092ee543038a69c17c526bab0 | `Assets/Prefabs/Monsters/Default Throwing Monster.prefab` |
| bf088821f793b4654a2ba39cb4266ae9 | `Assets/Prefabs/Monsters/Default Boss Monster.prefab` |
| 88e5d6bdd8d834beda5df6f67ea9f117 | `Assets/Prefabs/Monsters/Monster Death Particles.prefab` |
| 3440285163500438fba0dba88b03a6ee | `Assets/Prefabs/Monsters/Boss Abilities/Charge Boss Ability.prefab` |
| c7b1743ed4bf54f77b6c080991dceb67 | `.../Boss Abilities/Shotgun Boss Ability.prefab` |
| 40d7a53849f9a4bf590a08e1f36a65dc | `.../Boss Abilities/Grenade Boss Ability.prefab` |
| cc96bcabab46e43f99ddb4181af0a3a6 | `.../Boss Abilities/Walk Boss Ability.prefab` |
| 0b8d1c1f6626948409d9a811d855d54a | `.../Boss Abilities/Bullet Hell Boss Ability.prefab`. Not referenced by any asset. |
| 1d1547b98475241e798c26597f6553a5 | `Assets/Blueprints/Monsters/Melee/初級小兵.asset` |
| 03a9f1276c78f4503b3757f7e14adbed | `Assets/Blueprints/Monsters/Melee/中級小兵.asset` |
| 1b3587b35d7cb4a008d17889617a4db5 | `Assets/Blueprints/Monsters/Melee/高級小兵.asset` |
| 38f13c65830f840f99434d21ce75baef | `Assets/Blueprints/Monsters/Ranged/射擊小兵.asset` |
| 0c81abe360d964c53b7e90be45a30ca5 | `Assets/Blueprints/Monsters/Boomerang/Boomerang Monster.asset` |
| f2518533fe52946a188a4e6a74ecff6e | `Assets/Blueprints/Monsters/Throwing/Gravity Monster.asset` |
| 6aa76d11a438f4bd0aab1e7b138ef8f9 | `Assets/Blueprints/Monsters/Boss/Mini Boss.asset` |
| f8c41435c677742d699bbf048ae85731 | `Assets/Blueprints/Monsters/Boss/Final Boss.asset` |
| 05da18cc29e0549b094ccd6c62ca69e5 | `Assets/Prefabs/Projectiles/Bullet.prefab` |
| 6661e2369349241e8a016e87a4ff8c57 | `Assets/Prefabs/Projectiles/Shotgun Pellet.prefab` |
| 581c3629592bd4e348262df2e1facc62 | `Assets/Prefabs/Projectiles/Throwables/Gravity Well.prefab` |
| 92e4859746b3543d3979816ed1293839 | `Assets/Prefabs/Projectiles/Throwables/Boss Grenade.prefab` |
| 1f463c2ded0b041a385a6795f9026ebe | `Assets/Prefabs/Projectiles/Boomerangs/Enemy Boomerang.prefab` |
| 7306af3f2b7df4c818a7f7d847d30570 | `Assets/Blueprints/Chests/Default Chest.asset` |
| 09c76747ee6d04f4d8f3605d2a164718 | `Assets/Blueprints/Chests/Boss Chest.asset` |
| 4a53ef156a05949b693de4f347057d87 | `Assets/Sprites/Monsters/CrabOrange.png` (T1) |
| d6a1eaefc567d4af7931ddc84b58ffa8 | `Assets/Sprites/Monsters/Alien.png` (T2) |
| 01d988dc08ce748e983e648b8ac1d653 | `Assets/Sprites/Monsters/PunchMonster.png` (T3) |
| 02288e18bb6844bd09c390d973e71969 | `Assets/Sprites/Monsters/GhostFairy.png` (Ranged) |
| eca16508fe74f4f5fa8d6de6667f30c4 | `Assets/Sprites/Monsters/WizardMonster.png` (Gravity) |
| daaedef1b578f44278f11eaff39582d7 | `Assets/Sprites/Monsters/NailHead.png` (Boomerang) |
| 7e513dbfca8774c7c89285ffb164b2a5 | `Assets/Sprites/Monsters/MiniBoss.png` |
| a1934d8b81b1b463789e100d3936db4f | `Assets/Sprites/Monsters/Boss.png` |
| 4348fe5ea103a41bd9779c159297602c | `Assets/Materials/White Sprite.mat` (hit flash) |
| 6e8eea0ed92094605ac676c1b177e375 | `Assets/Materials/Dissolve.mat`. Assigned but never used; the code that used it is commented out. |
| 42b11be826072496a9d57814c0ca6576 | `Assets/Textures/Backgrounds/DirtTile.png` (Level 1 background) |
| ef38aa5dbbc5a456591de268af081efc | `Assets/Textures/Backgrounds/DirtTileReddish.png` (Test Level background) |
| a86470a33a6bf42c4b3595704624658b, 311925a002f4447b3a28927169b83ea6 | Shadow sprite and charge-indicator sprite. No `.meta` in the repo; probably built-in or package sprites. |

`Assets/Sprites/Monsters/CrabRed.png` and `ExplosiveGuy.png` exist, but nothing references them.

### 0.3 Scene values that matter (`Assets/Scenes/Game/Level 1.unity`)

- `LevelManager.levelBlueprint` = `Level 1.asset` (line 19397). `Test Level.asset` (GUID 6dd215ba104914044aefbcbc17340963) is not referenced anywhere.
- `EntityManager` (lines 13982-13998):
  - `monsterSpawnBufferDistance: 0.5`
  - `playerDirectionSpawnWeight: 5`
  - `chestSpawnRange: 10` (the code default is 5, `EntityManager.cs:18`)
  - `gridSize: {x: 10, y: 10}`
  - `gridDimensions: {x: 10, y: 10}`
- Character Camera:
  - It is a child of the player root at local (0, 0, -10), so it is always centred on the player.
  - The serialized orthographic size is 3.5 (line 1100). `CharacterCamera` overwrites it in `Awake`: `orthographicSize = width / aspect` with `width: 5` (line 1151; `Assets/Scripts/Utilities/CharacterCamera.cs:15`).
  - Result **(derived)**: the visible world width is always 10 units. The height is 10/aspect (5.625 at 16:9).

---

## 1. Monster blueprints

### 1.1 Blueprint classes and which fields the code actually uses

`MonsterBlueprint` (`Assets/Scripts/ScriptableObjects/Monsters/MonsterBlueprint.cs:5-22`) has these fields: `name`, `hp`, `atk`, `recovery`, `armor`, `atkspeed`, `movespeed`, `acceleration`, `gemLootTable`, `coinLootTable`, `walkSpriteSequence`, `walkFrameTime`.

Subclasses:
- `MeleeMonsterBlueprint`: `meleeLayer`
- `RangedMonsterBlueprint`: `projectilePrefab`, `targetLayer`, `projectileSpeed`, `range`, `timeAllowedOutsideRange`
- `ThrowingMonsterBlueprint`: `throwablePrefab`, `targetLayer`, `range`, `timeAllowedOutsideRange`
- `BoomerangMonsterBlueprint`: `boomerangPrefab`, `targetLayer`, `boomerangDamage`, `boomerangAttackSpeed`, `range`, `throwRange`, `throwTime`
- `BossMonsterBlueprint`: `abilityPrefabs[]`, `meleeLayer`, `meleeDamage`, `meleeKnockback`, `meleeAttackDelay`, `chestBlueprint`

Fields that are never read for monsters:
- `name`, `recovery`, `armor` (no code reads them).
- Boss `atk` and `atkspeed`. Bosses use `meleeDamage` and `meleeAttackDelay` instead.
- Gravity Monster `atk`. It is passed to the throwable, but `GravityThrowable` never applies damage.

### 1.2 Core stats (all 8 blueprints)

Asset line numbers are the same in every monster asset: `hp` line 16, `atk` 17, `recovery` 18, `armor` 19, `atkspeed` 20, `movespeed` 21, `acceleration` 22.

| Role (original asset name) | Asset | serialized `name` | Family / prefab | hp | atk | atkspeed (interval = 1/atkspeed) | movespeed | acceleration | recovery | armor |
|---|---|---|---|---|---|---|---|---|---|---|
| **T1 Melee** (初級小兵 "junior minion") | `Melee/初級小兵.asset` | 初級小兵 | Melee / Default Melee Monster | 10 | 2 | 2 (0.5 s) | 0.7 | 5 | 0 | 0 |
| **T2 Melee** (中級小兵 "intermediate minion") | `Melee/中級小兵.asset` | 中級小兵 | Melee / Default Melee Monster | 30 | 5 | 2 (0.5 s) | 0.65 | 5 | 0 | 0 |
| **T3 Melee** (高級小兵 "senior minion") | `Melee/高級小兵.asset` | 高級小兵 | Melee / Default Melee Monster | 50 | 10 | 2 (0.5 s) | 0.6 | 5 | 0 | 0 |
| **Ranged Shooter** (射擊小兵 "shooting minion") | `Ranged/射擊小兵.asset` | Ranged Monster | Ranged / Default Ranged Monster | 25 | 4 (bullet damage) | 0.5 (2 s) | 0.9 | 5 | 0 | 0 |
| **Gravity Thrower** | `Throwing/Gravity Monster.asset` | Gravity | Throwing / Default Throwing Monster | 10 | 10 (never applied) | 0.3 (3.333 s) | 0.5 | **0** | 0 | 0 |
| **Boomerang Thrower** | `Boomerang/Boomerang Monster.asset` | Boomerang Monster | Boomerang / Default Boomerang Monster | 45 | 10 (contact; never applied, see Bug B1) | 2 (contact; never applied) | 0.7 | 5 | 0 | 0 |
| **Mini Boss** | `Boss/Mini Boss.asset` | Shotgun Boss | Boss / Default Boss Monster | 250 | 10 (unused) | 1 (unused) | 0.9 | 5 | 0 | 0 |
| **Final Boss** | `Boss/Final Boss.asset` | Shotgun Boss | Boss / Default Boss Monster | 500 | 10 (unused) | 1 (unused) | 1 | 5 | 0 | 0 |

**Derived movement physics.** See section 2.2 for the formulas. Each spawn samples `spd = U[movespeed-0.1, movespeed+0.1]`, sets `drag = acceleration/spd²`, and the terminal speed is about spd².

| Role | spd sample range | drag at nominal spd | terminal speed ≈ spd² (min / nominal / max), u/s | knockback multiplier √drag (nominal) |
|---|---|---|---|---|
| T1 Melee | 0.6–0.8 | 10.204 | 0.36 / 0.49 / 0.64 | 3.194 |
| T2 Melee | 0.55–0.75 | 11.834 | 0.3025 / 0.4225 / 0.5625 | 3.440 |
| T3 Melee | 0.5–0.7 | 13.889 | 0.25 / 0.36 / 0.49 | 3.727 |
| Ranged | 0.8–1.0 | 6.173 | 0.64 / 0.81 / 1.0 | 2.485 |
| Gravity | 0.4–0.6 | **0** | never self-propelled (acceleration 0) | **0** (immune to knockback) |
| Boomerang | 0.6–0.8 | 10.204 | 0.36 / 0.49 / 0.64 out of range; half that (about 0.245 nominal) in range | 3.194 |
| Mini Boss | 0.8–1.0 | 6.173 | 0.64 / 0.81 / 1.0 | 2.485 |
| Final Boss | 0.9–1.1 | 5.0 | 0.81 / 1.0 / 1.21 | 2.236 |

### 1.3 Family-specific blueprint settings

| Role | Field (asset line) | Value |
|---|---|---|
| T1/T2/T3 Melee | `meleeLayer` (45-47) | m_Bits 512 = Player Legs |
| Ranged | `projectilePrefab` (45) | `Bullet.prefab` |
| Ranged | `targetLayer` (46-48) | 1280 = Player Full + Chest |
| Ranged | `projectileSpeed` (49) | 3 |
| Ranged | `range` (50) | 2 |
| Ranged | `timeAllowedOutsideRange` (51) | 2 |
| Gravity | `throwablePrefab` (39) | `Gravity Well.prefab` |
| Gravity | `targetLayer` (40-42) | 320 = Player Full + Monster Full (the well also pulls monsters) |
| Gravity | `range` (43) | 3.25 |
| Gravity | `timeAllowedOutsideRange` (44) | 1 |
| Boomerang | `boomerangPrefab` (42) | `Enemy Boomerang.prefab` |
| Boomerang | `targetLayer` (43-45) | 256 = Player Full |
| Boomerang | `boomerangDamage` (46) | 5 |
| Boomerang | `boomerangAttackSpeed` (47) | 0.3 (one throw per 3.333 s) |
| Boomerang | `range` (48) | 2.5 |
| Boomerang | `throwRange` (49) | 3 |
| Boomerang | `throwTime` (50) | 1.2 (per leg: 1.2 s out and 1.2 s back) |
| Final Boss | `abilityPrefabs` (39-42) | Charge, Shotgun, Grenade |
| Final Boss | `meleeLayer` (43-45) | 512 |
| Final Boss | `meleeDamage` (46) | 20 |
| Final Boss | `meleeKnockback` (47) | 2 |
| Final Boss | `meleeAttackDelay` (48) | 0.25 |
| Final Boss | `chestBlueprint` (49) | Boss Chest |
| Mini Boss | `abilityPrefabs` (39-41) | Charge, Walk |
| Mini Boss | `meleeLayer` (42-44) | 512 |
| Mini Boss | `meleeDamage` (45) | 20 |
| Mini Boss | `meleeKnockback` (46) | 2 |
| Mini Boss | `meleeAttackDelay` (47) | 0.25 |
| Mini Boss | `chestBlueprint` (48) | Boss Chest |

### 1.4 Loot tables

Enums:
- `GemType` (`Assets/Scripts/Collectables/ExpGem.cs:6-12`): White1 = 1, Blue2 = 2, Green10 = 10, Red50 = 50. The XP gained equals the enum value (`ExpGem.cs:47`).
- `CoinType` (`Assets/Scripts/Collectables/Coin.cs:5-12`): Bronze1 = 1, Silver2 = 2, Gold5 = 5, Pouch30 = 30, Bag50 = 50. The coins gained equal the enum value (`EntityManager.cs:313`).
- The YAML `item:` holds the enum integer. The hidden per-entry `coinType` field (`Assets/Scripts/Utilities/Loot.cs:11-12`) is irrelevant for monster drops.

How a roll works (`Assets/Scripts/Utilities/LootTable.cs:13-45`, `TryDropLoot`):
- One `r = Random.Range(0f, 1f)` per table. Note that this float Random.Range includes its maximum.
- Walk the entries in order, adding up `dropChance`. The first entry where `r < cumulative` drops. If none matches, nothing drops.
- The gem table and the coin table are rolled independently (`Monster.cs:175-181`).
- Loot spawns at the monster's position at the moment of death, with the spawn animation.
- Loot drops only when `killedByPlayer` is true (`Monster.cs:140-141`).

| Role | Gem (asset lines 23-27) | Coin entries (asset lines 28+) | P(no coin) | E[XP]/kill (derived) | E[coins]/kill (derived) |
|---|---|---|---|---|---|
| T1 Melee | White1 (1 XP), 0.9 | Bronze1 0.15, Silver2 0.03, Gold5 0.01 | 0.81 | 0.9 | 0.26 |
| T2 Melee | Blue2 (2), 0.3 | Bronze1 0.15, Silver2 0.03, Gold5 0.01 | 0.81 | 0.6 | 0.26 |
| T3 Melee | Green10 (10), 0.1 | Bronze1 0.15, Silver2 0.03, Gold5 0.01 | 0.81 | 1.0 | 0.26 |
| Ranged | Blue2 (2), 0.9 | Bronze1 0.4, Silver2 0.09, Gold5 0.01 | 0.50 | 1.8 | 0.63 |
| Gravity | Green10 (10), 0.5 | Gold5 0.1 | 0.90 | 5.0 | 0.5 |
| Boomerang | Green10 (10), 0.4 | Gold5 0.2, Pouch30 0.01 | 0.79 | 4.0 | 1.3 |
| Mini Boss | Red50 (50), 1 | Bag50, 1 | 0 | 50 | 50 |
| Final Boss | Red50 (50), 1 | Bag50, 1 | 0 | 50 | 50. In practice not collectable, see B6. |

Both bosses also spawn their `chestBlueprint` (Boss Chest) at their death position (`BossMonster.cs:77-82`).

Chest contents (outside this area, included for completeness; `Assets/Blueprints/Chests/*.asset` lines 15-38):

**Boss Chest**
- `abilityChest: 1`. If the player still has abilities available, opening it shows the ability-selection dialog instead of loot (`Assets/Scripts/Gameplay/Chest.cs:64-70`).
- Otherwise the loot roll uses `DropLootObject`: 50% gold-coin prefab with coinType 50, 50% Health.

**Default Chest**
- `abilityChest: 0`.
- Entries in order: Coin Pouch30 0, Coin Bag50 0.25, Red Potion 0.12, Magnet 0.11, Health 1, Bomb 0.43.
- Effective odds (derived): Bag50 25%, Red Potion 12%, Magnet 11%, Health 52%. Bomb can never drop, because the cumulative total passes 1 at the Health entry.

### 1.5 Sprites and animation

All sheets share these settings:
- Sprite Mode Multiple, point filtering (`filterMode: 0`).
- Every frame's pivot is bottom-centre (`alignment: 7`, `pivot {x: 0.5, y: 0}`) (`Assets/Sprites/Monsters/*.png.meta`).
- 4 walk frames per monster.

| Role | Sheet | PPU | Frame size (px) | walkFrameTime (asset line) | ≈ world size w×h (derived) | Legs collider radius = hitbox width/2.5 (derived) |
|---|---|---|---|---|---|---|
| T1 Melee | CrabOrange.png | 48 | 24×22 | 0.2 (44) | 0.5 × 0.458 | 0.2 |
| T2 Melee | Alien.png | 48 | 24×24 | 0.2 (44) | 0.5 × 0.5 | 0.2 |
| T3 Melee | PunchMonster.png | 48 | 24×24 | 0.2 (44) | 0.5 × 0.5 | 0.2 |
| Ranged | GhostFairy.png | 48 | frame 0 is 24×20; frames 1-3 are 24×24 | 0.2 (44) | 0.5 × 0.417 or 0.5 | 0.2 |
| Gravity | WizardMonster.png | 48 | 24×24 | 0.15 (38) | 0.5 × 0.5 | 0.2 |
| Boomerang | NailHead.png | 48 | 24×20 | 0.15 (41) | 0.5 × 0.417 | 0.2 |
| Mini Boss | MiniBoss.png | **24** | 24×24 | 0.2 (38) | 1.0 × 1.0 | 0.4 |
| Final Boss | Boss.png | 48 | 48×46 | 0.2 (38) | 1.0 × 0.958 | 0.4 |

How the world sizes come about:
- The hitbox is sized from `SpriteRenderer.bounds` at spawn (`Monster.cs:75-77`). The sizes above assume those bounds equal the sprite rect divided by PPU. Unity may report tighter mesh bounds, so treat them as upper bounds.

Animation (`Assets/Scripts/Utilities/SpriteAnimator.cs`):
- `Init(seq, frameTime, useGlobalTime: true)` is called from `Monster.cs:70`.
- The frame shown is `floor(Time.time / frameTime) mod 4` (`SpriteAnimator.cs:38-39, 71-72`). Because it uses global time, all monsters with the same frame time animate in lockstep.
- `StartAnimating(true)` at spawn (`Monster.cs:72`).
- Ranged and Throwing monsters call `StopAnimating()` when they enter the Shooting state and `StartAnimating()` when they go back to Walking.

Facing:
- `flipX = (player.x - monster.x) < 0` every frame (`Monster.cs:92`). Sprites face right by default.

Depth sorting:
- `ZPositioner.LateUpdate` sets `z = 0.01 * (y - playerY)` (`Assets/Scripts/Utilities/ZPositioner.cs:19-24`).

### 1.6 Monster prefabs (`Assets/Prefabs/Monsters/`)

The Melee, Ranged, Throwing and Boomerang prefabs are identical except for the script and the extra spawn-point child (checked by diffing the files).

| Part | Melee (`Default Melee Monster.prefab` lines) | Ranged / Throwing / Boomerang | Boss (`Default Boss Monster.prefab`) |
|---|---|---|---|
| Root layer | 7 Monster Legs (196) | 7 (227) | 7 (5008) |
| Family script | MeleeMonster (230) | RangedMonster / ThrowingMonster / BoomerangMonster (262) | BossMonster (5043) |
| Materials | default = built-in Sprites-Default, white = `White Sprite.mat`, dissolve = `Dissolve.mat` (233-235) | same | same (5046-5048) |
| Rigidbody2D | Dynamic, mass 1 (250), linear drag 0 (251; overwritten at spawn), gravity 0 (253), collision detection 1 = Continuous (257), constraints 4 = freeze rotation (258), sleeping mode 1 | same (mass at line 283) | **mass 99999** (5063); otherwise the same |
| CircleCollider2D on root (non-trigger, "legs") | radius 0.2 (274); overwritten at spawn to hitboxWidth/2.5 | radius 0.2 (307) | radius 0.2 (5087) |
| Child `Sprite / Hitbox` | layer 6 (98), SpriteRenderer sorting order 0, sort point Pivot, SpriteAnimator. A BoxCollider2D trigger is added in `Awake` (`Monster.cs:46-47`) | layer 6 (129) | layer 6 (4910) |
| Child `Shadow` | layer 7, scale (0.4, 0.1) (29), colour (0, 0, 0, 0.4627451) (77), sorting order -1 (75) | same | same scale (0.39999998, 0.099999994) even though the boss is 2× larger |
| Child `Monster Death Particles` (prefab instance) | local y 0.2 (292) | same | local y 0.424 (5105). Overrides: startSize 0.4 (min 0.2), startSpeed 0.9 (min 0.7) (5143-5158) |
| Projectile spawn child | none | `Projectile Spawn` (Ranged) or `Throwable Spawn` (Throwing, Boomerang) at local (0, 0.4) (line 27) | none; abilities fire from the runtime `CenterTransform` |
| Extra | none | none | `Run Particles`: looping, play on awake, rateOverTime 0, rateOverDistance 10 (dust trail; no code references it) |

`Monster Death Particles.prefab`:
- Duration `lengthInSec: 0.3` (line 44); this value drives the death timing.
- Start lifetime 0.75, start speed random 0.5–0.7, start size random 0.1–0.2, one burst of 7 particles at time 0, `playOnAwake: 0`, `looping: 0`.

Pools: `Instantiate(prefab, poolTransform)`, so every monster becomes a child of its pool component's GameObject (`Assets/Scripts/Gameplay/Pools/MonsterPool.cs:28`).

### 1.7 Enemy projectile, throwable and boomerang prefabs

| Prefab | Script and key fields (file:line) | Collider | Used by |
|---|---|---|---|
| `Projectiles/Bullet.prefab` | Projectile: maxDistance 10 (237), rotationSpeed 0 (238), airResistance 0 (239). Destruction particles: duration override 0.3 (357-358). Trail time 0.2, width 0.1 (283, 286). Sprite scale 0.1 | trigger circle r 0.05 (223) | Ranged monster |
| `Projectiles/Shotgun Pellet.prefab` | Projectile: maxDistance 4 (152), rotationSpeed 0 (153), airResistance 5 (154). Destruction 0.3 (357-358). Trail 0.2 / 0.15 (198, 201). Sprite scale 0.15 | trigger circle r 0.075 (138) | Shotgun ability; Boss Grenade fragments |
| `Projectiles/Throwables/Gravity Well.prefab` | GravityThrowable: maxDistance 5, maxBounceCount 4, throwHeight 1, bounciness 0.5, delayTime 0.5, initialRotationSpeed 2, gravityRadius 1.25, gravityForce 3, gravityDuration 3, cutoffRadius 0.15 (10002-10013). The `Well` child has a Rotator with rotationSpeed 1 and a purple tint (0.58, 0.22, 0.906, 0.51) | trigger circle r 0.05 (9987); has no collision logic | Gravity monster |
| `Projectiles/Throwables/Boss Grenade.prefab` | GrenadeThrowable: maxDistance 5 (152), maxBounceCount 3 (153), throwHeight 1 (154), bounciness 0.7 (155), delayTime 0.3 (156), initialRotationSpeed 2 (157), fragmentPrefab = Shotgun Pellet (158), fragmentSpeed 4 (159), fragmentCount 10 (160) | trigger circle r 0.05 (137) | Grenade ability; also, wrongly, the Bullet Hell ability (Bug L2) |
| `Projectiles/Boomerangs/Enemy Boomerang.prefab` | Boomerang: rotationSpeed 4 (67), damageDelay 0.2 (68). Trail 0.3 / 0.2 (111, 114) | trigger circle r 0.05 (53); hits are found by circle casts | Boomerang monster |

`Boss Grenade Fragment.prefab` exists but nothing references it.

Script defaults that the prefabs override:
- Throwable defaults: maxBounceCount 4, throwHeight 1, bounciness 0.5, delayTime 1 (`Assets/Scripts/Throwables/Throwable.cs:12-16`).
- GravityThrowable defaults: radius 1, force 1, duration 1, cutoff 0.2 (`GravityThrowable.cs:11-14`).
- Boomerang defaults: rotationSpeed 2, damageDelay 0.1 (`Boomerang.cs:12-13`).

---

## 2. Shared monster runtime (`Assets/Scripts/Monsters/Monster.cs`)

### 2.1 Lifecycle

**`Awake`** runs once per pooled instance (`Monster.cs:39-48`):
- Caches the Rigidbody2D, the legs CircleCollider2D, the child SpriteAnimator and the SpriteRenderer.
- Adds a `ZPositioner` to the root.
- Adds a trigger `BoxCollider2D` (the hitbox) to the sprite child.

**`Init(entityManager, player)`** runs once, when the pool creates the instance (`Monster.cs:50-55`; `MonsterPool.cs:26-31`).

**`Setup(poolIndex, position, blueprint, hpBuff)`** runs on every spawn (`Monster.cs:57-87`):
1. Stores the pool index (the parameter is named `monsterIndex`) and the blueprint. Sets `rb.position` and `transform.position`.
2. `currentHealth = blueprint.hp + hpBuff` (64).
3. `alive = true`. Adds the monster to `entityManager.LivingMonsters` (66-68).
4. Animator Init and Start (70-72).
5. Hitbox: enabled; size = sprite bounds; offset = (0, size.y/2). Legs radius = size.x/2.5 (74-77).
6. **Creates a new `Center Transform` GameObject every time** and parents it at body centre (78-80). Abilities and projectiles use it as a muzzle. It is never destroyed (Bug B2).
7. `spd = Random.Range(movespeed-0.1, movespeed+0.1)`. `rb.drag = acceleration / (spd*spd)` (82-83).
8. `rb.velocity = 0`. `StopAllCoroutines()` (85-86).

### 2.2 Movement and knockback model

Each family's `FixedUpdate` steers by adding `direction_to_player × acceleration × fixedDeltaTime` to `rb.velocity` every physics step (for example `MeleeMonster.cs:27-28`). There is no speed clamp; the clamp code is commented out (`MeleeMonster.cs:47-48`).

The speed limit comes only from Box2D linear drag, `v ← v/(1 + h·drag)`. The steady state is `v = acceleration/drag`.

**(derived)** With `drag = acceleration/spd²`, the top speed is **spd²**, not spd. For example, T1 movespeed 0.7 gives about 0.49 u/s. The velocity time constant is 1/drag, about 0.07–0.2 s, so monsters reach top speed almost immediately. The player uses the same formula (`Assets/Scripts/Character/Character.cs:259`).

Knockback:
- `TakeDamage(dmg, knockback)` and `Knockback(k)` both add `knockback × sqrt(rb.drag)` to the velocity (`Monster.cs:100-103, 112-116`).
- **(derived)** The impulse decays with drag, so the distance travelled is about k·spd/√acceleration. That is about 0.31·k for T1 and 0.45·k for the final boss.
- Gravity Monster has drag 0, so √0 = 0 and it is immune to knockback.

The boss's mass of 99999 only matters for collision pushes. Weapon knockback sets velocity directly, so mass is ignored and bosses can still be knocked back.

### 2.3 Taking damage, hit flash, death sequence, loot

**`TakeDamage`** (`Monster.cs:105-122`), only when `alive`:
1. Spawn damage text at the sprite child's position, which is the feet (pivot). Text = damage formatted `N0`; it rises 0.5 u/s for 0.5 s and shrinks with EaseOutBack (`DamageText.cs:22-41`).
2. Subtract HP.
3. Stop any running hit-flash coroutine.
4. If the knockback is non-zero, add knockback × √drag to the velocity and set `knockedBack = true`. The flag is unused.
5. If HP > 0, start `HitAnimation`: `whiteMaterial` for **0.15 s**, then the default material (124-130). Otherwise start `Killed()`.

There is no invulnerability window and no armor on monsters.

**`Killed(killedByPlayer = true)`** (`Monster.cs:132-173`). The timeline is relative to the lethal hit.

| Time | Action |
|---|---|
| 0 | `alive = false`; hitbox disabled; removed from `LivingMonsters`; loot dropped if `killedByPlayer`; death particles play (135-146) |
| 0–0.15 s | White flash (`yield return HitAnimation()`, 148) |
| 0.15 s | Sprite and shadow hidden |
| 0.15–0.30 s | Wait `particleDuration - 0.15` = 0.15 s (150-157) |
| 0.30 s | Sprite and shadow re-enabled; `OnKilled.Invoke(this)`; `RemoveAllListeners()`; `DespawnMonster(poolIndex, this, true)` (170-172) |

Notes on the death window:
- During these ~0.3 s the legs collider stays active and the monster stays in the spatial grid.
- Melee and Boomerang `FixedUpdate` have no `alive` check, so those monsters keep moving. The Boomerang monster can even throw (Bug B13).
- The death particles have a 0.75 s lifetime, but they vanish at 0.30 s when the pool deactivates the GameObject.

### 2.4 How monster damage is applied to the player (`Character.cs:184-209`)

- Armor: if `armor >= damage`, damage becomes `min(damage, 1)`. Otherwise `damage -= armor`.
- Velocity += knockback × √(player drag).
- 0.15 s hit flash. There are no player i-frames, so damage frequency is limited only by the per-monster cooldowns below.

---

## 3. Behaviour per family

### 3.1 Melee (`Assets/Scripts/Monsters/MeleeMonster.cs`)

- **No states.**
- `FixedUpdate` every step (24-30): velocity += dirToPlayer × acceleration × fixedDeltaTime, then `Grid.UpdateClient(this)`. There is no `alive` check.
- Cooldown timer: `timeSinceLastAttack += Time.deltaTime` in `Update` (17-22). It is never reset on spawn.
- **Contact damage**, in `OnCollisionStay2D` (51-58). Conditions:
  - `alive`
  - the other collider's layer is in `meleeLayer` (512 = Player Legs, the player's non-trigger root circle)
  - `timeSinceLastAttack >= 1/atkspeed`, which is 0.5 s for all three tiers
- When it hits: `player.TakeDamage(atk)` with no knockback, then `timeSinceLastAttack = Mathf.Repeat(timeSinceLastAttack, 0.5)` (56). The leftover time is kept (Bug B12).
- Contact DPS per touching monster (derived): T1 4, T2 10, T3 20.

### 3.2 Ranged Shooter (`Assets/Scripts/Monsters/RangedMonster.cs`)

State machine (`State { Walking, Shooting }`, 8-12). All logic runs in `FixedUpdate` and only while `alive` (29-75).

```
Walking:  velocity += dir * acceleration * dt ; Grid.UpdateClient
          if distance <= range (2) -> Shooting, StopAnimating()              (39-49)
Shooting: no steering (drag stops it; other monsters can push it); no grid update
          timeSinceLastAttack += fixedDeltaTime
          if timeSinceLastAttack >= 1/atkspeed (2 s): fire Bullet, timer = 0  (52-58)
          outOfRangeTime = 0 if distance <= range, else += dt                (59-62)
          if outOfRangeTime > timeAllowedOutsideRange (2 s) -> Walking, StartAnimating()  (63-69)
```

Timing:
- The first shot comes 2 s after first entering Shooting, because the timer starts at 0 on a fresh instance.
- The timer is not reset when the monster re-enters Shooting.
- `Setup` resets `outOfRangeTime` but not `state` or `timeSinceLastAttack` (21-27; Bug B3).

Shot (77-81):
- Spawned at `Projectile Spawn` (0.4 above the feet), aimed along dirToPlayer computed feet-to-feet.
- damage = atk 4, knockback 0, speed 3, targetLayer 1280.
- `Bullet` flies straight with no air resistance until it has travelled maxDistance 10 (3.33 s). Off-screen despawn is commented out (`Projectile.cs:73-76`).

Hit (`Projectile.cs:109-124`):
- A trigger contact with a target-layer collider disables the collider and stops movement.
- If the collider's parent has an `IDamageable`, it deals damage. Otherwise it "hits nothing". Chests absorb enemy bullets this way.
- The bullet despawns after the 0.3 s destruction particles.

The Ranged monster has no contact damage.

### 3.3 Gravity Thrower (`Assets/Scripts/Monsters/ThrowingMonster.cs`)

It has the same two states as Ranged (29-74). The differences:

**It never moves on its own.**
- `acceleration: 0`, so the Walking steering adds 0 (40) and `drag = 0` (`Monster.cs:83`).
- It never calls `Grid.UpdateClient`.
- It enters Shooting only when the player comes within `range` 3.25.
- **(derived)** Top/bottom spawns are at 3.3125 from the player at 16:9 (section 6.2), just outside 3.25. In practice the player has to approach it.

**Throw rate and aim.**
- One throw every 1/0.3 = 3.333 s while in Shooting (53-57). The first throw is 3.333 s after entering the state.
- After 1 s out of range (`timeAllowedOutsideRange`) it returns to Walking.
- Throw (76-81): spawns a `Gravity Well` at `Throwable Spawn`. The target is `playerPos + playerVelocity × throwable.ThrowTime`, a lead shot with ThrowTime 0.847 s (derived, see below).
- The throw distance is capped at maxDistance 5 (`Throwable.cs:56-64`).
- Arguments `atk` (10) and `-909` are passed but unused. `Throwable.Setup` ignores its 5th parameter (`Throwable.cs:44-54`), and GravityThrowable never deals damage.

**Death throw** (83-87): on any death, including deaths not caused by the player, it throws a well aimed at `ownPosition + playerVelocity × 0.847 s`.

**Throwable flight** (`Throwable.cs:66-124`; derived values for the Gravity Well):
- Vertical arc: `vy = sqrt(2·9.8·1) = 4.427`. The first arc lasts 0.9035 s. After each bounce the arc height scales by 0.5 and the forward speed by (4 - n)/4. Flight ends after 4 bounces.
- Real time in the air: **1.694 s**, independent of distance. After that the well rolls (speed × 0.95 per frame) for delayTime 0.5 s and then explodes.
- `ComputeThrowTime` returns 0.847 s, exactly half the real air time, because it sums bounciness^1..^4 instead of ^0..^3 (`Throwable.cs:138-147`; Bug B9).
- The forward launch speed is 0.7228 × throw distance (H = 1.53125, `Throwable.cs:126-136`).

**Gravity well** (`GravityThrowable.cs:16-70`):
- Radius grows 0 → 1.25 over 1/3 s, holds for 3 s, then shrinks over 1/3 s (about 3.67 s total).
- Every frame, for every collider on Player Full or Monster Full within the current radius whose centre is farther than 0.15: `IDamageable.Knockback(dt × 3 / r × dirToCentre)`. Monsters have one Monster Full collider each (the hitbox).
- The pull is applied through √drag. **(derived)** For a T1 at r = 1, that is about 9.6 u/s² of pull against its own 5 u/s² of acceleration, so monsters get clumped.
- **The well deals no damage.**

**No contact damage.** The Gravity Thrower is purely crowd control.

### 3.4 Boomerang Thrower (`Assets/Scripts/Monsters/BoomerangMonster.cs`)

**No state enum.** `FixedUpdate` (23-44), with no `alive` check:
- Always calls `Grid.UpdateClient`.
- `timeSinceLastBoomerangAttack += fixedDeltaTime` every step, in or out of range.

| Situation | Steering | Throwing |
|---|---|---|
| distance <= range (2.5) | velocity += dir × acceleration × dt / 2 (half acceleration, so about half top speed) | If `timeSinceLastBoomerangAttack >= 1/0.3` (3.333 s), throw at the player's current position and reset the timer to 0 (34-38) |
| distance > range | full acceleration (42) | none |

It never stops approaching.

**Boomerang** (`Boomerang.cs:45-56, 124-223`):
- Setup values: damage 5 (`boomerangDamage`), knockback 0, distance 3 (`throwRange`), throwTime 1.2, targetLayer 256.
- Outbound: position = Lerp(start, start + dir·3, EaseOutQuad(t)) over 1.2 s.
- Return: position = Lerp(apex, spawnPoint.position, EaseInQuad(t)) over 1.2 s. The spawn point is live and follows the monster. That makes 2.4 s per throw.
- The flight is a straight line out and back. Curve control points `b` and `d` are computed but unused.
- Hits: `CircleCastAll` along each frame's movement with radius = half of max(sprite bounds). The same target GameObject can be hit again after `damageDelay` 0.2 s. The outbound leg applies knockback along the travel direction (0 here); the return leg applies no knockback.
- Visuals: spins at 400°/s (rotationSpeed 4 × 100). Scales 0 → 1 over the first 20% of the outbound leg and 1 → 0 over the last 20% of the return.

**Contact damage is dead code** (52-59):
- The check needs `timeSinceLastMeleeAttack >= 0.5`, but that variable is never incremented.
- It also filters on `targetLayer` (256 = Player Full, which is a trigger), and `OnCollisionStay2D` never reports trigger colliders.
- Result: the Boomerang monster only damages through boomerangs (Bug B1).

### 3.5 Contact damage summary

| Family | Callback | Layer filter | Damage | Cooldown | Knockback to player |
|---|---|---|---|---|---|
| Melee | `OnCollisionStay2D` | meleeLayer 512 (Player Legs) | atk (2 / 5 / 10) | 1/atkspeed = 0.5 s, `Mathf.Repeat` | none |
| Ranged | none | n/a | 0 | n/a | n/a |
| Gravity | none | n/a | 0 | n/a | n/a |
| Boomerang | `OnCollisionStay2D` (never fires) | targetLayer 256 | (atk 10) | timer never advances | none |
| Boss | `OnCollisionEnter2D` (Enter only) | meleeLayer 512 | meleeDamage 20 if > 0.25 s since the last damaging contact, otherwise 0 | meleeAttackDelay 0.25 s (strict `>`) | meleeKnockback 2 × direction away from the boss, applied on every contact, including 0-damage ones |

---

## 4. Bosses

### 4.1 Boss blueprints

| Field | Mini Boss | Final Boss |
|---|---|---|
| hp | 250 | 500 |
| movespeed / acceleration | 0.9 / 5 → terminal ≈ 0.81 u/s (derived) | 1 / 5 → terminal ≈ 1.0 u/s (derived) |
| Abilities (order matters for selection) | [Charge, Walk] | [Charge, Shotgun, Grenade] |
| Melee | 20 dmg, knockback 2, delay 0.25 | 20 dmg, knockback 2, delay 0.25 |
| Loot | Red50 gem (100%), Bag50 coins (100%), Boss Chest | Red50 gem (100%), Bag50 coins (100%), Boss Chest |
| Sprite | MiniBoss.png at PPU 24 → 1.0 × 1.0 u, 0.2 s/frame | Boss.png at PPU 48 → 1.0 × 0.958 u, 0.2 s/frame |
| Prefab | Default Boss Monster (mass 99999) | Default Boss Monster (same pool instance type) |
| HP scaling | none: spawned with `hpBuff` 0 (`LevelManager.cs:78, 85`) | none |

### 4.2 BossMonster runtime (`Assets/Scripts/Monsters/BossMonster.cs`)

**`Setup`** (16-27):
- Calls `base.Setup`.
- For each ability prefab: `Instantiate(prefab, bossTransform)` and `ability.Init(boss, entityManager, player)`.
- Starts the `Act()` coroutine.

**`Act()`** is the brain (51-75). It loops forever:
1. Score every ability with `Score()`.
2. Draw `r = Random.Range(0, totalScore)`.
3. Walk the abilities in order. **Every ability is `Deactivate()`d** (`active = false; StopAllCoroutines()`; `BossAbility.cs:24-28`). The first ability with `r < cumulative` is chosen.
4. `yield return chosen.Activate()`. The boss waits until the ability's routine finishes, then immediately re-rolls.

What this means:
- No cooldowns, no repeat protection, no idle gaps.
- Fallback: if nothing is chosen (only when r equals the total exactly), it logs and idles 1 s with every ability inactive (67-71).

**Movement**: `BossMonster` has no steering of its own. Abilities call `Move(dir, dt)`, which adds `dir × acceleration × dt` to the velocity (41-44), from their own `FixedUpdate` while `active`. `Freeze()` (46-49) is never used.

**Melee and chest bump** (`OnCollisionEnter2D`, 92-113):
- On a meleeLayer contact: direction = (target - boss).normalized.
  - If `timeSinceLastMeleeAttack > 0.25`: `TakeDamage(20, 2 × direction)` and reset the timer.
  - Otherwise: `TakeDamage(0, 2 × direction)`.
- The timer advances in `Update` (32).
- Touching a `Chest` calls `chest.OpenChest(false)`. The loot spills onto the ground and is not auto-collected. For an ability chest, this still pops the player's ability dialog (Bug O4).

**`Killed`** (84-90): destroys every ability GameObject, stops `Act`, then runs the base death sequence. `DropLoot` adds the Boss Chest at the boss's position (77-82).

### 4.3 Abilities

Every ability is a child GameObject of the boss. Every ability except Bullet Hell (which is unused) calls `Grid.UpdateClient(boss)` while moving.

#### Walk (`WalkBossAbility.cs`; `Walk Boss Ability.prefab:47`)

| Parameter | Value |
|---|---|
| walkTime | 2.5 |
| Score | constant 1 (28-31) |

Behaviour: steers toward the player every FixedUpdate for 2.5 s (12-26). No telegraph.

#### Charge (`ChargeBossAbility.cs`; `Charge Boss Ability.prefab:132-140`)

| Parameter | Value |
|---|---|
| chargeUpTime | 0.4 |
| chargeDelay | 0.5 |
| chargeCooldown | 1 |
| chargeDistance | 5 |
| chargeSpeed | 6 |
| chargeCutoff | 0.7 (code default 0.8, line 18) |
| defaultColor | (1, 1, 1, 1) |
| warningColor | (1, 0.2028302, 0.2028302, 1) |
| Indicator | child `Charge Indicator`: SpriteRenderer disabled by default (42), localScale y 0.2 (29), sorting layer Background (1017377967), order 1 |
| Score | distance / (distance + 1) (122-123) |

While `active && !charging` the boss walks toward the player (43-51). Phases inside `ChargeAttack` (53-105):

| Phase | Duration | What happens |
|---|---|---|
| Start | 0 | `charging = true`, so walking stops. Existing velocity decays with drag (time constant about 0.16–0.2 s). |
| Windup / telegraph | 0.4 s | Indicator shown in white. Its length grows linearly from 0 to 5 u (`scale.x = t/0.4 × 5`). It starts at the boss's feet and **re-aims at the player's current position every frame** (58-73). |
| Warning flash | 0.5 s | Red, white, red, 1/6 s each (75-82). The direction is **frozen** at the last windup frame, so the player can sidestep. Then the indicator is hidden. |
| Dash | until displacement ≥ 5 × 0.7 = **3.5 u**, or a 2 s failsafe (86-96) | Each frame: velocity += `lockedVector × 6 × acceleration × dt`. `lockedVector` is `playerPos − bossPos` **not normalized**, so dash acceleration = 30 × (distance at lock) u/s² (Bug B7). |
| Recovery | 1 s | `drag *= chargeSpeed/2` (×3), no steering, then `drag /= 3`, `charging = false` (98-104) |

Total charge duration ≈ 0.9 s + dash + 1 s.

**Dash examples** (derived, final boss, drag 5):

| Distance at lock | Dash acceleration | Asymptotic dash speed | Time to cover 3.5 u |
|---|---|---|---|
| 4 u | 120 u/s² | 24 u/s | ≈ 0.30 s |
| 1 u | 30 u/s² | 6 u/s | ≈ 0.78 s |
| 0.3 u | 9 u/s² | 1.8 u/s | hits the 2 s failsafe after ≈ 3.2 u |

Hitting the player during the dash uses the normal contact melee (20 dmg + knockback 2). Both bodies have mass 99999, so the player can block the dash, and it then runs until the failsafe.

`radius` is read in `Init` but never used (23-28).

#### Shotgun / fan (`ShotgunBossAbility.cs`; `Shotgun Boss Ability.prefab:47-57`)

| Parameter | Value |
|---|---|
| bulletPrefab | Shotgun Pellet |
| targetLayer | 1280 |
| damage | 10 |
| knockback | 0 |
| bulletSpeedMin / bulletSpeedMax | 4 / 6 |
| fireRate | 1 |
| bulletCount | 5 |
| spreadAngle | 45 |
| Score | Gaussian `exp(-(d/6 − 0.65)² / (2·0.25²))`, peak 1 at d = 3.9 u, σ = 1.5 u (80-89) |

Behaviour:
- The boss walks toward the player the whole time (40-48).
- Volleys are fired at t = 0 and t = 1 s, and the ability ends at t = 2 s. The loop fires twice, waiting 1/fireRate after each volley (65-72). There is no telegraph.
- Each volley re-aims from the boss's feet toward the player and spawns pellets at `CenterTransform`. Each pellet speed is drawn from U[4, 6] (50-63).
- Fan angles relative to the aim: `θ_i = 45·i/5 − 22.5` → **−22.5°, −13.5°, −4.5°, +4.5°, +13.5°**. The fan is asymmetric and biased 4.5° clockwise (Bug B8).
- Pellet flight: speed drops by 5 u/s², so a pellet stops after v/5 s, having travelled v²/10 u. **(derived)** That is 1.6–3.6 u over 0.8–1.2 s; maxDistance 4 is never reached.

#### Grenade (`GrenadeBossAbility.cs`; `Grenade Boss Ability.prefab:47-53`)

| Parameter | Value |
|---|---|
| grenadePrefab | Boss Grenade |
| targetLayer | 1280 |
| damage | 10 |
| knockback | 0 |
| fireRate | 0.3 |
| Score | distance / (distance + 2) (68-73) |

Behaviour:
- One grenade at activation, then a wait of 1/0.3 = **3.333 s** while the boss keeps walking (56-66).
- Thrown from `CenterTransform` toward `playerPos + playerVelocity × ThrowTime`, with ThrowTime 1.385 s (derived), capped at 5 u (47-54).
- `timeInAir` is never assigned and is ignored anyway (14, 50).
- **(derived)** The grenade is in the air for 1.979 s (3 bounces, bounciness 0.7), rolls for 0.3 s, and explodes at about 2.28 s.
- Explosion (`GrenadeThrowable.cs:25-36`): 10 pellets in a full ring. Direction i is (sin θ, cos θ) with θ = i·36°, starting straight up and going clockwise. Speed 4, damage 10, knockback 0. **(derived)** Each pellet travels 1.6 u.

#### Bullet Hell (`BulletHellBossAbility.cs`; `Bullet Hell Boss Ability.prefab:47-55`). Unused by both bosses.

| Parameter | Value |
|---|---|
| bulletPrefab | **Boss Grenade** (a throwable, not a projectile; Bug L2) |
| targetLayer | 1280 |
| damage | 10 |
| knockback | 0 |
| bulletSpeed | 4 |
| fireRate | 1 |
| bulletCount | 10 |
| Score | constant 0.5 (75-78) |

Intended behaviour: a ring of 10 bullets at t = 0 (direction (sin θ, cos θ), θ = i·36°) fired from `CenterTransform`, then the ability ends after 1 s. The boss walks toward the player meanwhile, without grid updates (38-62).

### 4.4 Selection probabilities by distance (derived from the `Score()` functions)

| Distance d (u) | Final: P(Charge) | Final: P(Shotgun) | Final: P(Grenade) | Mini: P(Charge) | Mini: P(Walk) |
|---|---|---|---|---|---|
| 0.25 | 0.551 | 0.143 | 0.306 | 0.167 | 0.833 |
| 0.5 | 0.546 | 0.126 | 0.328 | 0.250 | 0.750 |
| 1 | 0.506 | 0.156 | 0.338 | 0.333 | 0.667 |
| 2 | 0.413 | 0.278 | 0.310 | 0.400 | 0.600 |
| 3 | 0.343 | 0.382 | 0.275 | 0.429 | 0.571 |
| 3.9 | 0.324 | 0.407 | 0.269 | 0.443 | 0.557 |
| 5 | 0.360 | 0.331 | 0.309 | 0.455 | 0.545 |
| 6 | 0.432 | 0.189 | 0.378 | 0.462 | 0.538 |
| 8 | 0.519 | 0.014 | 0.467 | 0.471 | 0.529 |
| 10+ | ≈0.52 | ≈0 | ≈0.48 | →0.5 | →0.5 |

How the scores relate to distance:
- Charge and Grenade both score higher with distance and level off. Charge rises faster.
- Shotgun peaks at mid range (about 3–5 u).
- Walk is a constant 1, so the mini boss is a "walk most of the time, charge more when far" brute.

### 4.5 Per-boss summary

- **Mini Boss** (spawns at levelTime > 300 s). It alternates Walk (2.5 s) and Charge. It has no ranged attack. Contact deals 20 dmg + knockback.
- **Final Boss** (spawns at levelTime > 600 s). It continuously chains Charge, Shotgun (2 volleys over 2 s) and Grenade (3.33 s) by weighted random. It walks during Shotgun and Grenade. Killing it fires `OnKilled` → `LevelManager.LevelPassed` (`LevelManager.cs:86, 108-114`), which sets `Time.timeScale = 0` and opens the victory dialog about 0.3 s after the lethal hit.

---

## 5. Level blueprints and wave data

### 5.1 Level assets (`Assets/Blueprints/Levels/`)

`Level 1.asset` is the one the scene uses. `Test Level.asset` is unreferenced. A diff shows only 5 differences between them.

| Field (line) | Level 1 | Test Level | Code default (`LevelBlueprint.cs`) |
|---|---|---|---|
| levelTime (15) | 600 | 600 | 600 (10) |
| backgroundTexture (16) | DirtTile.png | DirtTileReddish.png | n/a |
| abilityPrefabs (17-36) | 19 prefabs, listed below | same | n/a |
| monsters (37-51) | 4 containers, see 5.2 | same | n/a |
| miniBosses (52-55) | 1 entry: Default Boss Monster prefab, Mini Boss blueprint, spawnTime 300 | same | n/a |
| finalBoss (56-58) | Default Boss Monster prefab, Final Boss blueprint | same | n/a |
| spawnRateKeyframes[0].spawnRate (62) | **1** | **2** | n/a |
| chestBlueprint (199) | Default Chest | Default Chest | n/a |
| chestSpawnDelay (200) | 30 | **2** | 30 (22) |
| chestSpawnAmount (201) | 2 | 2 | 2 (23) |
| initialExpGemCount (202) | 25 | **100** | 25 (25) |
| initialExpGemType (203) | 1 (White1) | **2 (Blue2)** | White1 (26) |

The 19 abilities offered (order as in the asset): Molotov, Grenade, Recovery, Lifesteal, Bat, Dagger, Shuriken, Machine Gun, Book, AOE Upgrade, Armor Upgrade, Cooldown Upgrade, Damage Upgrade, Ice Skate, Knockback Upgrade, Projectile Count Upgrade, Projectile Speed Upgrade, Lightsaber, Machete.

### 5.2 Monster index mapping (`LevelBlueprint.cs:28-45`, `MonsterIndexMap`)

The spawn-chance and HP-buff arrays are indexed by a flat index. The index walks `monsters[i].monsterBlueprints[j]` in order.

| Flat index | Pool index (`monsters[i]`) | Prefab | Blueprint |
|---|---|---|---|
| 0 | 0 | Default Melee Monster | T1 Melee (初級小兵) |
| 1 | 0 | Default Melee Monster | T2 Melee (中級小兵) |
| 2 | 0 | Default Melee Monster | T3 Melee (高級小兵) |
| 3 | 1 | Default Ranged Monster | Ranged (射擊小兵) |
| 4 | 2 | Default Boomerang Monster | Boomerang Monster |
| 5 | 3 | Default Throwing Monster | Gravity Monster |
| n/a | 4 = `monsters.Length` | Default Boss Monster (from **finalBoss**.bossPrefab) | Mini Boss and Final Boss |

### 5.3 Spawn-rate keyframes (Level 1, lines 60-76)

`t` is normalized time, `levelTime/600`. The rate is monsters per second, linearly interpolated (`MonsterSpawnTable.cs:12-22`).

| t | seconds | spawnRate (Level 1) | spawnRate (Test Level) | Expected spawns in the segment ending here (derived, Level 1) |
|---|---|---|---|---|
| 0 | 0 | 1 | 2 | n/a |
| 0.1 | 60 | 3 | 3 | 120 |
| 0.43 | 258 | 4.5 | 4.5 | 742.5 |
| 0.48 | 288 | 1 | 1 | 82.5 |
| 0.55 | 330 | 1.5 | 1.5 | 52.5 |
| 0.65 | 390 | 3.5 | 3.5 | 150 |
| 0.975 | 585 | 6 | 6 | 926.25 |
| 1 | 600 | 2 | 2 | 60 |

Totals (derived): about **2133.75** regular spawns in 600 s for Level 1, and 2163.75 for Test Level. The drop to 1/s between 288 and 330 s is a breather around the 300 s mini boss.

### 5.4 Spawn-chance keyframes (Level 1 lines 77-173; identical in Test Level)

Values are linearly interpolated between keyframes, then one weighted pick is made with a single `r ∈ [0, 1]` (`MonsterSpawnTable.cs:64-76`). Every keyframe sums to 1.

| # | t | seconds | [0] T1 | [1] T2 | [2] T3 | [3] Ranged | [4] Boomerang | [5] Gravity |
|---|---|---|---|---|---|---|---|---|
| 0 | 0 | 0 | 1 | 0 | 0 | 0 | 0 | 0 |
| 1 | 0.05 | 30 | 1 | 0 | 0 | 0 | 0 | 0 |
| 2 | 0.25 | 150 | 0.25 | 0.75 | 0 | 0 | 0 | 0 |
| 3 | 0.35 | 210 | 0.15 | 0.6 | 0.25 | 0 | 0 | 0 |
| 4 | 0.43 | 258 | 0 | 0.25 | 0.75 | 0 | 0 | 0 |
| 5 | 0.48 | 288 | 0.8 | 0.1 | 0.1 | 0 | 0 | 0 |
| 6 | 0.55 | 330 | 1 | 0 | 0 | 0 | 0 | 0 |
| 7 | 0.6 | 360 | 0.3 | 0.3 | 0.3 | 0.1 | 0 | 0 |
| 8 | 0.7 | 420 | 0.3 | 0.3 | 0.3 | 0 | 0.1 | 0 |
| 9 | 0.8 | 480 | 0.3 | 0.3 | 0.3 | 0 | 0 | 0.1 |
| 10 | 0.9 | 540 | 0.25 | 0.25 | 0.25 | 0.05 | 0.1 | 0.1 |
| 11 | 1 | 600 | 0.3 | 0.3 | 0.4 | 0 | 0 | 0 |

Expected spawn totals by type over 600 s (derived, by integrating rate × chance): T1 ≈ 749.0, T2 ≈ 731.6, T3 ≈ 508.9, Ranged ≈ 28.7, Boomerang ≈ 55.4, Gravity ≈ 60.2.

The special types appear only after 330 s:
- Ranged peaks at 360 s, disappears by 420 s, peaks again at 540 s.
- Boomerang peaks at 420 s and 540 s.
- Gravity is present from 420 s to 600 s, at 10% between 480 and 540 s.

### 5.5 HP scaling keyframes (Level 1 lines 174-198; identical in Test Level)

| t | seconds | T1 | T2 | T3 | Ranged | Boomerang | Gravity |
|---|---|---|---|---|---|---|---|
| 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 0.5 | 300 | 1 | 1 | 1 | 0 | 0 | 0 |
| 1 | 600 | 2 | 2 | 2 | 1 | 1 | 1 |

How the buff becomes HP:
- `MonsterSpawnTable.SelectMonsterWithHPMultiplier` returns the linearly interpolated `healthBuffs[index]` (`MonsterSpawnTable.cs:24-48, 78-82`).
- `LevelManager` passes `hpBuff = blueprint.hp × buff` (`LevelManager.cs:70`). `Monster.Setup` sets `HP = hp + hpBuff` (`Monster.cs:64`).
- So **HP = baseHP × (1 + buff)**. The keyframes are additive bonus fractions: buff 1 means +100%, buff 2 means ×3.
- Bosses get no buff.

HP over time (derived):

| Time | T1 | T2 | T3 | Ranged | Boomerang | Gravity |
|---|---|---|---|---|---|---|
| 0 s | 10 | 30 | 50 | 25 | 45 | 10 |
| 150 s | 15 | 45 | 75 | 25 | 45 | 10 |
| 300 s | 20 | 60 | 100 | 25 | 45 | 10 |
| 450 s | 25 | 75 | 125 | 37.5 | 67.5 | 15 |
| 600 s | 30 | 90 | 150 | 50 | 90 | 20 |

### 5.6 Boss timing (`LevelManager.cs:74-87`)

**Mini boss**
- Spawns once, on the first frame with `levelTime > miniBosses[0].spawnTime` (300).
- Uses `SpawnMonsterRandomPosition(monsters.Length, miniBosses[0].bossBlueprint)`.
- Only index 0 of `miniBosses` is ever read.

**Final boss**
- Spawns once, on the first frame with `levelTime > levelTime` (600).
- Regular spawning has already stopped by then (`if (levelTime < 600)` at line 60).
- The remaining monsters are not cleared, because `KillAllMonsters()` is commented out (83).
- `OnKilled` is wired to `LevelPassed`. The level never ends without killing it.

After 600 s the on-screen timer keeps counting up (`gameTimer.SetTime(levelTime)`, 57-58).

### 5.7 Chests and initial gems

**At start** (`LevelManager.cs:38-40`):
- `SpawnGemsAroundPlayer(25, White1)`.
- One `SpawnChest(Default Chest)`.

**Periodic chests** (`LevelManager.cs:89-97`):
- `timeSinceLastChestSpawned += dt`. When it reaches 30 s: spawn `chestSpawnAmount` (2) Default Chests, then apply `Mathf.Repeat`.
- Chests spawn at 30, 60, 90, … s and **never stop**, even after 600 s.
- **(derived)** 41 chests by 600 s (1 + 20 × 2).
- Bosses add one Boss Chest each when killed.

Placement, initial gems: random direction, radius `sqrt(Random.Range(1, minSpawnDistance²))`, which is uniform-area in the annulus 1 … 5.737 u at 16:9. Gems spawn without the spawn animation (`EntityManager.cs:289-297`).

Placement, chests:
- Random direction, radius `minSpawnDistance + 0.5 + Random.Range(0, 10)`, which is 6.237–16.237 u at 16:9. Every chest, including the first one, spawns off-screen.
- A new spot is retried while it lies within 0.5 u of an existing chest, up to about 100 tries (`EntityManager.cs:321-345`).

### 5.8 Exact per-frame algorithm (`LevelManager.Update`, 54-98)

```
levelTime += dt
if levelTime < 600:
    timeSinceLastMonsterSpawned += dt
    rate  = GetSpawnRate(levelTime/600);  delay = rate>0 ? 1/rate : inf
    if timeSinceLastMonsterSpawned >= delay:            # at most ONE spawn per frame
        (idx, buff) = SelectMonsterWithHPMultiplier(levelTime/600)
        (pool, bp)  = MonsterIndexMap[idx]
        SpawnMonsterRandomPosition(pool, blueprint, blueprint.hp * buff)
        timeSinceLastMonsterSpawned = Repeat(timeSinceLastMonsterSpawned, delay)   # keeps remainder
if !miniBossSpawned && levelTime > 300: spawn mini boss (pool 4)
if !finalBossSpawned && levelTime > 600: spawn final boss (pool 4), OnKilled -> LevelPassed
timeSinceLastChestSpawned += dt; if >= 30: spawn 2 chests; Repeat(...)
```

The first regular monster appears after about 1 s.

---

## 6. EntityManager (`Assets/Scripts/Monsters/EntityManager.cs`)

### 6.1 Init (65-113)

**Screen size** (74-79):
- Measured once, from the camera viewport corners at the near clip plane: width, height, diagonal.
- `minSpawnDistance = diagonal/2`.
- It is never updated after a resize.

**(derived)** Values at 16:9:

| Quantity | Value |
|---|---|
| width | 10 |
| height | 5.625 |
| diagonal | 11.4735 |
| minSpawnDistance | 5.7367 |

At 4:3 the height is 7.5 and minSpawnDistance is 6.25.

**Pools and grid**:
- Monster pools are built in 87-94 (section 6.4).
- Projectile, throwable and boomerang dictionaries start empty (96-103).
- Gem, coin, chest and damage-text pools are initialized (105-108).
- The spatial grid is built centred on the player with gridSize 10×10 and 10×10 cells (111-112).

### 6.2 Spawn position logic (183-272)

`SpawnMonsterRandomPosition` (183-193):
- If `playerCharacter.Velocity != Vector2.zero`, it uses the velocity-weighted side. Otherwise it picks a uniform side.
- Unity's `Vector2 !=` uses an epsilon: it means |v| ≥ 1e-5.
- A commented-out alternative spawned monsters on a circle of radius `minSpawnDistance + buffer` (189-190).

Both functions pick one of four sides `[left, up, right, down]` (indices 0-3) and place the monster on the border of the screen rectangle expanded by `monsterSpawnBufferDistance` (0.5), centred on the player:
- Left or right side (even index): `x = ±(W/2 + 0.5)`, `y` uniform in [−(H/2 + 0.5), +(H/2 + 0.5)].
- Up or down side (odd index): `y = ±(H/2 + 0.5)`, `x` uniform in [−(W/2 + 0.5), +(W/2 + 0.5)].
- **(derived)** At 16:9 that is x = ±5.5 or y = ±3.3125. Corners are included.

The uniform branch picks the side with `Random.Range(0, 4)`, so each side has 25% (213-227). Each spawn point is uniform along its side, so the left/right edges are denser per unit length than top/bottom.

The buffer does not account for sprite size:
- Monster sprites extend upward from the feet pivot.
- A 0.5 u-tall monster spawned on the bottom edge is just off-screen (head at −2.81 vs the screen edge at −2.8125).
- The 1 u-tall bosses can appear partially on-screen when they spawn at the bottom edge.

### 6.3 Direction weighting: what the code actually does (229-272)

The algorithm, in pseudocode:

1. `w[i] = dot(v̂, side[i])` for left, up, right, down. With v̂ = (x, y) this is `[−x, +y, +x, −y]`.
2. `extraWeight = sum(w) / playerDirectionSpawnWeight` (240).
3. `badSideCount` = number of `w[i] <= 0` (241). Every bad side gets `w[i] = extraWeight / badSideCount` (242-246).
4. Roulette over `w` with `r = Random.Range(0, sum(w))` (247-260).

**It cancels itself.**
- Opposite sides have opposite dot products, so `sum(w) = −x + y + x − y = 0` for every direction. LINQ's float `Sum` accumulates in double, so the result is exactly 0 or rounding noise.
- Therefore `extraWeight = 0`, and every side that is not in front of the movement gets weight 0.
- `playerDirectionSpawnWeight` (5 in the scene) has no effect.
- `badSideCount` is always ≥ 2 while moving, so there is no division by zero.

**Actual behaviour while the player is moving:**
- P(side) = max(0, dot(v̂, side)) / Σ max(0, ·).
- **100% of spawns appear on the edge or edges the player is heading toward. None appear behind, and none at the sides.**

| Movement direction | P(left) | P(up) | P(right) | P(down) |
|---|---|---|---|---|
| right (0°) | 0 | 0 | 1 | 0 |
| 30° | 0 | 0.366 | 0.634 | 0 |
| 45° | 0 | 0.5 | 0.5 | 0 |
| up (90°) | 0 | 1 | 0 | 0 |
| 135° | 0.5 | 0.5 | 0 | 0 |
| down-right (315°) | 0 | 0 | 0.5 | 0.5 |

The intent was apparently "bias toward the movement direction but keep some spawns behind". To get that, the spill-over weight would need to be non-zero, for example `sum(|w|)/k` or a constant. Spawns are still uniform along the chosen edge.

While the player is idle (|v| < 1e-5, which happens after velocity decays or the body sleeps), each side has 25%. Knockback and gravity-well pulls also count as "moving".

Edge case: `Random.Range(0f, total)` includes its maximum. If `r == total`, then `sideIndex = −1` and `sideDirections[−1]` throws, because −1 % 2 = −1 takes the else branch (262-270; Bug L4).

### 6.4 Pooling

**Monster pools**
- There are `monsters.Length + 1` pools (5 in Level 1), each a `MonsterPool` component added to `monsterPoolParent` (87-94).
- Pools 0-3 use `levelBlueprint.monsters[i].monstersPrefab`. Pool 4 uses `finalBoss.bossPrefab` and serves the mini boss too.
- The three melee blueprints share pool 0. A recycled instance can be reconfigured to a different tier, because Setup reassigns the blueprint, sprites, HP and collider sizes.
- Each pool is a `UnityEngine.Pool.ObjectPool<Monster>` with collectionCheck true, defaultCapacity 10, maxSize 10000 (`Pool.cs:10-12`, `MonsterPool.cs:13`).
  - Instances are created lazily.
  - Get = `SetActive(true)`. Release = `SetActive(false)`.
  - maxSize only caps how many inactive instances are retained; it does not limit live monsters.
- `SpawnMonster` (195-201): `Get()`, then `Setup(...)`, then `grid.InsertClient`.
- `DespawnMonster` (203-211): if `killedByPlayer`, `statsManager.IncrementMonstersKilled()`; then `grid.RemoveClient`, then `pool.Release`.

**Projectile, throwable and boomerang pools**
- Each is a `List` of pools plus a `Dictionary<GameObject prefab, int index>`. The pool is created on the first request for a prefab via `AddPoolForProjectile`, `AddPoolForThrowable` or `AddPoolForBoomerang` (392-459).
- The requests come from: every `Setup` of Ranged, Throwing and Boomerang monsters (`RangedMonster.cs:25`, `ThrowingMonster.cs:25`, `BoomerangMonster.cs:19`); boss ability `Init` (`ShotgunBossAbility.cs:24`, `GrenadeBossAbility.cs:21`, `BulletHellBossAbility.cs:22`); and `GrenadeThrowable.Init` for its fragment pool.
- Pools are shared by prefab. Shotgun Pellet serves both the boss Shotgun and the Boss Grenade fragments.
- Spawn: `pool.Get()`, then `Setup(index, position, damage, knockback, speed, targetLayer)`. The caller then calls `Launch`, `Throw` or `Throw(returnTransform, target)`.

**Despawn rules**
- Projectile: after maxDistance, or when speed ≤ 0, or on a target-layer hit; then 0.3 s of destruction particles; then release (`Projectile.cs:63-107`).
- Throwable: after it explodes. A gravity well first runs its ~3.67 s field.
- Boomerang: after the return leg.
- None of them despawn because they are off-screen.

### 6.5 Spatial hash grid (`Assets/Scripts/Spatial/SpatialHashGrid.cs`)

**Clients.** `Monster` and `Character` implement `ISpatialHashGridClient` (`SpatialHashGrid.cs:5-11`):
- `Position` = transform position (the feet).
- `Size` = legs collider bounds size: about 0.4 × 0.4 for regular monsters, 0.8 × 0.8 for bosses.
- A `Dictionary<cellIndex, listIndex>` and a `QueryID`.

**Cell mapping** (214-223, 225-237):
- `u = clamp01((x − minX)/width)`, `index = floor(u·(dims − 1))`.
- With dims 10 and size 10, cells 0..8 are 1.111 u wide. Index 9 is only reached by positions clamped at or beyond the max edge.
- Positions outside the bounds are **clamped into the border cells**.

**Operations:**
- `InsertClient` (153-172): adds the client to every cell its AABB overlaps and records each list index.
- `RemoveClient` (189-205): swap-with-last removal per cell.
- `UpdateClient` (174-187): returns early if the client's min cell and max cell are already registered; otherwise remove and re-insert.
- Queries:
  - `FindNearby(position, size)`: AABB cell range, de-duplicated by query stamp (62-88).
  - `FindNearbyInRadius`: bounding-square cells, then filters by real distance to the client's live `Position` (90-119).
  - `FindClosestInRadius` (121-137).
- Rebuild: `EntityManager.Update` calls `grid.Rebuild(playerPos)` when `CloseToEdge(player)` (115-122). `CloseToEdge` checks whether the player's cell index is 0 or dims−1 on either axis (207-212). `Rebuild` re-creates the cells centred on the player and re-inserts all clients (30-60).

**Who updates their cell** (each `FixedUpdate` while moving):

| Client | Updates its cell? |
|---|---|
| Melee | always (`MeleeMonster.cs:29`) |
| Boomerang | always (`BoomerangMonster.cs:29`) |
| Ranged | only in Walking (`RangedMonster.cs:41`) |
| Boss | Walk, Charge (only when not charging), Shotgun and Grenade abilities |
| Throwing | **never** |
| Bullet Hell (unused) | **never** |

**Who queries**: player weapons only. `BazookaGunAbility.cs:45` (`FindClosestInRadius`), `BoomerangAbility.cs:55` and `MolotovAbility.cs:18` (`FindNearbyInRadius`). The commented-out monster separation steering in `MeleeMonster.cs:31-46` also used it.

### 6.6 Kill counting

**Where kills are counted.** `StatsManager.IncrementMonstersKilled()` (`Assets/Scripts/Gameplay/StatsManager.cs:21-25`) is called only from `DespawnMonster` when `killedByPlayer` (`EntityManager.cs:205-208`).

**Problems:**
- `Monster.Killed` always passes `true` (`Monster.cs:172`). So kills by `KillAllMonsters()`, which calls `Killed(false)` (`EntityManager.cs:148-155`), would count too. That function is currently unused.
- Bosses count as kills.
- The kill is counted about 0.3 s after the lethal hit, when the monster despawns.
- `OnKilled` fires before the count (`Monster.cs:170` vs `172`). For the final boss, `LevelPassed` opens the dialog, which reads `MonstersKilled` immediately (`Assets/Scripts/UI/GameOverDialog.cs:21`). The victory screen therefore shows one kill fewer (Bug B5).

### 6.7 Cleanup and despawn rules for monsters

- Monsters leave play **only by dying**.
- There is no distance or off-screen culling, no teleporting stragglers back near the player, and no cap on live monsters. Monsters the player outruns keep chasing at their own speed indefinitely.
- `KillAllMonsters()` skips bosses (`if (!(monster as BossMonster))`) and is never called.
- `DamageAllVisibileEnemies(damage)`, used by the Bomb collectable, damages every living monster within the screen rectangle plus a 1 u buffer, with zero knockback, and flashes the screen white (`EntityManager.cs:137-146, 157-178`).
- `CollectAllCoinsAndGems()`, used by the Magnet, plays a shockwave of radius `diagonal/2` and collects every magnetic collectable (127-135).

---

## 7. Bugs and quirks (file:line)

### 7.1 Active with the shipped data (these affect gameplay)

| ID | Bug | Location | Effect |
|---|---|---|---|
| B1 | Boomerang monster contact damage never fires. `timeSinceLastMeleeAttack` is never incremented. Separately, the check uses `targetLayer` 256 (Player Full, a **trigger**), which `OnCollisionStay2D` never reports. | `BoomerangMonster.cs:11, 52-59` (condition at 54, reset at 57) | atk 10 / atkspeed 2 are dead data. The monster only hurts with boomerangs (5 per hit). |
| B2 | Each pooled reuse creates an extra `Center Transform` GameObject. It is never destroyed, and the old ones pile up as children. | `Monster.cs:78-80` | Hierarchy and memory growth: about one GameObject per spawn, roughly 2.1k per run. |
| B3 | Respawn state is not reset. Ranged and Throwing `state` and `timeSinceLastAttack` survive pooling; only `outOfRangeTime` is reset. Melee and Boss attack timers also persist. | `RangedMonster.cs:21-27`, `ThrowingMonster.cs:21-27`, `MeleeMonster.cs:9`, `BossMonster.cs:14` | A recycled Ranged monster that died while Shooting respawns in Shooting state off-screen. It stands still (while animating), may fire immediately from off-screen, and only resumes Walking after more than 2 s out of range (1 s for Throwing). |
| B4 | Spawn direction weighting cancels itself: `extraWeight = sum(dots)/5 = 0`. | `EntityManager.cs:233-246` | While the player moves, 100% of spawns are on the leading edge(s). `playerDirectionSpawnWeight` is inert. |
| B5 | Kill count increments after `OnKilled`. `DespawnMonster(..., true)` is hard-coded. | `Monster.cs:170-172`; `GameOverDialog.cs:21` | The victory screen undercounts by 1. Cleanup kills would count as player kills. |
| B6 | Final boss loot is effectively lost. Loot drops at death time 0, but `LevelPassed` freezes time (`timeScale = 0`) and banks coins at about 0.3 s. | `Monster.cs:140-141, 170`; `LevelManager.cs:108-114` | The 50-coin bag and the Boss Chest from the final boss are never collected. |
| B7 | The charge vector is not normalized. | `ChargeBossAbility.cs:61-64, 91` | Dash acceleration is proportional to the player distance at lock: far charges are very fast, close charges crawl until the 2 s failsafe. |
| B8 | The shotgun fan is asymmetric: it divides by `bulletCount` instead of `bulletCount−1`. | `ShotgunBossAbility.cs:55` | Angles are −22.5…+13.5°, biased 4.5° clockwise. |
| B9 | `ComputeThrowTime` sums bounciness^1..^n instead of ^0..^(n−1), so it underestimates the time in air by a factor of `bounciness`. | `Throwable.cs:138-147` (used at `ThrowingMonster.cs:79`, `GrenadeBossAbility.cs:52`) | Lead targeting uses 0.847 s (real 1.694 s + 0.5 s roll) for the Gravity Well, and 1.385 s (real 1.979 s + 0.3 s) for the Boss Grenade. |
| B10 | Gravity Monster has `acceleration: 0`, so `drag = 0`. | `Gravity Monster.asset:22`; `Monster.cs:83`; `ThrowingMonster.cs:40` | It never walks and is immune to weapon knockback (√0 = 0). Physics pushes are never damped, so it drifts forever once bumped. It never updates its grid cell. Its `atk` 10 is never applied, because `GravityThrowable` only pulls. |
| B11 | Speed model: `drag = accel/spd²` with linear drag gives a top speed of **spd²**, not spd. | `Monster.cs:82-83` (same for the player at `Character.cs:259`) | Every movespeed is effectively squared. Reproduce this if you want to match the feel. |
| B12 | The melee cooldown uses `Mathf.Repeat` on an ever-growing timer, keeping the remainder. | `MeleeMonster.cs:21, 56` | After a long time without contact, the first two hits can land less than 0.5 s apart, as little as one physics step. |
| B13 | Dying monsters keep acting for about 0.3 s. Melee and Boomerang `FixedUpdate` lack an `alive` check, and the legs collider stays enabled. | `MeleeMonster.cs:24-30`, `BoomerangMonster.cs:23-44`, `Monster.cs:132-172` | Corpses keep moving and blocking, the Boomerang monster can throw while dying, and dying monsters stay targetable through the grid until despawn. |
| B14 | The Throwing monster's death throw fires even for non-player deaths, and it aims at its own position plus player velocity × 0.847 s, not at the player. | `ThrowingMonster.cs:83-87, 76-81` | A gravity well appears at or near the corpse about 0.5 s after death (immediately if the player is still). |

### 7.2 Latent (not triggered by the current data)

| ID | Bug | Location |
|---|---|---|
| L1 | Mini bosses are spawned from the **final-boss** pool. `miniBosses[i].bossPrefab` is ignored. Only `miniBosses[0]` is used, and an empty array throws every frame. | `EntityManager.cs:93-94`; `LevelManager.cs:75-78` |
| L2 | Bullet Hell's `bulletPrefab` is `Boss Grenade`, which has a GrenadeThrowable and no Projectile. `ProjectilePool` would get `null` from `GetComponent<Projectile>()` and throw an NRE in `Init`. No boss uses the ability. | `Bullet Hell Boss Ability.prefab:47`; `ProjectilePool.cs:28-29`; `BulletHellBossAbility.cs:22, 53` |
| L3 | `KillAllMonsters()` is never called (commented out at the final-boss spawn). | `LevelManager.cs:83` |
| L4 | Float `Random.Range` includes its maximum. If `r == total`: side −1 throws IndexOutOfRange; `SelectMonster` returns −1, which makes `MonsterIndexMap[−1]` throw KeyNotFound (the spawn is then retried next frame because the timer was not reset); the boss idles 1 s. The chance is about 1e-7 per roll. | `EntityManager.cs:249-269`; `MonsterSpawnTable.cs:66-75` → `LevelManager.cs:68`; `BossMonster.cs:57-71` |
| L5 | `SelectMonsterWithHPMultiplier` returns (−1, 0) if the HP keyframes don't reach `t`. It reuses the loop variable `i` for a second loop. The `t == 0` path indexes `healthBuffs[monsterIdx]` without checking for −1. | `MonsterSpawnTable.cs:24-48` (lines 29, 37, 44) |
| L6 | Dead parameters: `GrenadeBossAbility.timeInAir` is never assigned. `Throwable.Setup` ignores its 5th argument (`timeInAir`); ThrowingMonster passes −909. | `GrenadeBossAbility.cs:14, 50`; `Throwable.cs:44-54`; `ThrowingMonster.cs:78` |
| L7 | `MonsterIndexMap` is cached in a non-serialized ScriptableObject field. It goes stale if the monster lists change during an editor session. | `LevelBlueprint.cs:28-45` |
| L8 | Unused fields: `BossAbility.useTime`; every ability's `timeSinceLastAttack`; `BossMonster.Freeze()`; `ChargeBossAbility.radius`; `Monster.knockedBack` and `currWalkSequenceFrame`; MonsterBlueprint `recovery`, `armor` and `name`; boss `atk` and `atkspeed`; the `dissolveMaterial` path. | various |

### 7.3 Spatial-grid issues

| ID | Issue | Location |
|---|---|---|
| G1 | The `(dims−1)` scaling makes the last row and column degenerate. `CloseToEdge` is asymmetric: a rebuild triggers within 1.11 u of the min edges but only at or past the max edges. | `SpatialHashGrid.cs:211, 219-220, 228, 235` |
| G2 | Out-of-bounds clients are clamped into the border cells. The grid only covers 10×10 u around the player, while side spawns land at x = ±5.5, outside it. Far monsters pile into the edge cells, so queries near an edge scan many clients. Results stay correct because of the distance filter. | `SpatialHashGrid.cs:216-217` |
| G3 | Stale cells: Throwing never updates, Ranged doesn't update while Shooting, the Charge dash doesn't update, and knockback or pushes outside a family's update path are missed. Queries gather candidates by cell, so stale entries can be missed. | `ThrowingMonster.cs` (no call); `RangedMonster.cs:41`; `ChargeBossAbility.cs:45-50` |
| G4 | `UpdateClient` only compares the min and max cells before deciding to skip the update. | `SpatialHashGrid.cs:182-183` |

### 7.4 Minor or visual

- Enemy bullets and pellets include the Chest layer (1280), so chests silently absorb enemy shots (`Projectile.cs:109-124`).
- Default Chest: Bomb can never drop, because the cumulative total passes 1 at the Health entry with `dropChance: 1` (`Default Chest.asset:33-38`).
- A boss bumping an ability chest (Boss Chest) opens the player's ability dialog (`Chest.cs:61-70`, `BossMonster.cs:109-112`).
- Hitbox size depends on which global-time animation frame is showing at spawn. This matters for GhostFairy, whose frame 0 is 24×20 while frames 1-3 are 24×24 (`Monster.cs:70-77`).
- Death particles (lifetime 0.75 s) are cut off at the 0.30 s despawn.
- Damage text spawns at the feet (the sprite child's pivot), not the body centre (`Monster.cs:109`).
- Bullets never despawn off-screen; that check is commented out (`Projectile.cs:73-76`).

---

## 8. Reproduction notes for the new game

These are suggestions. The reference's actual behaviour is documented above, so you can choose to copy it or fix it.

1. **Data you can port 1:1:**
   - Every stat in 1.2–1.4.
   - The three level tables in 5.3–5.5.
   - The boss ability parameters in 4.3.
   - Ability selection as "weighted random by score, re-rolled every time an ability ends".
   - The HP rule `HP = base × (1 + buff(t))`.
   - The chest schedule (1 at start, then 2 every 30 s).
   - 25 White1 gems at start.
2. **To match the feel exactly:**
   - Monster top speed ≈ movespeed², reached almost instantly.
   - Knockback impulse = k·√(accel/spd²).
   - Enemies can't push the player (player mass 99999). Bosses have mass 99999 too.
   - 0.15 s white hit flash, 0.30 s death sequence, monsters animate in sync.
3. **Decide explicitly whether to keep these reference behaviours (they look unintended):**
   - B1: Boomerang monster has no contact damage.
   - B4: spawns appear only ahead of a moving player.
   - B7: charge speed depends on distance.
   - B8: skewed fan.
   - B9: short lead time on throws.
   - B10: immobile, knockback-immune, damage-less Gravity monster.
   - B12: double-hit on first contact.
4. **Bugs worth fixing in any re-implementation:**
   - B2: leaked centre transform.
   - B3: reset all per-spawn state.
   - B5 and B6: count the kill before `OnKilled`, and let the final-boss loot resolve before the victory freeze.
   - L1: give each boss its own prefab/pool.
   - L2: Bullet Hell prefab.
   - L4: use an exclusive upper bound in the weighted picks.
   - Grid issues G1–G3.
