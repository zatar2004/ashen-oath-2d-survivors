# Reference analysis: experience, loot, chests, collectables, characters and persistence

**Reference project:** VampireSurvivorsClone (MIT, Unity 2021.3.21f1, Input System 1.5.0, Localization 1.3.2).
**Root:** `C:/Users/jhad1/Downloads/VampireSurvivorsClone-main/VampireSurvivorsClone-main`. All paths below are relative to this root.
**Method:** static reading of C# scripts, `.asset`, `.prefab`, `.unity` YAML and `.meta` GUIDs. Nothing from the reference was built, opened in Unity or executed. Values marked **(derived)** were computed from code/YAML (e.g. probabilities, XP tables). They were not measured at runtime.

Build scenes (ProjectSettings/EditorBuildSettings.asset): index 0 = `Assets/Scenes/Game/Main Menu.unity`, index 1 = `Assets/Scenes/Game/Level 1.unity`. The Level 1 scene's `LevelManager` uses `Assets/Blueprints/Levels/Level 1.asset` (Level 1.unity:19397). `Test Level.asset` is not referenced by any scene.

---

## 0. Key numbers at a glance

| Topic | Value | Source |
|---|---|---|
| XP for first level-up | 5 | Character.cs:31-32 |
| Per-level requirement growth | +10 when reaching levels 2-9, +13 for 10-19, +16 for 20-29, +20 for 30+ | CharacterBlueprint.cs:21-31, Character.cs:147-148 |
| Gem XP values | White1 = 1, Blue2 = 2, Green10 = 10, Red50 = 50 | ExpGem.cs:6-12 |
| Coin values | Bronze1 = 1, Silver2 = 2, Gold5 = 5, Pouch30 = 30, Bag50 = 50 | Coin.cs:5-12 |
| Initial gems | 25 x White1 around the player | Level 1.asset:202-203 |
| Chest schedule | 1 chest at start, then 2 chests every 30 s, no cap | LevelManager.cs:40, 88-97; Level 1.asset:199-201 |
| Chest distance from player | half screen diagonal + 0.5 + Random(0, 10) | EntityManager.cs:79, 331; Level 1.unity:13982-13984 |
| Regular chest (Default Chest) effective odds | 25% 50-coin bag, 12% Red Potion, 11% Magnet, 52% Health, **0% Bomb** | Default Chest.asset:19-38 (derived) |
| Inventory | 4 slots: Bomb x2, Health x2, Magnet x1, Red Potion x2 | CollectableTypes/*.asset; Level 1.unity slot overrides |
| Health potion | +50 HP instantly (C# default 30, prefab overrides it to 50) | Health.prefab:146 |
| Red potion | +50 HP spread over 30 s | Red Potion.prefab:161-162 |
| Bomb | 300 damage to every monster on screen (+1 unit margin) | Bomb.prefab:145; EntityManager.cs:137-146 |
| Magnet | every gem and coin in the world flies to the player | Magnet.cs:5-9; EntityManager.cs:127-135 |
| Persistence | one PlayerPrefs int key: `"Coins"` | grep of all scripts |
| Character ownership | `CharacterBlueprint.owned` changed in memory only, never saved | CharacterCard.cs:104-105 |

---

## 1. Experience and level progression

### 1.1 Gem tiers

`GemType` enum (ExpGem.cs:6-12). The enum's integer value is the XP granted: `playerCharacter.GainExp((float)gemType)` (ExpGem.cs:47).

| GemType | XP | Sprite (`Sprites/Gems/Gems.png` slice) | Trail colour (Exp Gem.asset:22-25) | Dropped by (Level 1) |
|---|---|---|---|---|
| `White1 = 1` | 1 | gems-new_1 | `{r: 0.1254902, g: 0.6666667, b: 0.8666667, a: 1}` (light blue, despite the name) | 初級小兵 (90%); 25 initial gems |
| `Blue2 = 2` | 2 | gems-new_0 | `{r: 0.078431375, g: 0.4156863, b: 0.7686275, a: 1}` | 中級小兵 (30%), Ranged Monster (90%) |
| `Green10 = 10` | 10 | gems-new_2 | `{r: 0.3647059, g: 0.85098046, b: 0.43137258, a: 1}` | 高級小兵 (10%), Boomerang Monster (40%), Gravity (50%) |
| `Red50 = 50` | 50 | gems-new_3 | `{r: 0.82745105, g: 0.16078432, b: 0.16862746, a: 1}` | Mini Boss and Final Boss (100%) |

- All gems use one pooled prefab, `Prefabs/Exp Gem/經驗球.prefab`. Its sprite and trail colour are set per type in `ExpGem.Setup` (ExpGem.cs:31-42).
- Gems are `magnetic: 1` (經驗球.prefab:58), so a Magnet collects them. They never expire and never merge. There is no XP-gain multiplier anywhere.

### 1.2 Starting XP state

Character.cs:29-32: `currentLevel = 1`, `currentExp = 0`, `nextLevelExp = 5`, `expToNextLevel = 5`.
XP is **cumulative**: `currentExp` never resets. `nextLevelExp` is the cumulative threshold, and `expToNextLevel` is the size of the current level's requirement.

### 1.3 Exact requirement formula

```csharp
// Character.cs:146-149 - runs after LevelUpCoroutine has ALREADY done currentLevel++ (Character.cs:162)
float prevLevelExp = nextLevelExp;
expToNextLevel += characterBlueprint.LevelToExpIncrease(currentLevel);
nextLevelExp += expToNextLevel;

// CharacterBlueprint.cs:21-31 (same for every character)
public float LevelToExpIncrease(int level) {
    if (level < 10) return 10;
    if (level < 20) return 13;
    if (level < 30) return 16;
    else return 20;
}
```

Let R(L) be the XP needed to go from level L to level L+1. Then R(1) = 5, and R(L) = R(L-1) + inc(L), where `inc` is evaluated at the **new** level L.

| Level you are at (L) | Increment added when you reach L | Closed form R(L) (derived) |
|---|---|---|
| 1 | none (initial value 5) | 5 (= 10L - 5) |
| 2-9 | +10 | 10L - 5 |
| 10-19 | +13 | 13L - 32 |
| 20-29 | +16 | 16L - 89 |
| 30+ | +20 | 20L - 205 |

Full table **(derived)** by re-implementing the two snippets above:

| From -> to | XP for this level | Cumulative XP needed | | From -> to | XP for this level | Cumulative XP needed |
|---|---|---|---|---|---|---|
| 1 -> 2 | 5 | 5 | | 21 -> 22 | 247 | 2448 |
| 2 -> 3 | 15 | 20 | | 22 -> 23 | 263 | 2711 |
| 3 -> 4 | 25 | 45 | | 23 -> 24 | 279 | 2990 |
| 4 -> 5 | 35 | 80 | | 24 -> 25 | 295 | 3285 |
| 5 -> 6 | 45 | 125 | | 25 -> 26 | 311 | 3596 |
| 6 -> 7 | 55 | 180 | | 26 -> 27 | 327 | 3923 |
| 7 -> 8 | 65 | 245 | | 27 -> 28 | 343 | 4266 |
| 8 -> 9 | 75 | 320 | | 28 -> 29 | 359 | 4625 |
| 9 -> 10 | 85 | 405 | | 29 -> 30 | 375 | 5000 |
| 10 -> 11 | 98 | 503 | | 30 -> 31 | 395 | 5395 |
| 11 -> 12 | 111 | 614 | | 31 -> 32 | 415 | 5810 |
| 12 -> 13 | 124 | 738 | | 32 -> 33 | 435 | 6245 |
| 13 -> 14 | 137 | 875 | | 33 -> 34 | 455 | 6700 |
| 14 -> 15 | 150 | 1025 | | 34 -> 35 | 475 | 7175 |
| 15 -> 16 | 163 | 1188 | | 35 -> 36 | 495 | 7670 |
| 16 -> 17 | 176 | 1364 | | 36 -> 37 | 515 | 8185 |
| 17 -> 18 | 189 | 1553 | | 37 -> 38 | 535 | 8720 |
| 18 -> 19 | 202 | 1755 | | 38 -> 39 | 555 | 9275 |
| 19 -> 20 | 215 | 1970 | | 39 -> 40 | 575 | 9850 |
| 20 -> 21 | 231 | 2201 | | 40 -> 41 | 595 | 10445 |

There is no level cap in code.

### 1.4 Multi-level-up handling (Character.cs:125-172)

1. `GainExp(exp)` (125-129) does nothing if the player is dead. Otherwise it enqueues `GainExpCoroutine(exp)` in a `CoroutineQueue` (CoroutineQueue.cs:31-45). Pickups are processed strictly in order, one coroutine at a time, so no XP is lost while a level-up dialog is waiting.
2. `while (currentExp + exp >= nextLevelExp)` (136): use exactly `nextLevelExp - currentExp`, carry the remainder, and draw the bar full with `expBar.Setup(currentExp, 0, nextLevelExp)` (142). Then `yield return LevelUpCoroutine()`.
3. `LevelUpCoroutine` (157-172) does `currentLevel++` and sets the label to `"LV " + currentLevel` (176). It calls `abilitySelectionDialog.Open()`, which sets `Time.timeScale = 0` (AbilitySelectionDialog.cs:34). It then waits until `MenuOpen` is false (`AbilityCard.Selected` -> `Close()` -> `timeScale = 1`).
4. The requirement grows (section 1.3) and the bar is rebased to `[prevLevelExp, nextLevelExp]` (149).
5. The loop repeats, giving **one dialog per level gained**. Leftover XP is added with `expBar.AddPoints(exp)` (152-153).
6. If a level-up finds no ability options, the dialog spawns the **Failsafe Chest** 1 unit above the player and closes immediately (AbilitySelectionDialog.cs:44-50). If several levels are gained at once with no options, several failsafe chests appear stacked at the same point in the same frame.
7. While a dialog is open, the queue keeps ticking: `yield return null` is not affected by time scale. Gems that are still flying freeze, because flight uses `Time.deltaTime`.

The XP bar is a `PointBar` (PointBar.cs) whose min/max are the previous and next cumulative thresholds. Its `onFull`/`onEmpty` UnityEvents are not wired in the scene (Level 1.unity:189-194).

### 1.5 Initial gems

LevelManager.cs:38 calls `EntityManager.SpawnGemsAroundPlayer` (EntityManager.cs:289-297) with 25 `White1` gems (`initialExpGemCount: 25`, `initialExpGemType: 1`, Level 1.asset:202-203).
- Direction is uniformly random. Distance is `sqrt(Random.Range(1, minSpawnDistance^2))`, which is area-uniform between radius 1 and half the screen diagonal.
- These gems have no spawn animation.
- Collecting all 25 XP reaches level 3 with 5/25 XP toward level 4 **(derived)**.
- For comparison, `Test Level.asset` (unused) has `initialExpGemCount: 100`, `initialExpGemType: 2`, `chestSpawnDelay: 2`.

---

## 2. Loot tables

### 2.1 Algorithm (Utilities/LootTable.cs, Utilities/Loot.cs)

- **Entry:** `Loot<T>` with `item`, `dropChance` (`[Range(0,1)]`), and `coinType` (`[HideInInspector]`, default `Bronze1`) (Loot.cs:8-12). `coinType` matters only for chest entries whose item is the coin prefab (Chest.cs:41-43).
- **`TryDropLoot` / `TryDropLootObject` (LootTable.cs:13-45), used by monsters:**
  - Rolls `Random.Range(0f, 1.0f)` once.
  - Walks the entries in order, adding up `dropChance`. The first entry with `rand < cumulative` drops.
  - If no entry matches, nothing drops.
- **`DropLootObject` (LootTable.cs:58-78), used by chests:** same walk, but something must drop.
  - If nothing matches, it logs `Debug.LogError("Failed to drop loot, ensure drop chances add up to 100%.")` and returns the **last** entry (70-75).
  - If the table is empty, it logs an error and returns `null` (76-77). `Chest.SpawnLoot` would then throw on `loot.item` (Chest.cs:36).
- **No normalisation.** The effective chance of entry i is `min(cum_i, 1) - min(cum_(i-1), 1)`. Entries after the cumulative total reaches 1.0 can never drop.
- Unity's `Random.Range(float, float)` includes the maximum. A table that sums to exactly 1 can therefore fall through on `rand == 1.0` (odds about 1 in 2^23).
- A monster makes **two independent rolls**, one for gems and one for coins, so it can drop both (Monster.cs:175-181).
- **Luck does not affect any loot table.**

### 2.2 Monster drops (Assets/Blueprints/Monsters/**; `gemLootTable:` at line 23 and `coinLootTable:` at line 28 of each asset)

The `coinType` values inside monster tables are ignored. Drop chances below are the YAML `dropChance` values. "Effective" chances and expected values are **(derived)**.

| Monster `name` (asset) | hp | Level 1 spawn index | Gem table (item: dropChance) | Gem effective | Expected XP per kill | Coin table (item: dropChance) | Coin effective | Expected coins per kill |
|---|---|---|---|---|---|---|---|---|
| 初級小兵 "junior minion" (Melee/初級小兵.asset) | 10 | 0 | `1: 0.9` | 90% White1 | 0.9 | `1: 0.15`, `2: 0.03`, `5: 0.01` | 15% / 3% / 1% / 81% none | 0.26 |
| 中級小兵 "intermediate minion" (Melee/中級小兵.asset) | 30 | 1 | `2: 0.3` | 30% Blue2 | 0.6 | same as above | same | 0.26 |
| 高級小兵 "senior minion" (Melee/高級小兵.asset) | 50 | 2 | `10: 0.1` | 10% Green10 | 1.0 | same as above | same | 0.26 |
| Ranged Monster (Ranged/射擊小兵.asset) | 25 | 3 | `2: 0.9` | 90% Blue2 | 1.8 | `1: 0.4`, `2: 0.09`, `5: 0.01` | 40% / 9% / 1% / 50% none | 0.63 |
| Boomerang Monster (Boomerang/Boomerang Monster.asset) | 45 | 4 | `10: 0.4` | 40% Green10 | 4.0 | `5: 0.2`, `30: 0.01` | 20% Gold5 / 1% Pouch30 / 79% none | 1.3 |
| Gravity (Throwing/Gravity Monster.asset) | 10 | 5 | `10: 0.5` | 50% Green10 | 5.0 | `5: 0.1` | 10% Gold5 | 0.5 |
| Shotgun Boss (Boss/Mini Boss.asset) | 250 | spawns once when levelTime > `spawnTime: 300` | `50: 1` | 100% Red50 | 50 | `50: 1` | 100% Bag50 | 50, plus a Boss Chest |
| Shotgun Boss (Boss/Final Boss.asset) | 500 | spawns once when levelTime > `levelTime: 600` | `50: 1` | 100% Red50 | 50 | `50: 1` | 100% Bag50 | 50, plus a Boss Chest (unreachable, see bug B5) |

The Level 1 spawn index comes from `LevelBlueprint.MonsterIndexMap` (LevelBlueprint.cs:29-45) and the `monsters` array in Level 1.asset:37-51. The spawn-chance curves themselves belong to the monster/spawning report.

Drops appear at the monster's position with a bounce and can be collected during it. Loot is dropped only when `Killed(killedByPlayer = true)` (Monster.cs:140-141). That is the default from `TakeDamage`, so bomb kills drop loot too.

### 2.3 Coin denominations

`CoinType` enum (Coin.cs:5-12). The enum value is the number of coins added: `statsManager.IncreaseCoinsGained((int)coin.CoinType)` (EntityManager.cs:313).

| CoinType | Coins | Sprite (Coin.asset:17-21) | Sources in data |
|---|---|---|---|
| `Bronze1 = 1` | 1 | `Sprites/Coins/Coin1.png` | melee and ranged monsters |
| `Silver2 = 2` | 2 | `Coin2.png` | melee and ranged monsters |
| `Gold5 = 5` | 5 | `Coin5.png` | melee/ranged 1%, Boomerang 20%, Gravity 10% |
| `Pouch30 = 30` | 30 | `Coin30.png` | Boomerang 1%; a Default Chest entry with `dropChance: 0` (never) |
| `Bag50 = 50` | 50 | `Coin50.png` | bosses 100%; Default and Failsafe chest 25%; Boss Chest 50% (loot path only) |

- One prefab (`Prefabs/Coin/金幣.prefab`) is used for every coin; only the sprite changes.
- Coins are `magnetic: 1` (金幣.prefab:56).
- The Coin CollectableType has `inventoryStackSize: 0` (CollectableTypes/Coin.asset:15), so coins fly straight to the player.

### 2.4 "Coin pouch"

- `CoinType.Pouch30` is simply a coin worth 30.
- `Assets/Scripts/Collectables/CoinPouch.cs` (lines 5-15) is an **empty stub**: `Init` stores a `Character` and nothing else. No prefab, scene or asset references its GUID (`9022cb6f6981045b490b69c90a88b19f`). There is no coin-pouch mechanic.

### 2.5 Chest loot tables (Assets/Blueprints/Chests/*.asset)

Item GUIDs resolve to: `abf49d6c...` = `Prefabs/Coin/金幣.prefab`, `258c1507...` = `Prefabs/Chest/Health.prefab`, `117fe352...` = `Prefabs/Chest/Red Potion.prefab`, `33f802a3...` = `Prefabs/Chest/Magnet.prefab`, `ca21385e...` = `Prefabs/Chest/Bomb.prefab`.

**Default Chest** (`abilityChest: 0`, Default Chest.asset:15-38). Level 1 uses it for the initial chest and every timed chest (Level 1.asset:199).

| # | item | `dropChance` | `coinType` | cumulative | effective (derived) |
|---|---|---|---|---|---|
| 1 | Coin | 0 | 30 | 0 | 0% |
| 2 | Coin | 0.25 | 50 | 0.25 | **25%** (50 coins) |
| 3 | Red Potion | 0.12 | 1 | 0.37 | **12%** |
| 4 | Magnet | 0.11 | 1 | 0.48 | **11%** |
| 5 | Health | 1 | 1 | 1.48 | **52%** |
| 6 | Bomb | 0.43 | 1 | 1.91 | **0% (unreachable)** |

The chances sum to 1.91, so the table is misconfigured: regular chests never drop a Bomb. Expected coins per Default Chest = 12.5 **(derived)**.

**Failsafe Chest** (`abilityChest: 0`, Failsafe Chest.asset:15-32). It is referenced only as `failsafeChestBlueprint` on the AbilitySelectionDialog (Level 1.unity:8615). Entries: Coin `coinType: 50` at 0.25, Magnet 0.25, Health 0.25, Bomb 0.25, so 25% each.

**Boss Chest** (`abilityChest: 1`, Boss Chest.asset:15-26). It is referenced by Mini Boss.asset:48 and Final Boss.asset:49. Entries: Coin `coinType: 50` at 0.5 and Health (`coinType: 2`, ignored) at 0.5. The table is used only when no ability can be offered (section 2.6).

**Powerup Chest** (Powerup Chest.asset:14-28). It has no `abilityChest` key, so the C# default `false` applies. Entries: Health 0.25, Magnet 0.25, Bomb 0.5. Nothing references its GUID (`677887c7...`), so it is **unused**.

Each chest opening produces exactly one item, or the ability dialog.

### 2.6 Boss and ability chest behaviour

- **Boss death.** `BossMonster.DropLoot` (BossMonster.cs:77-82) calls the base gem+coin drop, then `SpawnChest(chestBlueprint, transform.position)`. The Boss Chest appears exactly where the boss died, with no overlap check (EntityManager.cs:347-354).
- **Opening an ability chest.** `Chest.Open` computes `spawnLoot = !abilityChest || !AbilitySelectionDialog.HasAvailableAbilities()` (Chest.cs:64).
  - **At least one ability still has `level < maxLevel`** (AbilityManager.cs:145-160, Ability.cs:79-82): no item drops. After 0.1 s the level-up dialog opens with `Open(false)` (Chest.cs:67-70). This is a free pick: `currentLevel` does not change, and there is no failsafe chest if it ends up empty.
  - **Every ability is maxed:** the Boss Chest table is rolled instead (50% 50-coin bag, 50% Health potion).
- **Bosses open chests.** When a boss bumps into any chest it calls `chest.OpenChest(false)` (BossMonster.cs:109-112). Loot spawns on the ground and is not auto-collected. If the chest is an ability chest, the dialog still opens, because Chest.cs:69-70 never checks `openedByPlayer`.

### 2.7 Fallbacks when nothing is eligible

| Situation | Behaviour | Reference |
|---|---|---|
| Monster roll passes every entry | no drop | LootTable.cs:30-45 |
| Chest roll passes every entry (sum < 1, or rand == 1.0) | error logged, **last** entry drops | LootTable.cs:70-75 |
| Chest table empty | error logged, `null` returned, then NullReferenceException in `Chest.SpawnLoot` | LootTable.cs:76-77; Chest.cs:36 |
| Level-up with no abilities left | Failsafe Chest at player + (0, 1); dialog closes | AbilitySelectionDialog.cs:40-50 |
| Ability chest, no abilities left | rolls the chest's own loot table | Chest.cs:64-66 |
| Ability chest whose dialog ends up with 0 cards (abilities ran out during the 0.1 s wait) | dialog closes; no loot and no failsafe chest | Chest.cs:69-70; AbilitySelectionDialog.cs:47 |
| Consumable whose type has no inventory slot | used immediately on pickup | Collectable.cs:66-70 |
| Inventory slot full | pickup refused; item stays where it is | Collectable.cs:54-58 |

---

## 3. Chests

### 3.1 Spawn schedule (Level 1)

| When | What | Reference |
|---|---|---|
| Level start | 1 Default Chest | LevelManager.cs:40 |
| Every `chestSpawnDelay: 30` s | `chestSpawnAmount: 2` Default Chests | LevelManager.cs:88-97; Level 1.asset:199-201 |
| Boss killed by player | 1 Boss Chest at the death position | BossMonster.cs:77-82 |
| Level-up with no ability options | 1 Failsafe Chest at player + (0, 1) | AbilitySelectionDialog.cs:48 |

Details of the timed chests:
- The timer adds `Time.deltaTime`, so it pauses during dialogs. The remainder carries over through `Mathf.Repeat`.
- It never stops, including after 600 s while the final boss is alive.
- There is no cap on chests, and unopened chests never despawn. If none are opened, 41 chests exist by 10:00 **(derived)**.
- `chestSpawnAmount` is a `float` (LevelBlueprint.cs:23) used as a loop bound.
- C# defaults match Level 1: `chestSpawnDelay = 30`, `chestSpawnAmount = 2` (LevelBlueprint.cs:22-23).

### 3.2 Placement around the player (`EntityManager.SpawnChest`, EntityManager.cs:321-345)

- **Spawn radius.** `minSpawnDistance = screenDiagonalWorldSpace / 2`, computed once in `Init` (EntityManager.cs:74-79).
- **Position formula:**
  `pos = player + Random.insideUnitCircle.normalized * (minSpawnDistance + monsterSpawnBufferDistance + Random.Range(0, chestSpawnRange))`
  with the scene values `monsterSpawnBufferDistance: 0.5` and `chestSpawnRange: 10` (Level 1.unity:13982, 13984). The C# default for `chestSpawnRange` is 5 (EntityManager.cs:18).
- **Direction** is uniform. Unlike monster spawning, it has no movement-direction bias.
- **Overlap rule.** If the position is within 0.5 of any existing chest, re-roll. Up to 100 re-rolls (`while (overlapsOtherChest && tries++ < 100)`), then the last position is used anyway. Overlap with the player or monsters is not checked.
- **Screen size.** `CharacterCamera` (CharacterCamera.cs:15; `width: 5` at Level 1.unity:1151) sets `orthographicSize = 5 / aspect` in Awake. The visible width is therefore always 10 world units and the height is 10/aspect. The scene's serialized `orthographic size: 3.5` (Level 1.unity:1100) is overwritten.
- **Resulting chest distances (derived):**
  - 16:9 landscape: half-diagonal is about 5.74, so chests appear 6.24 to 16.24 units away.
  - 9:16 portrait: about 10.20, so 10.70 to 20.70 units away.
  - Either way, chests always appear just off-screen or further.
- Boss and failsafe chests use the positioned overload, which does no overlap check.

### 3.3 Chest prefab (`Prefabs/Chest/寶箱.prefab`)

- Layer 10, "Chest" (line 16).
- Non-trigger `CircleCollider2D` with `m_Radius: 0.1` (lines 52-67). This is the collider that opens the chest.
- Trigger `BoxCollider2D` with `m_Size: {x: 0.35, y: 0.18}` (lines 68-93). No code uses it.
- `Rigidbody2D` with `m_BodyType: 1`, i.e. kinematic (line 102).
- Sprite child scale 1.5. The closed, opening and open sprites come from the blueprint (Kenney `WizardTilemap.png`).
- Chests are pooled (`ChestPool`). Loot is parented to the ChestPool transform, not the chest.
- The 2D layer collision matrix is all-collide (ProjectSettings/Physics2DSettings.asset:56).

### 3.4 Opening flow (Gameplay/Chest.cs)

1. **Appear** (82-94): scale goes 0 to 1 over 0.5 s (`t += dt*2`, EaseInQuart). The first `Collider2D`, the circle, is disabled during this, so a chest cannot be opened while appearing.
2. **Trigger:** `OnCollisionEnter2D` with the player GameObject calls `OpenChest(true)` (96-102). The `opened` flag blocks double opening. Because opening needs a physical collision, the player bumps into the chest.
3. **`Open`** (61-80):
   - Sprite changes to `openingChest`.
   - Decide loot vs. ability dialog.
   - `SpawnLoot`: instantiate the item at the chest, `Init`, `Setup` with the spawn animation. If opened by the player, call `Collect(FromChest)` immediately (34-49). The item pops up for `0.2/saSpeed` s, then flies to its inventory slot or to the player.
4. Wait 0.1 s. Sprite changes to `openChest`. An ability chest now opens the dialog.
5. Wait 0.15 s, shrink scale 1 to 0 over 0.5 s (EaseOutQuart), then `DespawnChest` returns it to the pool.

All waits use scaled time. The source's own comment at line 60 calls this code "truly atrocious".

---

## 4. Collectables and consumables

### 4.1 Shared behaviour (Collectables/Collectable.cs)

- **Pickup trigger.** `OnTriggerStay2D` fires when the item's trigger overlaps the player's `CollectableCollider` (164-170). That collider is a trigger circle with `m_Radius: 0.4` and `m_Offset: {x: 0, y: 0.3}` (Level 1.unity:2804-2806). Item triggers are 0.1 for gems and coins and 0.2 for consumables. Pickup therefore happens when centres are within about 0.5 or 0.6 units **(derived; every root scale is 1)**.
- **No passive attraction.** There is no pull radius and no pickup-range upgrade anywhere in the scripts.
- **`Collect(mode)`** (48-71):
  1. Ignore the call if the item is already being collected.
  2. If the item is storable (`inventoryStackSize > 0`), has a slot, and the slot is full, return. The call is retried every physics step while the player overlaps the item.
  3. Otherwise mark it as being collected, disable its collider, and remove it from the magnetic list.
  4. Fly to the inventory slot if the item is storable and a slot exists; otherwise fly to the player.
- **`FlyToPlayer`** (80-105):
  - Duration is `lerpTime * sqrt(distance)`.
  - Easing is `EaseInBack(t, c)` with `c = juiciness / distance` (EasingUtils.cs:7-11). The item first moves backward, more so for close items: at d = 0.5 it dips to about -65% of the distance **(derived)**.
  - The target is the player's moving `CenterTransform`. `OnCollected()` runs at the end.
- **`FlyToInventory`** (107-132):
  - `AddItemBeingCollected`, so the item counts toward capacity at once.
  - Optional chest pop.
  - 0.5 s cubic ease-in (`timeScale = 2`, `c = 0`) to `Camera.main.ScreenToWorldPoint(slot.position)`. The canvases are Screen Space Overlay (`m_RenderMode: 0`).
  - `SetActive(false)`, then `FinalizeAddItemBeingCollected`.
- **Spawn bounce** (134-148):
  - Height `saHeight` using a 4-hop bounce (EasingUtils.cs:24-37), duration `1/saSpeed`, horizontal drift `Random.Range(±saOffsetMax)`.
  - Monster drops and chest items stay collectable during the bounce (`collectableDuringSpawn = true`).

C# defaults (Collectable.cs:11-18) are `saSpeed 1`, `saHeight 1`, `saOffsetMax 0.2`, `juiciness 2`, `lerpTime 1`, `magnetic false`. Each prefab overrides them:

| Prefab | CollectableType (stack) | saSpeed | saHeight | saOffsetMax | juiciness | lerpTime | magnetic | trigger radius | Item-specific |
|---|---|---|---|---|---|---|---|---|---|
| Exp Gem/經驗球.prefab (lines 51-64, 80) | Exp Gem (0) | 1 | 1 | 0.4 | 3 | 0.4 | 1 | 0.1 | type set at spawn |
| Coin/金幣.prefab (49-62, 78) | Coin (0) | 0.9 | 0.8 | 0.3 | 3 | 0.4 | 1 | 0.1 | type set at spawn |
| Chest/Health.prefab (133-146, 162) | Health (2) | 0.9 | 0.8 | 0.3 | 3 | 0.6 | 0 | 0.2 | `healAmount: 50` (C# default 30, Health.cs:7) |
| Chest/Red Potion.prefab (149-162, 136) | Red Potion (2) | 0.9 | 0.8 | 0.3 | 3 | 0.6 | 0 | 0.2 | `healAmount: 50`, `healTime: 30` |
| Chest/Magnet.prefab (49-55, 76) | Magnet (1) | 0.9 | 0.8 | 0.3 | 3 | 0.6 | 0 | 0.2 | none |
| Chest/Bomb.prefab (133-145, 161) | Bomb (2) | 0.9 | 0.8 | 0.3 | 3 | 0.6 | 0 | 0.2 | `bombDamage: 300` (no C# default) |

The stack sizes come from CollectableTypes/*.asset line 15: Bomb `2`, Coin `0`, Health `2`, Magnet `1`, Red Potion `2`. Exp Gem.asset has no key, so the C# default 0 applies (CollectableType.cs:7).

Some prefabs still contain stale serialized keys the scripts no longer have: `storeInInventory` and `collectedAudio` (Health.prefab:139-145, 金幣.prefab:55-61, 經驗球.prefab:57-63). No script plays a pickup sound.

### 4.2 Effects when used (`OnCollected`)

| Item | Effect | Reference |
|---|---|---|
| Health | `GainHealth(50)` instantly, then the object is destroyed. Healing is clamped to the blueprint `hp`; max HP never changes. | Health.cs:9-13; Character.cs:244-250 |
| Red Potion | Reactivates itself with the sprite hidden. Each frame for 30 s it heals `Time.deltaTime * 50 / 30` (about 1.667 HP/s), then it is destroyed. Several potions heal in parallel. Healing pauses when `timeScale` is 0. | RedPotion.cs:11-28 |
| Magnet | `CollectAllCoinsAndGems()`: every collectable in `MagneticCollectables` (all gems and coins at any distance) flies to the player. Plays a background shockwave visual (radius = half diagonal). Consumables on the ground are not affected. | Magnet.cs:5-9; EntityManager.cs:127-135 |
| Bomb | `DamageAllVisibileEnemies(300)`: each living monster whose transform is inside the camera rectangle plus a 1-unit margin takes 300 damage with zero knockback. Plays a full-screen white flash over 0.25 s of unscaled time. Kills drop loot and count as kills, but bomb damage is **not** added to DamageDealt. | Bomb.cs:9-13; EntityManager.cs:137-178 |
| Exp gem | `GainExp(value)`, then returns to the pool | ExpGem.cs:44-50 |
| Coin | `DespawnCoin`: adds `(int)CoinType` to the run's coins, then returns to the pool | Coin.cs:36-39; EntityManager.cs:309-316 |

### 4.3 Inventory slot logic (Gameplay/Inventory/*)

The `Inventory` component (Level 1.unity:248-255) holds 4 `InventorySlot` instances, all from the `Prefabs/UI/Inventory Button.prefab` prefab. Each slot's type is set by a prefab override in the scene:

| Slot (UI position) | CollectableType | Capacity | Input (PlayerInput action) | Override line |
|---|---|---|---|---|
| Button [Top] | Bomb | 2 | North Powerup: Z, 1, gamepad buttonNorth | Level 1.unity:2439-2442 |
| Button [Right] | Health | 2 | East Powerup: X, 2, buttonEast | Level 1.unity:2323-2326 |
| Button [Bottom] | Magnet | 1 | South Powerup: C, 3, buttonSouth | Level 1.unity:1037-1040 |
| Button [Left] | Red Potion | 2 | West Powerup: V, 4, buttonWest | Level 1.unity:20865-20868 |

- **Activation.** The actions are bound through the PlayerInput "Invoke Unity Events" mode (`m_NotificationBehavior: 2`, Level 1.unity:2632). Each action calls `UseItem()` (2722-2789). Clicking or tapping a slot button also calls `UseItem()` once (Inventory Button.prefab:281-284).
- **One slot per type.** Slots are stored in a `Dictionary<CollectableType, InventorySlot>` (Inventory.cs:12-21).
- **Capacity check:** `IsFull = items.Count + itemsBeingAdded.Count >= inventoryStackSize` (InventorySlot.cs:65-68). Items still flying reserve capacity, so two items picked up in the same frame cannot overfill a slot.
- **When the slot is full,** the item stays where it is: on the ground, or at the opened chest's position for chest loot. It is not auto-used and never despawns. It is picked up later when there is room.
- **`UseItem`** (InventorySlot.cs:49-63) is FIFO (`items[0].Use()`). It updates the count label, and the icon drops to alpha 0.5 when the slot is empty. It never checks pause, dialog or death state.
- Items are never auto-used on pickup. They must be activated.

### 4.4 Pickup attraction summary

- **Normal pickup** happens by touch only: player trigger 0.4 against item trigger 0.1 or 0.2.
- **Global pull:** the Magnet item is the only one, and it pulls gems and coins only.
- **Fly-to-player timing (derived):**
  - Gems and coins take `0.4 * sqrt(d)` s, e.g. about 1.26 s from 10 units.
  - Consumables flying to the inventory take 0.5 s, plus about 0.22 s when popped from a chest.

---

## 5. Characters

### 5.1 Blueprint fields (ScriptableObjects/CharacterBlueprint.cs:8-19)

`name`, `owned` (default `false`), `cost` (default `999`), `hp`, `recovery`, `armor` (int), `movespeed`, `luck`, `acceleration`, `walkSpriteSequence`, `walkFrameTime`, `startingAbilities` (ability prefabs).

### 5.2 All character blueprints (Assets/Blueprints/Characters/*.asset, lines 15-34)

The Main Menu `CharacterSelector` lists all three, in this order (Main Menu.unity:1418-1421).

| Asset | `name` | `owned` | `cost` | `hp` | `recovery` | `armor` | `movespeed` | `luck` | `acceleration` | `walkFrameTime` | Sprite sheet | `startingAbilities` (prefab, English name) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Main Character Blueprint.asset | Blue | 1 | 999 | 100 | 0 | 0 | 1.15 | 1 | 50 | 0.1 | Sprites/Characters/MainCharacterBlue.png | Fixed Direction Stab Ability ("Sword") |
| Test Character Blueprint 1.asset | Test | 1 | 999 | 50 | 0 | 0 | 1 | 1 | 50 | 0.1 | MainCharacterGray.png | Bazooka Gun Ability ("Bazooka"), Molotov Ability ("Molotov"), Book Ability ("Axe"), Dagger Ability ("Dagger") |
| Test Character Blueprint 2.asset | Test | 0 | 799 | 110 | 0 | 0 | 1.15 | 2 | 50 | 0.1 | MainCharacterPurple.png | Bat Ability ("Bat"), Lightsaber Ability ("Lightsword"), Grenade Ability ("Grenade") |

English ability names come from `Localization/Tables/Ability Text/Ability Text_en.asset`, matched by each prefab's `localizedName` key. All eight starting abilities have `rarity: 50` (Common).

### 5.3 How each stat is used

- **hp:** starting and maximum HP. It never grows: health bar max is set at Character.cs:90 and healing clamps at Character.cs:248-249.
- **armor** (Character.cs:189-192): `if (armor >= damage) damage = damage < 1 ? damage : 1; else damage -= armor;`. That is a flat reduction with a minimum of 1 damage per hit (unless the hit itself is below 1). Armor is registered as an upgradeable value (Character.cs:102-104).
- **movespeed / acceleration:**
  - Each FixedUpdate does `velocity += moveDir * acceleration * dt` (Character.cs:122).
  - `drag = acceleration / movespeed^2` (Character.cs:259).
  - **(Derived, not runtime-verified):** with Box2D linear damping, terminal speed = acceleration / drag = **movespeed squared** units/s, so 1.15 gives 1.3225 and 1 gives 1.0. The menu displays speed linearly (section 5.4).
- **luck** affects only the level-up dialog (AbilityManager.cs:204-216):
  - `OwnedChance = 1 + 0.3*x - 1/luck`, where x = 2 on even levels and 1 on odd levels. It is rolled for each of up to 2 owned-ability slots.
  - `FourthChance = 1 - 1/luck`.
  - Luck 1 gives OwnedChance 0.3 (odd level) / 0.6 (even level) and **never** a 4th card.
  - Luck 2 gives 0.8 / 1.1 and a 50% chance of a 4th card.
  - Luck has **no** effect on loot.
- **recovery:** never read by any script (dead field). Health regeneration comes only from the Recovery ability.
- **startingAbilities:** instantiated and `Select()`ed at level start, and excluded from the level's random ability pool (AbilityManager.cs:40-58).
- **walkSpriteSequence / walkFrameTime:** drive the player's sprite animation. There is one generic player object in the scene, and its look comes from the blueprint.

### 5.4 Character card display (Main Menu/CharacterCard.cs:48-64, 122-134)

- **Fields shown:** raw `name` (not localized), `hp`, `armor`, speed shown as `RoundToInt(movespeed / 1.15 * 100) + "%"`, `luck`, and starting ability icons.
- **Speed values (derived):** Blue 100%, Test 87%, Test 100%.
- **Button when owned:** "Select", in `selectColor {r: 0, g: 0.6901961, b: 0.39215687}` (green).
- **Button when not owned:** `String.Format("{0} (${1})", "Buy", cost)`, i.e. "Buy ($799)", in `buyColor {r: 0.8509804, g: 0.1764706, b: 0.14117648}` (red). Colours are at Character Card.prefab:270-271.
- Localized labels (Character Text_en.asset): Health, Speed, Armor, Starting Abilities, Luck, Buy, Select.

### 5.5 How selection reaches the game scene

1. `MainMenu.Start` (MainMenu.cs:11-14) calls `CharacterSelector.Init` (CharacterSelector.cs:15-28), which builds one card per blueprint.
2. The card button calls `CharacterCard.Selected` (Character Card.prefab:1778). If the character is owned, it calls `CharacterSelector.StartGame(bp)`.
3. `StartGame` runs `CrossSceneData.CharacterBlueprint = bp;` then `SceneManager.LoadScene(1);` (CharacterSelector.cs:30-34). `CrossSceneData` is a static class with one auto-property (CrossSceneData.cs:3-6).
4. In Level 1, `Character.Awake` reads `characterBlueprint = CrossSceneData.CharacterBlueprint;` (Character.cs:74). `AbilityManager.Init` uses it for the starting kit and `Character.Init` uses it for the stats.
5. "Try Again" (`LevelManager.Restart`, LevelManager.cs:116-120) reloads the scene with the same static value. "Main Menu" loads scene 0 (122-126).
6. The Main Menu's Shop (商城) and Upgrade (強化) buttons have empty `m_OnClick` (Main Menu.unity:1807, 2182). Coins can only buy characters.

### 5.6 Opening Level 1 directly (no fallback)

`CrossSceneData.CharacterBlueprint` is `null`, so:
1. `LevelManager.Start` calls `Init`. `entityManager.Init` succeeds.
2. `abilityManager.Init` throws a **NullReferenceException at AbilityManager.cs:41** (`playerCharacter.Blueprint.startingAbilities`).
3. The rest of `LevelManager.Init` (LevelManager.cs:33-44) never runs: no dialog init, no `Character.Init`, no initial gems, no first chest, no background, no inventory.
4. `Character.FixedUpdate` throws every physics step: through `StopWalkAnimation` into SpriteAnimator.cs:39 when idle, or at Character.cs:122 when moving.
5. `LevelManager.Update` keeps running the timer and spawning monsters and chests.
6. The first pickup (inventory dictionary is null) or the first hit (`armor` is null, Character.cs:189) also throws.

The scene must be started from Main Menu. The reference README says the same.

---

## 6. Persistence

### 6.1 What is stored

| Data | Storage | Read at | Written at |
|---|---|---|---|
| Total coins | `PlayerPrefs` int, key **`"Coins"`** (default 0) | CoinDisplay.cs:14, 19; CharacterCard.cs:101; LevelManager.cs:103, 111 | CharacterCard.cs:104 (minus cost); LevelManager.cs:104 (plus run coins on death); LevelManager.cs:112 (plus run coins on level passed) |
| Character ownership | `public bool owned` serialized in each CharacterBlueprint `.asset` (Main 1, Test 1 1, Test 2 0) | CharacterCard.cs:56, 99, 126 | CharacterCard.cs:105, **in memory only** |

- No other PlayerPrefs keys, save files or serialization exist.
- `PlayerPrefs.Save()` is never called; Unity writes PlayerPrefs on a clean quit.
- Stats, best time and levels reached are not persisted.

### 6.2 Purchase flow (Main Menu/CharacterCard.cs:97-115)

1. Card button `Selected()`: if `!owned`, read `PlayerPrefs.GetInt("Coins")`.
2. If `coins >= cost`, call `PlayerPrefs.SetInt("Coins", coins - cost)` and set `owned = true`. Then update the button text and colour and call `coinDisplay.UpdateDisplay()`.
3. If coins are short, nothing happens. There is no feedback.
4. If already owned, `StartGame` (section 5.5).

### 6.3 Ownership bug (purchase deducts coins but does not save ownership)

```csharp
// Main Menu/CharacterCard.cs
104:  PlayerPrefs.SetInt("Coins", coinCount - characterBlueprint.cost);   // persisted
105:  characterBlueprint.owned = true;                                      // ScriptableObject field, memory only
```

- Nothing writes ownership to PlayerPrefs or a file, and nothing loads it at startup.
- **In a player build:** the deduction is permanent, but the character is locked again after the next launch. The player can buy it again and pay twice.
- **In the Editor (general Unity behaviour, not verified here):** a runtime change to a ScriptableObject asset survives until the asset is reloaded, and may be written to the `.asset` if it is saved. This can hide the bug during development.

### 6.4 Run payout and duplication risk

```csharp
// Gameplay/LevelManager.cs:100-114
public void GameOver()   { Time.timeScale = 0; int c = PlayerPrefs.GetInt("Coins"); PlayerPrefs.SetInt("Coins", c + statsManager.CoinsGained); gameOverDialog.Open(false, statsManager); }
public void LevelPassed(Monster m) { Time.timeScale = 0; int c = PlayerPrefs.GetInt("Coins"); PlayerPrefs.SetInt("Coins", c + statsManager.CoinsGained); gameOverDialog.Open(true, statsManager); }
```

(Condensed; the original code spans several lines.)

**When the payout happens:**
- On player death: `OnDeath` -> `GameOver`, hooked at LevelManager.cs:36.
- On final boss kill: `OnKilled` -> `LevelPassed`, hooked at LevelManager.cs:86.

The amount is whatever `CoinsGained` holds at that moment. Coins left on the ground are lost.

**Duplication risk: low but unguarded.**
- There is no `runEnded` flag, and both handlers read-add-write the same key.
- Normally the first handler's `timeScale = 0` freezes the other path: `Character.DeathAnimation` advances with `Time.deltaTime` (Character.cs:228-235), and `Monster.Killed` waits on scaled `WaitForSeconds` (Monster.cs:127, 154).
- A double payout therefore needs both to finish in the **same frame**, e.g. the player's death animation ends on the frame the final boss's death coroutine invokes `OnKilled`. In that case both add the coins and the dialog shows whichever ran last.
- "Try Again" does not pay out again.
- There is no revive flow. The Game Over prefab's 付費繼續 ("pay to continue") button is inactive (`m_IsActive: 0`, Game Over Dialog.prefab:1187) and its OnClick target is null (1292-1294).

**Paths that pay nothing (run coins are lost):**
- Pause menu "Main Menu" (Level 1.unity:7731, calls `LevelManager.ReturnToMainMenu`).
- The Escape key. `EscapeToQuit` lives in Main Menu, is kept alive with `DontDestroyOnLoad` and calls `Application.Quit()` from any scene (EscapeToQuit.cs:9-19).
- Killing the app.

**Final boss reward is effectively lost.**
- `OnKilled` fires about 0.3 s after `DropLoot`: `HitAnimation` 0.15 s, then `deathParticles.main.duration - 0.15` with `lengthInSec: 0.3` (Monster Death Particles.prefab:44; Monster.cs:148-170).
- The boss's Bag50 coin (bounce of about 1.1 s, collectable within about 0.5 units), Red50 gem and Boss Chest are almost never collected before the freeze and payout.

---

## 7. Stats tracked (Gameplay/StatsManager.cs)

| Stat | Field | How it is computed | Shown where |
|---|---|---|---|
| Monsters killed | `monstersKilled` (int) | `IncrementMonstersKilled()` from `EntityManager.DespawnMonster` (EntityManager.cs:203-208). It runs at the end of the death sequence, about 0.3 s after death, and `Monster.Killed` always passes `killedByPlayer: true` (Monster.cs:172). Every monster death counts: bosses, bomb kills, and anything sent through `KillAllMonsters` (currently unused; LevelManager.cs:83 is commented out). | HUD text, updated live; Game Over "Enemies Killed" (GameOverDialog.cs:21) |
| Coins gained | `coinsGained` (int) | `IncreaseCoinsGained((int)CoinType)` on each coin pickup (EntityManager.cs:309-316) | HUD, live; Game Over `"+" + CoinsGained`; added to PlayerPrefs at run end |
| Damage dealt | `damageDealt` (float) | `Character.OnDealDamage` -> `IncreaseDamageDealt` (Character.cs:84). Abilities invoke it with the **nominal damage per hit**, overkill included (Projectile.cs:86, Boomerang.cs:156/201, BookAbility.cs:50, etc.). Bomb damage is not included. | Game Over, raw `float.ToString()` |
| Damage taken | `damageTaken` (float) | After armor, per hit, overkill on the final hit included (Character.cs:189-198) | Game Over, raw float |
| Time | `LevelManager.levelTime` | `+= Time.deltaTime` each Update; pauses whenever `timeScale` is 0 (LevelManager.cs:57-58) | HUD via `GameTimer.SetTime`, format `mm\:ss` (GameTimer.cs:16-20). Not in Game Over, not saved. |
| Level | `Character.currentLevel` | +1 per level-up | HUD `"LV " + level` |

Only total coins persist between runs.

---

## 8. Bugs and risks in this area

Severity is my judgement. Items marked **(likely)** or **(possible)** rest on Unity engine semantics or timing and were not reproduced at runtime.

| ID | Severity | Bug | Where |
|---|---|---|---|
| B1 | High | Buying a character deducts and saves coins, but `owned` is set only on the in-memory ScriptableObject, so the purchase is lost on restart. No ownership save/load exists. | CharacterCard.cs:104-105 |
| B2 | High (data) | Default Chest drop chances sum to 1.91 and the loot roll is first-match cumulative without normalisation. Bomb (0.43) is unreachable; Health effectively 52%; Pouch30 entry has 0. | Default Chest.asset:19-38; LootTable.cs:58-69 |
| B3 | High (robustness) | Opening Level 1 directly leaves the character blueprint null. The first NullReferenceException is at AbilityManager.cs:41, initialization aborts, and errors repeat every physics step. There is no default character. | Character.cs:74; AbilityManager.cs:41; LevelManager.cs:30-44 |
| B4 | Medium **(likely)** | Inventory hotkeys go through PlayerInput Invoke Unity Events, which fires on started, performed and canceled. `UseItem()` (void, no phase check) can therefore run up to 3 times per key press and release, emptying a 2-stack (both bombs, both potions) with one tap. Clicking the UI button calls it once. | Level 1.unity:2632, 2722-2789; InventorySlot.cs:49-63; InputActions.inputactions (Button actions, no interactions) |
| B5 | Medium | Final boss rewards cannot be collected: `LevelPassed` freezes time about 0.3 s after its loot spawns. The final boss kill is also missing from the displayed kill count, because `OnKilled` (which opens the dialog) runs before `DespawnMonster` increments the counter. | Monster.cs:139-172; LevelManager.cs:85-86, 108-114 |
| B6 | Medium | Run coins are lost when leaving by pause menu "Main Menu", the Escape key, or killing the app. | LevelManager.cs:122-126; Level 1.unity:7731; EscapeToQuit.cs:16-18 |
| B7 | Low **(possible)** | The payout has no guard flag. If `GameOver` and `LevelPassed` resolve in the same frame, coins are added twice. | LevelManager.cs:100-114 |
| B8 | Medium **(possible)** | `AbilitySelectionDialog.Open` does not check whether the dialog is already open. Example trigger: an ability chest opens the dialog on the same frame a queued XP gain levels up (the CoroutineQueue runs even at timeScale 0). The second `Open` overwrites `displayedAbilities`, and the first batch, already pulled from the pools, is never returned, so those abilities stop being offered. | AbilitySelectionDialog.cs:30-43, 72-75; Chest.cs:67-70; Character.cs:165; CoroutineQueue.cs:36-45 |
| B9 | Low | Bosses open chests on contact. Loot falls on the ground, and a Boss Chest bumped by the final boss would open the ability dialog without the player touching it (`openedByPlayer` is ignored on the ability path). | BossMonster.cs:109-112; Chest.cs:64-70 |
| B10 | Low | An ability chest checks `HasAvailableAbilities()` and opens the dialog 0.1 s later. If the abilities ran out in between, the chest gives nothing. | Chest.cs:64-70; AbilitySelectionDialog.cs:44-50 |
| B11 | Low | Items can be used while paused, during the level-up dialog, or after death: no state checks in `UseItem`, and `GainHealth` has no `alive` check. | InventorySlot.cs:49-63; Character.cs:244-250 |
| B12 | Low | Bomb damage is not counted in DamageDealt (no `OnDealDamage` call). | EntityManager.cs:137-146 |
| B13 | Low | The kill counter ignores the `killedByPlayer` parameter and always passes `true`. | Monster.cs:172 vs. Monster.cs:132, EntityManager.cs:153 |
| B14 | Cosmetic | `SpawnLoot` nudges the **chest** (`transform.position += Vector3.back*0.001f`), not the item as the comment says. `ZPositioner` overrides z anyway. | Chest.cs:38 |
| B15 | Low | Chest coins are `Instantiate`d but later `Release`d into the CoinPool, mixing non-pooled objects (parented under ChestPool) into the pool. Harmless but untidy. | Chest.cs:36; Coin.cs:38; EntityManager.cs:315 |
| B16 | Negligible | `Random.Range(0f, 1f)` includes 1.0, so a chest table summing to exactly 1 can hit the error fallback; a boss's `dropChance: 1` can miss. | LootTable.cs:32-37, 60-75 |
| B17 | Low | `PlayerPrefs.Save()` is never called, so data can be lost on a crash or force-kill. | all PlayerPrefs call sites |
| B18 | Low | The Red Potion heals slightly more than 50 (the last frame overshoots) and keeps healing after death. | RedPotion.cs:20-26 |
| B19 | Low | `GameTimer` uses `mm\:ss`, which wraps after 60 minutes. | GameTimer.cs:19 |
| B20 | Data / design | The `recovery` stat is never used. Luck 1 means `FourthChance = 0`; luck below 1 gives negative chances. Two characters share the display name "Test". | CharacterBlueprint.cs:12; AbilityManager.cs:204-216; Test Character Blueprint 1/2.asset:15 |
| B21 | Observation | Effective top speed is movespeed squared (drag model), but the card shows speed as a linear % of 1.15. | Character.cs:122, 259; CharacterCard.cs:53 |
| B22 | Low | `EscapeToQuit` calls `DontDestroyOnLoad` without a singleton guard, so a duplicate accumulates each time Main Menu loads. | EscapeToQuit.cs:9-12 |
| B23 | Cosmetic | Stale serialized fields in prefabs (`storeInInventory`, `collectedAudio`). The gem's pickup audio clip GUID `1cc34cd39f4e34929ae51c22b318d5d5` matches no `.meta` in Assets, and no script plays it. | 經驗球.prefab:57-63; Health.prefab:139-145; 金幣.prefab:55-61 |

Checked and **not** bugs: the chest's appear animation disables the circle collider, which is the one that matters (GetComponent order: Transform, Chest, CircleCollider2D, BoxCollider2D, Rigidbody2D). Projectile, throwable and boomerang hit listeners are recreated in each `Setup`, so damage-dealt events do not pile up on pooled objects.

---

## 9. Notes for the new game (reproduce vs. fix)

- **Reproduce as-is (core feel):**
  - XP formula (start 5; band increments 10/13/16/20 using the new level) and one ability dialog per level with carry-over.
  - Gem values 1/2/10/50 and coin values 1/2/5/30/50.
  - Monster drop odds from section 2.2.
  - Chest every 30 s x2 just off-screen, plus one at start; one item per chest.
  - Consumable values: Health 50, Red Potion 50 over 30 s, Bomb 300 on-screen, Magnet pulls everything.
  - Inventory capacities 2/2/1/2 with in-flight reservation; touch pickup radius 0.4 (+item radius); EaseInBack "juicy" fly-in.
  - Character stats from section 5.2.
- **Decide deliberately:**
  - Default Chest odds: copy the effective 25/12/11/52/0 (no bombs), or the evident intent (normalised weights).
  - Whether to keep top speed = movespeed squared.
  - Whether luck should affect loot.
- **Fix in the new game:**
  - Save ownership (B1).
  - Use one guarded payout, including on quit-to-menu (B6/B7).
  - Allow a default character when the game scene is opened directly (B3).
  - Handle only the `performed` phase for hotkeys (B4).
  - Guard against reopening the dialog (B8).
  - Let the final boss rewards be collected, or pay them automatically (B5).

---

## Appendix A: GUID map used

| GUID | File |
|---|---|
| 8cebba9219e8740668e9101e947a97e4 | Scripts/ScriptableObjects/CharacterBlueprint.cs |
| 08306bf714eb8404c84961bcb89ad9f0 | Scripts/ScriptableObjects/ChestBlueprint.cs |
| ccbc07ee8c9984396ab5014bccdf8a29 | Scripts/ScriptableObjects/CoinBlueprint.cs |
| 686b535d7772f4571bb441181d2b2387 | Scripts/ScriptableObjects/ExpGemBlueprint.cs |
| 6550dd133f07a4f23913af2514011714 | Scripts/ScriptableObjects/CollectableTypes/BombCollectable.cs |
| 2439f563003f0416fabc328995810dda | Scripts/ScriptableObjects/CollectableTypes/CoinCollectable.cs |
| 9da4dab0531764c208216ffcbbfc4266 | Scripts/ScriptableObjects/CollectableTypes/ExpGemCollectable.cs |
| d20ba6a335bb24a91b3a6bbed2cc468f | Scripts/ScriptableObjects/CollectableTypes/HealthCollectable.cs |
| 39f7ed58e5db04ef4b3ff3262297c26b | Scripts/ScriptableObjects/CollectableTypes/MagnetCollectable.cs |
| 1a47d7659f43d4de2a563b2dd755f5f6 | Scripts/ScriptableObjects/CollectableTypes/RedPotionCollectable.cs |
| f916c058556634bda965c03fdfeb6e5f | Blueprints/CollectableTypes/Bomb.asset |
| 9f463212d52f24e2a9bd7750e9404642 | Blueprints/CollectableTypes/Coin.asset |
| a6e849b826d47497992e43dc7703f382 | Blueprints/CollectableTypes/Exp Gem.asset |
| 1e8881a96e3a8448090b9e33085e2889 | Blueprints/CollectableTypes/Health.asset |
| 71e596159c7584eb280a44ff72551933 | Blueprints/CollectableTypes/Magnet.asset |
| 92390e9f013254f2281bf566e602b1f3 | Blueprints/CollectableTypes/Red Potion.asset |
| 09c76747ee6d04f4d8f3605d2a164718 | Blueprints/Chests/Boss Chest.asset |
| 7306af3f2b7df4c818a7f7d847d30570 | Blueprints/Chests/Default Chest.asset |
| 46af59dce019b4b5cb49f8515ccd9f54 | Blueprints/Chests/Failsafe Chest.asset |
| 677887c7404da4ab6ab22ce89455dafd | Blueprints/Chests/Powerup Chest.asset (unreferenced) |
| 138b085873865480984b6ebcd8312fae | Blueprints/Characters/Main Character Blueprint.asset |
| 02309cd829b224b648ed3c3df7c86e6c | Blueprints/Characters/Test Character Blueprint 1.asset |
| afa99349eb3ad4e2aa7701749ec87eea | Blueprints/Characters/Test Character Blueprint 2.asset |
| abf49d6cb814647109c1773c37109e8e | Prefabs/Coin/金幣.prefab |
| 4fabfdfdc6c484336807c53a4f93611d | Prefabs/Exp Gem/經驗球.prefab |
| c124933462f2241329030e7c29e201ab | Prefabs/Chest/寶箱.prefab |
| 258c15079a6434b34906221b5d37fef5 | Prefabs/Chest/Health.prefab |
| 117fe352ae25741009f5067e2f424f17 | Prefabs/Chest/Red Potion.prefab |
| 33f802a3122ee457bb0af697a232abc4 | Prefabs/Chest/Magnet.prefab |
| ca21385e12ddd46a59abd05d62a778bc | Prefabs/Chest/Bomb.prefab |
| 6bf0c7ded38f2427f8fbf34693543d88 | Prefabs/Abilities/Melee Abilities/Fixed Direction Stab Ability.prefab |
| 035b777c757ec454ba0b4711eed2ef82 | Prefabs/Abilities/Projectile Abilities/Bazooka Gun Ability.prefab |
| 68faf193e4e8d451aa2229ed6155917b | Prefabs/Abilities/Throwable Abilities/Molotov Ability.prefab |
| 54bc67e1508814be78d516b6fe8d264e | Prefabs/Abilities/Proximity Abilities/Book Ability.prefab |
| 48e31f1d1283b43748c060fbc24e3df8 | Prefabs/Abilities/Melee Abilities/Dagger Ability.prefab |
| 83d30b9611c244f46b7a4bfc51d0276c | Prefabs/Abilities/Melee Abilities/Bat Ability.prefab |
| 1f4699d7a46c44170930119aed6fe806 | Prefabs/Abilities/Boomerang Abilities/Lightsaber Ability.prefab |
| 239414c0d2c944c0d9acb1762a720983 | Prefabs/Abilities/Throwable Abilities/Grenade Ability.prefab |
| 9022cb6f6981045b490b69c90a88b19f | Scripts/Collectables/CoinPouch.cs (unreferenced) |
