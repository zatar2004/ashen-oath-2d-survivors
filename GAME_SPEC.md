# Ashen Oath — The Last Vigil: Game Spec and Technical Decisions

Working title (provisional): **Ashen Oath — The Last Vigil**. The title is the localization key `game.title` plus Player Settings product name `Ashen Oath` (set in `Assets/Game/Editor/ProjectSetup.cs`), so renaming touches two places.

This file records what the game is, the decisions taken, and how the code is organised. Numbers live in `BALANCE.md` (generated from the data) and the visual rules in `ART_BIBLE.md`. Progress is tracked in `IMPLEMENTATION_STATUS.md`.

## 1. Environment (verified 2026-11-01)

| Item | Decision |
|---|---|
| Unity | **6000.6.0f1** (installed at `D:\Unity\Hub\Editor\6000.6.0f1`, Windows + Android modules with SDK/NDK/OpenJDK). Unity 6000.4.3f1 is also installed but unused. The reference records 2021.3.21f1; it was read only, never opened or upgraded. |
| Project | `D:\my projects\claude test` (fresh Universal 2D template, separate from the reference). |
| Render pipeline | URP 17.6 with the **2D Renderer**. All sprites use unlit materials (`Sprite-Unlit-Default`, plus two small project shaders: `AshenOath/SpriteFlash` for hit flashes and `AshenOath/SpriteAdditive` for glows). Lighting is painted into the vector art; atmosphere comes from post-processing. Depth sorting: custom transparency axis (0, 1, 0). |
| UI | UI Toolkit (runtime) with the **advanced text generator** (`-unity-text-generator: advanced`), which shapes Arabic and handles bidirectional text. |
| Input | Input System 1.20 only (`activeInputHandler = Input System`). Actions: `Assets/Game/Input/AshenOathControls.inputactions`. |
| Removed packages | `com.unity.ai.assistant` (pre-release, ~680 MB, its relay exposed an unauthenticated HTTP API on all interfaces), `com.unity.ai.inference`, `com.unity.visualscripting`, `com.unity.learn.iet-framework` and the template's Welcome tutorial folder. Re-add AI tools from Package Manager if wanted; the game does not need them and must run offline. |
| Art pipeline | SVG sources in `ArtSource/` → headless Chrome renders (`Tools/ArtPipeline/svg-render.mjs`) → post-processed PNGs (`export_art.py`) → Unity sprites. Verified: gradients, clip paths, masks, opacity, thin strokes and anti-aliased edges render correctly with straight alpha. |
| Fonts (SIL OFL) | Almarai (Latin + Arabic body), Bodoni Moda (Latin headings), Noto Sans Mono CJK TC (Chinese, from the reference project, OFL). |

## 2. Game summary

Single-player 2D survivors-like in a ruined medieval borderland during an eclipse. Free movement in an endless arena (*The Fallen Watch*), automatic weapons, rising enemy pressure, experience gems and level-ups, weapon and passive upgrades, chests, four consumable slots, three heroes, six regular enemies in four behaviour families, a miniboss at 5:00 and a final boss at 10:00. Victory = final boss killed. Coins persist and buy heroes and permanent upgrades.

Full content requirements follow the original specification (sections 6–18 of the brief). Key rules restated here because code depends on them:

- **Experience:** gems worth 1, 2, 10, 50. Level 2 needs 5 XP; after reaching a new level L the next requirement grows by +10 (L < 10), +13 (10–19), +16 (20–29), +20 (30+). Sequence: 5, 15, 25, 35, 45, 55, 65, 75, 85, 98, 111, … (`LevelCurve`).
- **Offers:** up to 3 distinct cards; a 4th with chance `clamp01(1 − 1/Luck)`; owned-ability preference `clamp01(1 + 0.3·parity − 1/Luck)` (parity 2 on even levels, 1 on odd), attempted for up to two owned abilities. Maxed abilities leave the pool; when everything is exhausted a fallback resource is granted.
- **Abilities:** 22 definitions (14 weapons/recovery + 8 passives). Stage pool = 19 (excludes Oathsteel Thrust, Runic Siege Arbalest, Returning Hatchet). Oathsteel Thrust max level 1; everything else max level 5. Rarity weights 50/25/15/9/1; Falcon Fletching 25.
- **Stage:** 600 s; miniboss once at 300 s; at 600 s regular spawning stops and the final boss spawns once. Spawn-rate keys: 0 s 1/s, 60 s 3, 258 s 4.5, 288 s 1, 330 s 1.5, 390 s 3.5, 585 s 6, 600 s 2 (then off). Probability keys: the default table of the brief (12 keys × 6 enemies).
- **Chests:** one at the start, then two every 30 s. 25 low-value gems around the start.

## 3. Decisions taken

| Topic | Decision | Why |
|---|---|---|
| World scale | 1 unit = 128 px; camera keeps at least 22 × 12.5 units visible (16:9 → ortho size 7). | Readable heroes (~1.4 units tall) with room for hordes. |
| Reference numbers | Reference speeds are converted as `movespeed² × 2.49` (its drag model gives top speed = movespeed², and our view is 2.49× wider than its 10-unit view). | Keeps the reference's relative pacing. |
| Armour | Flat reduction; if armour ≥ hit, at most 1 damage gets through; never negative. | Reference rule; can never heal. |
| Player hit grace | 0 s by default (configurable in `CombatSettings.playerHitGrace`); per-enemy contact cooldowns limit damage. | Matches the reference feel. |
| Fractional damage | Health is a float; the HUD shows `ceil(health)` so a living hero never shows 0. | Displayed health matches real state. |
| Statistics | Damage dealt counts only applied damage (capped at the target's remaining health). Kills count only player kills; relocating or clearing enemies never counts. | Brief §9, §20. |
| Tie rule | If the player and the final boss die in the same simulation step, the run is a **Victory**. | Deterministic, documented. |
| Pause | `PauseService` holds one token per owner (pause menu, level-up, focus loss, results); time resumes only when no token remains. | Brief §15, defect 15. |
| Simulation | Systems are plain C# classes ticked in a fixed order by `RunController` on scaled time, split into ≤ 1/30 s steps; views sync in `LateUpdate`. Frame stalls are capped at 0.25 s. | Frame-rate independent damage and spawning; testable without frames. |
| Run payout | Applied once per run id (`SaveService.ApplyRunResult` ignores repeats). Abandoning from the pause menu keeps the coins collected so far, once. | Brief §16. |
| Saves | JSON in `persistentDataPath`, schema version 1, written to a temp file and swapped with `File.Replace` (previous file kept as `.bak`); damaged saves fall back to the backup, then defaults (corrupt copy kept). Purchases deduct coins and grant ownership in one write, rolled back on failure. | Brief §16, defect 1. |
| Localization | Own lightweight system (JSON tables per locale in `Assets/Game/Localization`), no extra package. Strings stored in logical order; shaping by the advanced text generator. | Offline, no downloads, full control. |
| Data | ScriptableObjects in `Assets/Game/Data`, generated and refreshed by `Ashen Oath > Rebuild Content` (`ContentBuilder*.cs`); `GameConfig` in `Resources` so any scene can boot alone. | Data-driven, reproducible, directly openable scenes (defect 12). |
| Animation | Articulated cutout rigs built from SVG part groups, animated procedurally (`HumanoidAnimator`): idle, walk with planted contacts, hit, four attack styles with anticipation/contact/follow-through/recovery, death. Rigs mirror to face left. | Real joint animation without bouncing static images. |

## 4. Code layout (`Assets/Game/Scripts`, assembly `AshenOath.Runtime`)

| Folder | Contents |
|---|---|
| Core | `GameRoot` (persistent services, auto-created before the first scene), `PauseService`, `SimClock` (steps, hit-stop), `Rng`, `SceneFlow` |
| Data | All ScriptableObject definitions (heroes, abilities, passives, enemies, bosses, stage, loot, chests, consumables, permanent upgrades, rigs, audio cues, `GameConfig`, `CombatSettings`) |
| Gameplay | `RunController` (scene driver), `RunContext` (systems, events), `RunStats`, `LevelCurve`/`ExperienceTrack` |
| Player | `PlayerUnit`, `PlayerStats` (rebuilt from hero + permanent + passives, never incremental), `PlayerController`, `PlayerView` |
| Combat | `DamageService` (the only path that changes health), `DamageMath` |
| Enemies | `EnemyUnit` (pooled, full reset), `EnemySystem` (brains, knockback, separation, contact damage for every family, statuses, death), `EnemyView` + factory pooled per rig |
| Abilities | `AbilityInstance`, `AbilitySystem`, weapon implementations in `Weapons/` |
| Spawning | `WaveDirector` (interpolated keys, budgeted spawning, bosses), `SpawnPlacer` (outside the view, movement-biased) |
| World | `SpatialHash` (rebuilt every step), `CameraRig`, `GroundView` |
| Animation | `RigView`, `HumanoidAnimator` |
| VFX | `VfxService` (pooled sprite effects with a budget), `HitFeedback`, `DamageNumbers` |
| UI | `RunHud`, `UiFactory` + `Overlay`, `MainMenuController` |
| Save, Localization, Audio, Input | services used by `GameRoot` |

Editor tools (`Assets/Game/Editor`, assembly `AshenOath.Editor`): `ProjectSetup`, `ContentBuilder*`, `ArtImportPostprocessor`, `BuildScript`.

Adding a system for a later milestone: implement `IRunSystem` (and `IRunView`/`IRunDisposable` if needed) and register it from a `RunExtensions.Register(ctx => ctx.Register(new MySystem(ctx)))` call in a `[RuntimeInitializeOnLoadMethod]`, or add it in `RunController.Begin`.
