# Reference analysis: UI, menus, input, localization, scenes, rendering, shaders, settings, assets

Reference project: `VampireSurvivorsClone-main` (MIT, Unity **2021.3.21f1**, `ProjectSettings/ProjectVersion.txt:1`).
Root: `C:/Users/jhad1/Downloads/VampireSurvivorsClone-main/VampireSurvivorsClone-main`. **All paths below are relative to that root.**

How to read this report

- `File.cs:N` = C# line number. `Scene.unity LN` / `Prefab.prefab LN` = line number in the Unity YAML text file.
- Numbers are quoted exactly as serialized in `.unity` / `.prefab` / `.asset` / `.mat` YAML.
- The analysis was static (files read as data; nothing was executed, built or opened in Unity).
- Package source code (uGUI, TextMeshPro, Input System, Localization) is not in the repo (`Packages/` only holds `manifest.json` + lock file). Built-in UI component types were identified by their serialized field signatures (for example `m_OnClick` means Button and `m_UiScaleMode` means CanvasScaler), confirmed with their well-known script GUIDs.
- "Likely" marks a conclusion that depends on Unity runtime behavior I could not execute.

---

## 0. Key facts at a glance

| Topic | Value | Source |
|---|---|---|
| Render pipeline | Built-in (no SRP asset: `m_CustomRenderPipeline: {fileID: 0}`) | `ProjectSettings/GraphicsSettings.asset:42` |
| Rendering path | Forward (`m_RenderingPath: 1`, `m_DefaultRenderingPath: 1`) | `ProjectSettings.asset:849`, `GraphicsSettings.asset:45` |
| Color space | Gamma (`m_ActiveColorSpace: 0`) | `ProjectSettings.asset:50` |
| 2D sort | `m_TransparencySortMode: 3` (Custom Axis), `m_TransparencySortAxis: {x: 0, y: 0, z: 1}` | `GraphicsSettings.asset:43-44` |
| Input handling | `activeInputHandler: 2` (Both: legacy Input Manager and Input System) | `ProjectSettings.asset:920` |
| Packages of note | inputsystem 1.5.0, localization 1.3.2, textmeshpro 3.0.6, addressables 1.19.19 (dependency), adaptiveperformance 4.0.1 | `Packages/manifest.json`, `Packages/packages-lock.json` |
| Orientation | `defaultScreenOrientation: 3` (Landscape Left); autorotate flags are all 1 but only apply to Auto Rotation | `ProjectSettings.asset:11, 59-63` |
| Default resolution | 1920 x 1080, `fullscreenMode: 1`, `resizableWindow: 0`, `runInBackground: 1` | `ProjectSettings.asset:45-46, 102, 91, 79` |
| Mobile | Android min SDK 26, IL2CPP (`scriptingBackend: Android: 1`), ARMv7+ARM64 (`AndroidTargetArchitectures: 3`), `androidRenderOutsideSafeArea: 1`; iOS target 11.0, `targetDevice: 2` (iPhone + iPad) | `ProjectSettings.asset:172, 818-819, 255, 68, 187, 12` |
| Identity | `companyName: DefaultCompany`, `productName: project_mgd_vampire`, `bundleVersion: 0.1` | `ProjectSettings.asset:15-16, 137` |
| Scenes in build | 0 = `Assets/Scenes/Game/Main Menu.unity`, 1 = `Assets/Scenes/Game/Level 1.unity` | `ProjectSettings/EditorBuildSettings.asset:7-13` |
| UI system | uGUI + TextMeshPro, Screen Space Overlay canvases, CanvasScaler "Scale With Screen Size", reference 1920 x 1080, match mode Expand | see 1.2 / 1.4 |
| Localization | 3 locales: `en`, `zh`, `zh-Hant`; 6 table collections (5 string, 1 asset) | see section 3 |
| Persistence | `PlayerPrefs` key `"Coins"` only | `LevelManager.cs:103-104, 111-112`, `CharacterCard.cs:101-104`, `CoinDisplay.cs:14, 19` |

---

## 1. Scenes, menus and UI flows

### 1.1 Scenes

| Scene | Build index | Role | Root objects (YAML line) |
|---|---|---|---|
| `Assets/Scenes/Game/Main Menu.unity` | 0 | Title page plus character selection | `Main Camera` (L750), `UI Canvas` (L634, has `MainMenu`), `Font Localizer` (L323), `EventSystem` (L177), `Escape To Quit` (L834) |
| `Assets/Scenes/Game/Level 1.unity` | 1 | The only gameplay level (HUD, dialogs, player, managers) | `UI Canvas` (L13692), `World` (L8446) |
| `Assets/Scenes/Character Set Generation/Character Set Generation.unity` | not in build | Editor tool. Its `CharacterSetGenerator` writes every character of the string tables to `Assets/Fonts/CharacterSet.txt` on Start | `Main Camera` (L272), `Directional Light` (L126), `Character Set Generator` (L220) |

Scene transitions (all synchronous `SceneManager.LoadScene`, no loading screen):

- Character card "Select": `CharacterSelector.StartGame` sets static `CrossSceneData.CharacterBlueprint` then `LoadScene(1)` (`CharacterSelector.cs:30-34`, `CrossSceneData.cs:5`).
- Game over "Try Again": `LevelManager.Restart` sets `Time.timeScale = 1`, reloads the active scene by name (`LevelManager.cs:116-120`). The character persists through the static field.
- Pause / Game over "Main Menu": `LevelManager.ReturnToMainMenu` sets `Time.timeScale = 1`, `LoadScene(0)` (`LevelManager.cs:122-126`).
- `README.md` says to open the "`Main` scene in `Assets/Scenes/Game`", which does not exist (the scenes are `Main Menu.unity` and `Level 1.unity`). `Level 1` cannot be played directly: `Character.Awake` reads `CrossSceneData.CharacterBlueprint` (`Character.cs:74`), which is null unless the main menu set it, so `Character.Init` throws on `characterBlueprint.hp` (`Character.cs:89`).

### 1.2 Main Menu scene structure (real sibling order, back to front)

Many GameObject names are Chinese. Translations are given in brackets.

```
Main Camera            Camera ortho=1 size=5 near=0.3 far=1000 clearFlags=2(SolidColor) bg=(0.19215687,0.3019608,0.4745098) (L776)
UI Canvas              Canvas renderMode=0 (Overlay) (L694); CanvasScaler L683-688: m_UiScaleMode 1, ref 1920x1080,
                       m_ScreenMatchMode 1 (Expand), m_MatchWidthOrHeight 0.5; GraphicRaycaster; MainMenu (characterSelector L749)
├─ 背景 [Background]   full-stretch Image (first child, so drawn behind everything)
└─ Safe Area           SafeArea
   ├─ 首頁 [Home page]
   │  ├─ Title Bar     Image, top-stretch, pos y -63.99997, size 1000 x 181.11
   │  │  └─ Title      TMP + LocalizeStringEvent (UI Text/TitleName); default text 吸血鬼倖存者克隆版 [Vampire Survivors Clone]
   │  ├─ 按鈕 [Buttons] HorizontalLayoutGroup (L2512-2536) m_ChildAlignment 7 (LowerCenter), m_Spacing 0, inset sizeDelta -256 x -256
   │  │  ├─ 商城 [Shop]      Button 450x128. onClick L1805: "m_Calls: []" (NO LISTENER)
   │  │  │   ├─ Shop Text (LocalizeStringEvent UI Text/Shop)
   │  │  │   └─ RawImage > RawImage (1) texture Assets/Sprites/UI/UICoin.png (decorative icon above button)
   │  │  ├─ 開始 [Start]     Button 450x128 + Shadow. onClick L1581-1596 -> DialogBox.Open on "Dialog Box (Character Selection)"
   │  │  │   ├─ Start Text (LocalizeStringEvent UI Text/Start)
   │  │  │   └─ RawImage > RawImage (1) texture Assets/Sprites/Kenney/Skull.png
   │  │  └─ 強化 [Upgrades]  Button 450x128. onClick L2180: "m_Calls: []" (NO LISTENER)
   │  │      ├─ Upgrade Text (LocalizeStringEvent UI Text/Upgrades + an extra LocalizeFontEvent with empty lists, L1320-1343)
   │  │      └─ RawImage > RawImage (1) texture Assets/Sprites/Weapons/Bat.png
   │  └─ [PrefabInstance] Dialog Box (Character Selection)  (Assets/Prefabs/UI/Dialog Box.prefab, L2978) m_IsActive 0,
   │     overrides: appearInstantly 1, animationSpeed 3, previousDialog none, full-stretch rect, Back Button m_IsActive 0,
   │     Close Button resized 80x80 at (-10,-10), back text "<"
   │     ├─ (added) Coins        TMP "9999" placeholder + CoinDisplay; coin Image 64x64; top-right (-127.65991,-70.19995)
   │     └─ (added) 角色選擇頁 [Character selection page]
   │        ├─ Title   TMP + LocalizeStringEvent (UI Text/Character Selection), default 角色選擇
   │        └─ Content (Image) > Character Tiles  GridLayoutGroup m_CellSize {x: 384, y: 424}, m_Spacing {x: 16, y: 16},
   │                                              m_Constraint 0, m_ChildAlignment 1 (L1383-1405)
   │                                              + CharacterSelector (L1407-1423): 3 blueprints, card prefab, coinDisplay
   └─ [PrefabInstance] Locale Dropdown (Assets/Prefabs/UI/Locale Dropdown.prefab, L3151) top-left (20,-20), 200x50
Font Localizer         LocalizeFontEvent (L341-369), Fonts/Main Font, retargets 5 TMP texts (Title, Shop Text, Start Text, Upgrade Text, dialog Title)
EventSystem            EventSystem (m_FirstSelected {fileID: 0}, L227) + StandaloneInputModule (legacy, L196-214)
Escape To Quit         EscapeToQuit (DontDestroyOnLoad; Esc quits the application)
```

### 1.3 Main menu pages and buttons: what works and what does not

| Element | Wiring | Status |
|---|---|---|
| Start (開始) | `Main Menu.unity` L1581-1596: `DialogBox.Open` on the character-selection dialog (stripped object `438191656155057044`) | Works |
| Shop (商城) | `Main Menu.unity` L1805 `m_Calls: []` | **Non-functional** (no listener) |
| Upgrades (強化) | `Main Menu.unity` L2180 `m_Calls: []` | **Non-functional** (no listener) |
| Character dialog Close "X" | `Dialog Box.prefab` L125: `DialogBox.Close` | Works |
| Character dialog Back "<" | `Dialog Box.prefab` L529: `DialogBox.Return`. The Main Menu instance sets this button inactive | Hidden |
| Character card Buy/Select | `Character Card.prefab` L1776: `CharacterCard.Selected` | Works, but purchases are not persisted in builds (bug B1) |
| Locale dropdown | `Locale Dropdown.prefab` (`TMP_Dropdown` + `LocaleDropdown`) | Works, choice not persisted (B12) |
| `PageManager.cs` (multi-page switcher, `PageManager.cs:5-21`) | Not used by any scene or prefab (GUID grep) | Unused |
| `Assets/Prefabs/UI/Mode Tile.prefab` (text 闖關模式 [Stage mode], button 選擇 [Select] calling `Continue` on a null target, L203) | Referenced by nothing | Unfinished mode-select page |

There is no settings/options menu (no audio or graphics options). The only setting exposed to players is the language dropdown (main menu top-left, pause menu top-right).

Character selection details:

- `CharacterSelector.Init` (`CharacterSelector.cs:15-28`) is called from `MainMenu.Start` (`MainMenu.cs:11-14`). It instantiates one card per blueprint even though the dialog is still inactive, then calls `CharacterCard.UpdateLayout`. That is why `UpdateLayout` sizes ability icons from the hard-coded `startingAbilitiesRectSize = new Vector2(365, 85)` (`CharacterCard.cs:25, 82-94`): layout groups do not run on an inactive hierarchy.
- Blueprints, in order (`Main Menu.unity` L1418-1421):

| Asset | `name` (displayed, not localized) | owned | cost | hp | armor | movespeed | luck | sprite sheet |
|---|---|---|---|---|---|---|---|---|
| `Assets/Blueprints/Characters/Main Character Blueprint.asset` | `Blue` | 1 | 999 | 100 | 0 | 1.15 | 1 | MainCharacterBlue.png |
| `Assets/Blueprints/Characters/Test Character Blueprint 1.asset` | **`Test`** | 1 | 999 | 50 | 0 | 1 | 1 | MainCharacterGray.png |
| `Assets/Blueprints/Characters/Test Character Blueprint 2.asset` | **`Test`** | 0 | 799 | 110 | 0 | 1.15 | 2 | MainCharacterPurple.png |

- Card text (`CharacterCard.cs:48-56`): name = `characterBlueprint.name` (plain string). Speed is shown as `Mathf.RoundToInt(movespeed/1.15f*100f)+"%"`, so 1.15 shows "100%" and 1 shows "87%". Button text is the localized "Select", or `String.Format("{0} (${1})", Buy, cost)` (`CharacterCard.cs:122-134`). Button colors: `selectColor {r: 0, g: 0.6901961, b: 0.39215687}`, `buyColor {r: 0.8509804, g: 0.1764706, b: 0.14117648}` (`Character Card.prefab` L270-271).
- Buying (`CharacterCard.cs:97-115`) reads `PlayerPrefs "Coins"`. If `coins >= cost` it subtracts the cost and sets `characterBlueprint.owned = true`, which mutates the ScriptableObject. See B1. If coins are insufficient nothing happens (no feedback).

### 1.4 Level 1 HUD structure (real sibling order under `Safe Area`, back to front)

Canvas: `UI Canvas` renderMode 0 (Overlay, L13751). CanvasScaler L13740-13745: `m_UiScaleMode: 1`, `m_ReferenceResolution: {x: 1920, y: 1080}`, `m_ScreenMatchMode: 1` (Expand), `m_MatchWidthOrHeight: 1`. Sibling order was taken from the Safe Area RectTransform `m_Children` list. Later siblings render on top and win raycasts.

| # | Object | Rect (anchors, pos, size, pivot) | Notes |
|---|---|---|---|
| 1 | Upper UI | top-stretch, pos (0,-12), size (-24,100) | container |
| 1a | 經驗條 [Exp bar] (`PointBar`) | top-stretch, height 30 | background black; fill 前景 color `{r: 0, g: 0.46862754, b: 0.8301887}`; frame 畫面 gold `{r: 1, g: 0.812589, b: 0}` (L2048); `Level文本` TMP "LV 43" placeholder (L19235), set to `"LV " + level` (`Character.cs:176`) |
| 1b | Timer (`GameTimer`) | top-stretch, pos (0,-40), height 50 | `mm\:ss` (`GameTimer.cs:19`), placeholder "10:10" |
| 1c | 怪物已擊殺數量 [Monsters killed count] | top-right, pos (-250,-40), 200x50 | + Skull RawImage 64x64 |
| 1d | 金幣量 [Coin amount] | top-right, pos (-45,-40), 200x50 | + coin RawImage 50x50, tint `{r: 0.8962264, g: 0.83054006, b: 0.7228996}` |
| 1e | Abilities (GridLayoutGroup, Image disabled) | top-left, pos (0,-40), 800x120, cell 40x40 | **Empty and unreferenced** by any script (only listed in its parent's `m_Children`, L1812). Unfinished "owned abilities" HUD |
| 2 | 血量條 [Health bar] (`PointBar`) | anchored at screen center, pos (0,-45), 100x20, pivot bottom | fill `{r: 0.8490566, g: 0.22027414, b: 0.22027414}`, black background, gold frame inactive. Sits under the player because the camera is locked on the player |
| 3 | Movement Joystick (`TouchJoystick` + invisible Image, alpha 0, raycast target) | anchors (0,0)-(0.5,1): **left half of the safe area** | bounds Image 200x200 at (300,250) alpha 0.29411766 (built-in knob sprite 10913); knob 65x65 `Circle500.png` alpha 0.54509807. See 2.6 |
| 4 | Inventory Buttons (`Inventory`) | bottom-right, pos (-100,75), 400x400, pivot (1,0) | 4 `Inventory Button.prefab` instances 124x124 in a diamond (Top, Right, Bottom, Left). Three older scene-object buttons (Top/Right/Bottom) exist but are inactive (L333, L1225, L7904) |
| 5 | Ability Selection Dialog (`AbilitySelectionDialog`), inactive | full width, height minus 256 (sizeDelta (0,-256)) | **The root has no Image**, so there is no full-screen raycast blocker. Header 136 px tall, color `{r: 0.1137255, g: 0.1137255, b: 0.1137255}`, title TMP 200x50 (Game Text/Ability Selection). Ability Cards: HorizontalLayoutGroup, 1078x500, spacing 50, MiddleCenter |
| 6 | Pause Menu, inactive | full-stretch | Background full-screen black, alpha 0.392, raycast target (blocks clicks below). "Main Menu" button top-left (20,-20) 260x100, color `{r: 0.8207547, g: 0.18195976, b: 0.18195976}`, calls `LevelManager.ReturnToMainMenu` (L7729-7731). Locale Dropdown top-right (-20,-20) 200x50. **No Resume button**: resume is the Play/Pause toggle |
| 7 | Play/Pause Button (`Button` + `PauseMenu`) | bottom-center, 64x64 | white button with black icon (`PauseButton.png` / `PlayButton.png`), calls `PauseMenu.PlayPause` (L1672) |
| 8 | Game Over Dialog (prefab instance, root inactive) | root full-screen Image, alpha 0.49019608, raycast target | last sibling, so it covers everything including Play/Pause. See 1.7 |

Other HUD wiring: `StatsManager` updates kill and coin texts (`StatsManager.cs:21-31`). EventSystem uses StandaloneInputModule (L489+) with `m_FirstSelected: {fileID: 0}` (L520). Level 1 `Font Localizer` (L1384) retargets 2 texts: the pause "Main Menu" text and the Ability Selection header.

### 1.5 Pause flow

- `PauseMenu.PlayPause` (`PauseMenu.cs:16-32`) toggles `paused`. When pausing it sets `Time.timeScale = 0` only if `!timeIsFrozen`, swaps the button sprite to `playSprite` and shows the menu. Unpausing does the reverse (`timeScale = 1` only if `!timeIsFrozen`).
- `timeIsFrozen` is set only by `AbilitySelectionDialog` (`AbilitySelectionDialog.cs:35, 77`).
- Ways out of pause: the Play/Pause toggle again, or "Main Menu". There is no keyboard or gamepad pause binding. Esc quits the whole application (`EscapeToQuit`, DontDestroyOnLoad from the Main Menu).
- There is no `OnApplicationPause`/`OnApplicationFocus` handling anywhere (grep), so the game does not auto-pause when backgrounded. `runInBackground: 1` keeps desktop builds running when unfocused.

### 1.6 Level-up / ability selection flow

1. `Character.GainExp` queues `GainExpCoroutine` on a `CoroutineQueue` (`Character.cs:125-155`). For each level reached, `LevelUpCoroutine` calls `abilitySelectionDialog.Open()` and waits while `MenuOpen` (`Character.cs:157-172`). Several level-ups therefore open the dialog several times in a row.
2. Ability chests also open it: `Chest.Open` waits `WaitForSeconds(0.1f)` and then calls `entityManager.AbilitySelectionDialog.Open(false)` if the chest is an ability chest and abilities are available (`Chest.cs:61-79`).
3. `AbilitySelectionDialog.Open(bool failsafe = true)` (`AbilitySelectionDialog.cs:30-51`): `base.Open()` (instant, because `appearInstantly: 1`, L8607), `menuOpen = true`, `Time.timeScale = 0`, `pauseMenu.TimeIsFrozen = true`, activates `Level Up Particles`, then `abilityManager.SelectAbilities()`. With 0 results it spawns the failsafe chest (`Assets/Blueprints/Chests/Failsafe Chest.asset`) at player + `Vector2.up` (only if `failsafe`) and closes.
4. Number of cards: `3 + (Random < FourthChance ? 1 : 0)` with `FourthChance = 1 - 1/Luck` (`AbilityManager.cs:89, 213-216`). Luck 1 gives always 3 cards; luck 2 ("Test" character 2) gives a 50% chance of 4. Up to 2 owned abilities are offered, each with chance `OwnedChance = 1 + 0.3*x - 1/Luck`, where x = 2 on even levels and 1 on odd (`AbilityManager.cs:92-97, 204-208`).
5. Cards (`Assets/Prefabs/Abilities/Ability Card.prefab`, 300x400) pop in with `cardPopupDelay = 0.1` x index (L8616) and `appearSpeed = 3` (about 0.33 s, unscaled, `AbilityCard.cs:66-79`). Name and description come from localized strings. The button text is "Select", or `"Upgrade (" + level + " -> " + (level+1) + ")"` for owned abilities (`AbilityCard.cs:45`). Both the full-card "Background Button" (L1081) and the "Selection Button" (L443) call `AbilityCard.Selected`, which runs `ability.Select()` then `Close()`.
6. `Close()` (`AbilitySelectionDialog.cs:72-80`): returns all displayed abilities to the pools, `Time.timeScale = 1`, `TimeIsFrozen = false`, hides particles.

### 1.7 Game over / level passed flow

- Death: `Character.TakeDamage` reaches 0 HP, then `DeathAnimation` runs (`Character.cs:218-242`): red vertical-wipe material, `_Wipe` 0 to 1 over 1 s (scaled time), then `WaitForSeconds(0.5f)`, then `OnDeath`, then `LevelManager.GameOver` (`LevelManager.cs:100-106`): `timeScale = 0`, coins banked to PlayerPrefs, `gameOverDialog.Open(false, stats)`.
- Win: the final boss spawns when `levelTime > levelBlueprint.levelTime`, and its `OnKilled` calls `LevelPassed` (`LevelManager.cs:81-87, 108-114`), which does the same with `true`.
- `GameOverDialog.Open` (`GameOverDialog.cs:17-26`) sets the status text from `levelPassedLocalization` ("Level Complete!") or `levelLostLocalization` ("Game Over"), plus coins `"+" + CoinsGained`, kills, damage dealt and damage taken (raw `float.ToString()`, see B11). It activates the full-screen background, then animates in (`appearInstantly: 0`, `animationSpeed: 5`, `Game Over Dialog.prefab` L869-870).
- Buttons (`Game Over Dialog.prefab`): 回首頁 [Back to home] top-left (10,-10) 280x80, calls `ReturnToMainMenu`. 再次挑戰 [Try again] bottom-center (0,50) 300x100, calls `Restart`. In the prefab both targets are `{fileID: 0}` and the scene instance overrides them to `LevelManager` (`Level 1.unity` instance at L20585, target `{fileID: 1764401684}`). 付費繼續 [Pay to continue] (L1169) is **inactive**, with `onClick` `Open` on a **null target** (L1292). It is an unfinished monetization/revive stub and its text is not localized.
- The panel 763.2755 x 775.4696 is color `{r: 0.11320752, ...}`. Stats are 4 rows of a 64x64 icon plus a 300x50 text ("+300" placeholders).

### 1.8 How `Time.timeScale` is managed

| Writer | Value | Also sets |
|---|---|---|
| `AbilitySelectionDialog.Open` (`AbilitySelectionDialog.cs:34`) | 0 | `pauseMenu.TimeIsFrozen = true` (L35) |
| `AbilitySelectionDialog.Close` (`AbilitySelectionDialog.cs:76`) | 1, **unconditionally** | `TimeIsFrozen = false` (L77) |
| `PauseMenu.PlayPause` (`PauseMenu.cs:20-21, 27-28`) | 0 / 1, only when `!timeIsFrozen` | |
| `LevelManager.GameOver` / `LevelPassed` (`LevelManager.cs:102, 110`) | 0 | does **not** set `TimeIsFrozen` |
| `LevelManager.Restart` / `ReturnToMainMenu` (`LevelManager.cs:118, 124`) | 1 | then load scene |

Readers: `TouchJoystick` ignores or ends touches when `timeScale == 0` (`TouchJoystick.cs:44, 71`). Dialog and card animations use unscaled time (`DialogBox.cs:52`, `AbilityCard.cs:70, 75`).

Can closing one window resume time while another still needs it?

- **Pause during level-up**: the Play/Pause button is a later sibling than the dialog, so it stays clickable. `TimeIsFrozen` keeps time at 0 in both directions. The pause menu is drawn over the dialog and its background blocks the cards. Correct.
- **Level-up while paused**: the dialog is only opened by coroutines that are frozen at timeScale 0 (chest `WaitForSeconds`, gem flight), and a level-up chain only advances after a card click, which the pause background blocks. Not reachable.
- **Pause during game over**: the Game Over root Image covers the Play/Pause button. Not reachable today. `GameOver` does not set `TimeIsFrozen`, so if that button were reachable, two clicks would set `timeScale = 1` behind the game-over screen.
- Conclusion: **no reachable desync in the shipped wiring was found**. Protection rests on one boolean, sibling order and raycast blockers, not on a pause counter or stack. `AbilitySelectionDialog.Close` always writes `timeScale = 1`. **Gameplay input is not gated by any of these states** (B4).

### 1.9 Dialog base class

`DialogBox` (`DialogBox.cs`): `Open` activates the object and either sets scale 1 (`appearInstantly`) or plays `OpenAnimation`. That animation is `LerpUnclamped(0 to 1, EaseOutBack(t))`, `t += unscaledDeltaTime * animationSpeed` (L46-56). `Close` sets scale 0 and deactivates immediately (L26-32). The `CloseAnimation` coroutine (L58-69) is dead code and uses scaled time. `Return()`/`Continue()` open `previousDialog`/`nextDialog` via `?.` (L34-44); see B14.

---

## 2. Input

### 2.1 Project-level configuration

- `activeInputHandler: 2` (Both). Required, because legacy `UnityEngine.Input` is used in `TouchJoystick.cs:47` (`Input.mousePosition`), `EscapeToQuit.cs:16` (`Input.GetKeyDown(KeyCode.Escape)`) and `Assets/Scripts/Testing/MiscTesting.cs:29-36`. `MiscTesting` is not attached to any scene or prefab. Its debug keys are Space (collect all coins and gems), G (damage visible enemies 500), E (+1000 exp) and A (play an AudioSource; would clash with WASD).
- No Input System settings asset exists (`*.inputsettings` absent), so package defaults apply: events are processed in dynamic Update, which means **actions still fire while `Time.timeScale == 0`**.
- The legacy `ProjectSettings/InputManager.asset` holds Unity's default axes (Horizontal/Vertical with arrows + a/d/s/w, Fire1-3, Jump, Mouse X/Y/ScrollWheel, joystick axes, Submit = return / joystick button 0 / enter / space, Cancel = escape / joystick button 1). Only `StandaloneInputModule` consumes them.

### 2.2 Input actions asset: `Assets/Input/InputActions.inputactions` (asset name `project_mgd_vampire`, wrapper code not generated)

Map **Player**:

| Action | Type | Expected | Bindings (path, groups) |
|---|---|---|---|
| Move | Value | Vector2 (`initialStateCheck: true`) | `<Gamepad>/leftStick` (`;Gamepad`). Composite "WASD" with path `Dpad` (legacy alias of 2DVector), groups empty; parts up = `<Keyboard>/w`, `<Keyboard>/upArrow`; down = `s`, `downArrow`; left = `a`, `leftArrow`; right = `d`, `rightArrow` (`;Keyboard&Mouse`). `<XRController>/{Primary2DAxis}` (XR), `<Joystick>/stick` (Joystick) |
| North Powerup | Button | Button | `<Keyboard>/z`, `<Gamepad>/buttonNorth`, `<Keyboard>/1` (no groups) |
| East Powerup | Button | Button | `<Keyboard>/x`, `<Gamepad>/buttonEast`, `<Keyboard>/2` |
| South Powerup | Button | Button | `<Keyboard>/c`, `<Gamepad>/buttonSouth`, `<Keyboard>/3` |
| West Powerup | Button | Button | `<Keyboard>/v`, `<Gamepad>/buttonWest`, `<Keyboard>/4` |

Map **UI**: the default template (Navigate, Submit, Cancel, Point, Click, ScrollWheel, MiddleClick, RightClick, TrackedDevicePosition, TrackedDeviceOrientation, with standard bindings). **It is unused**: the EventSystems use the legacy StandaloneInputModule, and the PlayerInput UI events have no listeners.

Control schemes: `Keyboard&Mouse` (Keyboard, Mouse), `Gamepad`, `Touch` (Touchscreen), `Joystick`, `XR` (XRController), `OnScreen` (no devices). No Player-map binding uses the Touch or OnScreen groups. Powerup bindings have no group, so they are active under every scheme.

The README says "Use items: Right DPad/ZXCV/1234". The actual gamepad bindings are the **face buttons** (buttonNorth/East/South/West), not a D-pad.

### 2.3 PlayerInput on the player (`Level 1.unity` L2620-2790, on GameObject 角色 [Character])

- `m_Actions` = InputActions.inputactions; `m_NotificationBehavior: 2` (Invoke Unity Events); `m_DefaultActionMap: Player`; `m_DefaultControlScheme` empty; `m_NeverAutoSwitchControlSchemes: 0` (auto-switch on); `m_UIInputModule: {fileID: 0}`; `m_Camera: {fileID: 0}`.
- Events (all action IDs match the asset):
  - Player/Move: `Character.StartWalkAnimation()` (void) **and** `Character.SetMoveDirection(CallbackContext)` (L2644-2671). `SetMoveDirection` stores `ReadValue<Vector2>().normalized` (`Character.cs:280-283`), so there is no analog magnitude.
  - North/East/South/West Powerup: `InventorySlot.UseItem` on four slots (L2722-2785), next table.
- Several persistent calls carry the stale type name `Gamania.Vampire.Character` / `Gamania.Vampire.InventorySlot` (L2647, L2725, L2741, L2757, L2773, and the joystick events L13895, L13910, L13925). The scripts live in namespace `Vampire`. Unity resolves the method on the actual target object, so this is likely harmless, but it shows a namespace rename.

### 2.4 Consumable keys (inventory slots)

| Action | Keyboard | Gamepad | Target slot (scene object) | Collectable type | `inventoryStackSize` |
|---|---|---|---|---|---|
| North Powerup | Z, 1 | buttonNorth | `Button [Top]` (InventorySlot 831548137) | `Assets/Blueprints/CollectableTypes/Bomb.asset` | 2 (`Bomb.asset:15`) |
| East Powerup | X, 2 | buttonEast | `Button [Right]` (813137308) | `Health.asset` | 2 |
| South Powerup | C, 3 | buttonSouth | `Button [Bottom]` (322022559) | `Magnet.asset` | 1 |
| West Powerup | V, 4 | buttonWest | `Button [Left]` (2082455970) | `Red Potion.asset` | 2 |

- On-screen: each `Inventory Button.prefab` `Button.onClick` calls its own `InventorySlot.UseItem` (`Inventory Button.prefab` L281). `Inventory.inventorySlots` order (L251-255) is 831548137, 813137308, 322022559, 2082455970.
- Slot behavior (`InventorySlot.cs`): FIFO `items[0].Use()` (L49-63). The icon alpha is 0.5 when empty and white when it has items. The count badge is hidden when empty. `IsFull` counts items in flight (`items.Count + itemsBeingAdded.Count >= inventoryStackSize`, L65-68).
- Item effects (`OnCollected`): Bomb calls `entityManager.DamageAllVisibileEnemies(bombDamage)` (`Bomb.cs:9-13`). Health calls `playerCharacter.GainHealth(healAmount)` (`Health.cs:9-13`). Magnet calls `CollectAllCoinsAndGems()` (`Magnet.cs:5-9`). Red Potion heals over time (`RedPotion.cs:11-21`).

### 2.5 UI input

Both scenes use `EventSystem` + legacy **StandaloneInputModule** (Main Menu L196-214, Level 1 L489+): Horizontal/Vertical/Submit/Cancel axes, `m_InputActionsPerSecond: 10`, `m_RepeatDelay: 0.5`, `m_DragThreshold: 10`. `m_FirstSelected: {fileID: 0}` in both (Main Menu L227, Level 1 L520), so a gamepad cannot start UI navigation without a pointer. The level-up cards, the pause button and the game-over buttons are effectively pointer/touch only.

### 2.6 Touch joystick (`Assets/Scripts/Character/TouchJoystick.cs`, instance in `Level 1.unity` L13876-13936)

Serialized values: `permanent: 1`, `joystickRadius: 100`, `joystick` = knob (65x65 at (300,250)), `joystickBounds` = ring (200x200 at (300,250)), `m_ControlPath: <Gamepad>/leftStick`.
Events: `onJoystickMoved` calls `Character.Move(Vector2)` (dynamic). `onStartTouch` calls `Character.StartWalkAnimation`. `onEndTouch` calls `Character.StopWalkAnimation`.

Implementation:

- Derives from `OnScreenControl` and implements `IPointerDownHandler`/`IPointerUpHandler` (L13).
- `OnPointerDown` converts `eventData.position` to local and calls `StartTouch(permanent ? joystick.localPosition : touchPosition)` (L57-62). With `permanent`, the ring stays at its fixed spot and the origin is the knob's home position.
- `StartTouch` is ignored if `timeScale == 0` (L71). It records the origin, places knob and ring, sets ring size to `joystickRadius*2`, activates both and fires `onStartTouch` (L69-87).
- `Update` (while touched): if `timeScale > 0` it reads **`Input.mousePosition`** (legacy) and calls `UpdateTouch`; otherwise `EndTouch()` (L40-55).
- `UpdateTouch` (L89-98): `delta = touch - origin`, `moveDirection = delta.normalized`. The knob is clamped to the radius. `onJoystickMoved.Invoke(moveDirection)`. `SendValueToControl` is commented out (L97).
- `EndTouch` (L100-111): recenters the knob, hides it unless permanent, `onJoystickMoved.Invoke(Vector2.zero)` (`SendValueToControl` commented out, L108), fires `onEndTouch`.

Flaws:

1. **Mixed input systems / multi-touch**: `OnPointerDown` uses the EventSystem pointer, but tracking uses legacy `Input.mousePosition` (L47) with no pointer-id tracking. On mobile a second finger (inventory or pause button) can move the simulated mouse position and hijack the direction (likely).
2. **Digital output**: the output is always normalized (L92, L96), with no dead zone or analog magnitude. A 1-pixel drag means full speed. Keyboard and gamepad are also normalized (`Character.cs:282`).
3. **The OnScreenControl base is vestigial**: `SendValueToControl` calls are commented out (L97, L108), so the virtual `<Gamepad>/leftStick` device created by `OnScreenControl` never receives values. Movement bypasses PlayerInput through a UnityEvent.
4. **The left half of the screen is a joystick on every platform**: the Image covers anchors (0,0)-(0.5,1) and the joystick graphic is always visible (permanent). On PC a mouse click there drives movement, and mouse-up calls `Move(Vector2.zero)` (L107). That can cancel held keyboard movement, because `SetMoveDirection` only re-fires when the key state changes. Keyboard and touch overwrite each other's `moveDirection` (no combination).
5. **Pausing mid-drag** ends the touch (L50-53). After resume the player must lift and touch again.
6. `RectTransformUtility.ScreenPointToLocalPointInRectangle(..., null, ...)` (L47, L60) assumes a Screen Space Overlay canvas (true here, but fragile).

---

## 3. Localization

### 3.1 Setup

- Package `com.unity.localization` 1.3.2. Settings: `Assets/Localization/Localization Settings.asset`.
  - Startup selectors (L15-43): `CommandLineLocaleSelector` (`-language=`), `SystemLocaleSelector`, `SpecificLocaleSelector` (`en`). There is **no PlayerPrefLocaleSelector**, so the dropdown choice is lost on restart.
  - `m_ProjectLocaleIdentifier: en` (L27-28), `m_InitializeSynchronously: 0` (L29).
  - String and asset databases: `m_UseFallback: 0` (L51, L57). `m_MissingTranslationState: 1` with message `No translation found for '{key}' in {table.TableCollectionName}` (L58-59).
- Locales (`Assets/Localization/Locales/`):

| Asset | `m_Code` | `m_LocaleName` | Sort order | Metadata |
|---|---|---|---|---|
| `English.asset` | `en` | English | 10000 | - |
| `简体中文.asset` | `zh` | 简体中文 | 10000 | - |
| `繁體中文.asset` | `zh-Hant` | 繁體中文 | 10000 | `FallbackLocale` set to 简体中文 (L28-30). Inactive, because `m_UseFallback: 0` |

- Table collections (`Assets/Localization/Tables/<name>/`, each with `* Shared Data.asset` plus `_en`, `_zh`, `_zh-Hant`): **Ability Text** (45 keys), **Character Text** (7), **Fonts** (asset table, 1 key), **Game Text** (6), **UI Text** (5), **Upgradeable Values** (17).
- Addressables groups were generated per locale and table type (`Assets/AddressableAssetsData/AssetGroups/Localization-*`). Both old (`...-English`, `...-简体中文`, `...-繁體中文`) and new (`...-English (en)`, `...-Chinese (Simplified) (zh)`, `...-Chinese (Traditional) (zh-Hant)`) string-table groups exist, suggesting the locales were renamed. `m_BuildAddressablesWithPlayerBuild: 0` (`AddressableAssetSettings.asset:41`) means "use the editor preference". If that preference is off, Addressables (the localization tables) must be built manually before a player build.

Runtime components and lookups:

- `LocalizeStringEvent` (package) on TMP texts: tables referenced by GUID (`GUID:<shared-data guid>`), entries by `m_KeyId` (with `m_Key` empty), `m_UpdateString` calling `TMP_Text.set_text`. The Ability Card's selection-button text has a LocalizeStringEvent with an **empty** `m_UpdateString` (`Ability Card.prefab` L668-691), so it is a no-op and the code sets that text.
- `LocalizeFontEvent` (`Assets/Scripts/Localization/LocalizeFontEvent.cs:13-31`) is a custom `LocalizedAssetEvent<TMP_FontAsset, LocalizedTmpFont, ...>` that assigns the localized font to explicit `_tmpUITexts`/`_tmpTexts` lists. Instances: Main Menu L341-369 (5 texts), Level 1 L1384 (2 texts), `Game Over Dialog.prefab` L2293-2319 (3), `Ability Card.prefab` L932-958 (3), `Character Card.prefab` L40-73 (10; **not** the Name text).
- `LocaleDropdown` (`LocaleDropdown.cs:14-38`): awaits `LocalizationSettings.InitializationOperation`, fills the TMP_Dropdown with `locale.name`, selects the current locale, and on change sets `SelectedLocale`. Prefab placeholder options are "Option A/B/C" (`Locale Dropdown.prefab` L1195-1201).
- Code lookups, all **synchronous**:
  - `Ability.Name` / `Description`: `localizedName/localizedDescription.GetLocalizedString()` (`Ability.cs:13-14, 27-35`).
  - `UpgradeableValues`: `LocalizationSettings.StringDatabase.GetLocalizedString("Upgradeable Values", "<key>")` (`UpgradeableValues.cs:61-167`).
  - `GameOverDialog.cs:19`, `CharacterCard.cs:128, 132`, `AbilityCard.cs:45`.
  - Synchronous loading is fine on desktop and mobile but is not supported on WebGL.
- Locale-change refresh: `AbilityCard` subscribes to `LocalizationSettings.SelectedLocaleChanged` (`AbilityCard.cs:23-36`). `CharacterCard` subscribes only to `buyLocalization.StringChanged` and re-reads both strings (`CharacterCard.cs:32-40, 117-134`). `GameOverDialog` text is set once at Open.

### 3.2 Every key with English and Chinese text

#### Table collection: `Ability Text` (45 keys)

Shared data: `Assets/Localization/Tables/Ability Text/Ability Text Shared Data.asset`; tables `Ability Text_en.asset`, `Ability Text_zh.asset`, `Ability Text_zh-Hant.asset`.

| # | Key | Key Id | en | zh | zh-Hant |
|---|---|---|---|---|---|
| 1 | `Boomerang` | 21259870208 | Boomerang | 飞去来器 | 飛去來器 |
| 2 | `Boomerang Description` | 193561878528 | Boomerang attack | 回飞镖攻击方式 | 回飛鏢攻擊方式 |
| 3 | `Lightsword` | 702691663872 | Lightsword | 光剑 | 光劍 |
| 4 | `Lightsword Description` | 847437094912 | Boomerang attack | 回飞镖攻击方式 | 回飛鏢攻擊方式 |
| 5 | `Machete` | 1050382688256 | Machete | 开山刀 | 開山刀 |
| 6 | `Machete Description` | 1150563639296 | Boomerang attack | 回飞镖攻击方式 | 回飛鏢攻擊方式 |
| 7 | `Lifesteal` | 1425428963328 | Lifesteal | 变异血清 | 變異血清 |
| 8 | `Lifesteal Description` | 1544433950720 | Chance to gain health on dealing damage | 获得吸血能力 | 獲得吸血能力 |
| 9 | `Recovery` | 2330958225408 | Recovery | 强化剂 | 強化劑 |
| 10 | `Recovery Description` | 2346053525504 | Recover health over time | 获得回血能力 | 獲得回血能力 |
| 11 | `Bat` | 3436413181952 | Bat | 木棍 | 木棍 |
| 12 | `Bat Description` | 3524413874176 | Close-range knockback attack | 近距离击退攻击 | 近距離擊退攻擊 |
| 13 | `Dagger` | 4023905148928 | Dagger | 小刀 | 小刀 |
| 14 | `Dagger Description` | 4033036148736 | Close-range bleed attack | 近距离流血攻击 | 近距離流血攻擊 |
| 15 | `Sword` | 4334879236096 | Sword | 左右剑 | 左右劍 |
| 16 | `Sword Description` | 4351253798912 | Only attacks to the left and right | 只向左右攻击 | 只向左右攻擊 |
| 17 | `Bazooka` | 4967288004608 | Bazooka | 火箭筒 | 火箭筒 |
| 18 | `Bazooka Description` | 4999026302976 | Long-range AOE attack | 远距离范围攻击 | 遠距離範圍攻擊 |
| 19 | `Machine Gun` | 5393987133440 | AK-47 | 机关枪 | 機關槍 |
| 20 | `Machine Gun Description` | 5398001082368 | Fast-firing low-damage attack | 远距离高攻速单体低伤害 | 遠距離高攻速單體低傷害 |
| 21 | `Shuriken` | 6587841241088 | Shuriken | 手里剑 | 手裏劍 |
| 22 | `Shuriken Description` | 6604362604544 | Thrown in quick succession | 远距离连锁追击 | 遠距離連鎖追擊 |
| 23 | `Axe` | 7050871431168 | Axe | 斧头 | 斧頭 |
| 24 | `Axe Description` | 7053991993344 | Orbits the player | 围绕角色攻击 | 圍繞角色攻擊 |
| 25 | `Grenade` | 7868966232064 | Grenade | 手榴弹 | 手榴彈 |
| 26 | `Grenade Description` | 7889975500800 | Explodes in all directions | 抛出去一个点后回往四处扩散 | 拋出去一個點後會往四處擴散 |
| 27 | `Molotov` | 7910674391040 | Molotov | 燃烧弹 | 燃烧弹 |
| 28 | `Molotov Description` | 7923844505600 | Creates pools of fire on the ground | 在地面上产生火焰 | 在地面上產生火焰 |
| 29 | `AOE Upgrade` | 11456790650880 | AOE+ | 影响范围强化 | 影響範圍強化 |
| 30 | `AOE Upgrade Description` | 11462826254336 | Increased AOE | 影响范围扩大 | 影響範圍擴大 |
| 31 | `Armor Upgrade` | 17051954438144 | Armor+ | 钢板 | 鋼板 |
| 32 | `Armor Upgrade Description` | 17059760037888 | Flat damage reduction | 增加防击 | 增加防禦 |
| 33 | `Cooldown Upgrade` | 27185514536960 | Cooldown+ | 攻击冷却时间强化 | 攻擊冷卻時間強化 |
| 34 | `Cooldown Upgrade Description` | 27191411728384 | Decreased attack cooldown | 减少攻击冷却时间 | 減少攻擊冷卻時間 |
| 35 | `Attack Damage Upgrade` | 28001675763712 | Damage+ | 攻击力强化 | 攻擊力強化 |
| 36 | `Attack Damage Upgrade Description` | 28005144453120 | Increased attack damage | 增加攻击力 | 增加攻擊力 |
| 37 | `Speed Upgrade` | 28807695163392 | Speed+ | 溜冰鞋 | 溜冰鞋 |
| 38 | `Speed Upgrade Description` | 28814192140288 | Increased movement speed | 增加跑速 | 增加跑速 |
| 39 | `Knockback Upgrade` | 29846494240768 | Knockback+ | 击退强化 | 擊退強化 |
| 40 | `Knockback Upgrade Description` | 29946226401280 | Increased knockback | 增加击退力 | 增加擊退力 |
| 41 | `Projectile Count Upgrade` | 30472754159616 | Projectiles+ | 子弹数量强化 | 子彈數量強化 |
| 42 | `Projectile Count Upgrade Description` | 30477896376320 | Increased projectile count | 增加子弹数量 | 增加子彈數量 |
| 43 | `Projectile Speed Upgrade` | 30488721874944 | Projectile Speed+ | 子弹速度强化 | 子彈速度強化 |
| 44 | `Projectile Speed Upgrade Description` | 30492345753600 | Increased projectile speed | 增加子弹速度 | 增加子彈速度 |
| 45 | `Upgrade` | 64544616472576 | Upgrade | 强化 | 強化 |

#### Table collection: `Character Text` (7 keys)

| # | Key | Key Id | en | zh | zh-Hant |
|---|---|---|---|---|---|
| 1 | `Health` | 54847856640 | Health | 血量 | 血量 |
| 2 | `Movement Speed` | 68219297792 | Speed | 移动速度 | 移動速度 |
| 3 | `Armor` | 123168874496 | Armor | 装甲减伤 | 裝甲減傷 |
| 4 | `Starting Abilities` | 142525587456 | Starting Abilities | 初始能力 | 初始能力 |
| 5 | `Luck` | 8946122219520 | Luck | 运气 | 運氣 |
| 6 | `Buy` | 279166384594944 | Buy | 购买 | 購買 |
| 7 | `Select` | 286365571866624 | Select | 选择 | 選擇 |

There are **no character name or description keys**: names come from the hard-coded `CharacterBlueprint.name` strings `Blue` / `Test` / `Test`.

#### Table collection: `Fonts` (asset table, 1 key)

| # | Key | Key Id | en | zh | zh-Hant |
|---|---|---|---|---|---|
| 1 | `Main Font` | 28344049664 | GUID 8f586378b4e144a9851e7b34d9b748ee = `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset` | GUID 0e5f8d21122b64a7a8459a1c61b9b9d8 = `Assets/Fonts/NotoSansMonoCJKtc-Regular SDF.asset` | same as zh |

#### Table collection: `Game Text` (6 keys)

| # | Key | Key Id | en | zh | zh-Hant |
|---|---|---|---|---|---|
| 1 | `Ability Selection` | 14012112896 | Ability Selection | 技能选择 | 技能選擇 |
| 2 | `Main Menu` | 1708468985856 | Main Menu | 回首页 | 回首頁 |
| 3 | `Select` | 47161919135744 | Select | 选择 | 選擇 |
| 4 | `Level Passed` | 344185872834560 | Level Complete! | 通关 | 通關 |
| 5 | `Level Lost` | 344416857350144 | Game Over | 失败 | 失敗 |
| 6 | `Try Again` | 345211782815744 | Try Again | 再次挑战 | 再次挑戰 |

#### Table collection: `UI Text` (5 keys)

| # | Key | Key Id | en | zh | zh-Hant |
|---|---|---|---|---|---|
| 1 | `TitleName` | 123949015040 | Vampire Survivors Clone | 吸血鬼幸存者克隆版 | 吸血鬼倖存者克隆版 |
| 2 | `Start` | 1437881851904 | Start | 开始 | 開始 |
| 3 | `Shop` | 5889980358656 | Shop | 商城 | 商城 |
| 4 | `Upgrades` | 6373831073792 | Upgrades | 强化 | 強化 |
| 5 | `Character Selection` | 334637481058304 | Character Selection | 角色选择 | 角色選擇 |

#### Table collection: `Upgradeable Values` (17 keys; all 17 are used by `UpgradeableValues.cs`)

| # | Key | Key Id | en | zh | zh-Hant |
|---|---|---|---|---|---|
| 1 | `Damage` | 10056884224 | Damage | 攻击力 | 攻擊力 |
| 2 | `Damage Rate` | 216085291008 | Attack Rate | 攻击率 | 攻擊率 |
| 3 | `Weapon Cooldown` | 737600856064 | Weapon Cooldown | 武器冷却时间 | 武器冷卻時間 |
| 4 | `Recovery Cooldown` | 6876853952512 | Recovery Cooldown | 恢复冷却时间 | 恢復冷卻時間 |
| 5 | `Duration` | 8603938316288 | Duration | 持续时间 | 持續時間 |
| 6 | `AOE` | 8811413757952 | AOE | 影响范围 | 影響範圍 |
| 7 | `Knockback` | 9000874663936 | Knockback | 击退 | 擊退 |
| 8 | `Projectile Speed` | 9221390196736 | Profectile Speed | 子弹速度 | 子彈速度 |
| 9 | `Recovery Chance` | 9380824080384 | Recovery Chance | 恢复率 | 恢復率 |
| 10 | `Bleed Damage` | 9701361180672 | Bleed Damage | 流血攻击力 | 流血攻擊力 |
| 11 | `Bleed Rate` | 10005917982720 | Bleed Rate | 流血率 | 流血率 |
| 12 | `Bleed Duration` | 10209987649536 | Bleed Duration | 流血持续时间 | 流血持續時間 |
| 13 | `Movement Speed` | 10576473350144 | Movement Speed | 移动速度 | 移動速度 |
| 14 | `Rotation Speed` | 10662871818240 | Rotation Speed | 转速 | 轉速 |
| 15 | `Armor` | 10870678609920 | Armor | 防御 | 防禦 |
| 16 | `Recovery` | 11519172534272 | Recovery | 恢复 | 恢復 |
| 17 | `Projectile Count` | 11626425081856 | Projectile Count | 子弹数量 | 子彈數量 |

Upgrade description lines are built in code as `UpgradeName + ": " + "+" + (upgrade*100) + "%\n"` for float upgrades, or `UpgradeName + ": +" + int + "\n"` for int upgrades (`DescriptionUtils.cs:7-17`). The colon, sign and percent formatting are hard-coded.

### 3.3 Ability prefab to key mapping (all 45 Ability Text keys are used)

| Ability prefab (`Assets/Prefabs/Abilities/...`) | Name key, shown text (en) | Description key, shown text (en) |
|---|---|---|
| Boomerang Abilities/Boomerang Ability | Boomerang, "Boomerang" | Boomerang Description, "Boomerang attack" |
| Boomerang Abilities/Lightsaber Ability | Lightsword, "Lightsword" | Lightsword Description, "Boomerang attack" (copy-paste) |
| Boomerang Abilities/Machete Ability | Machete, "Machete" | Machete Description, "Boomerang attack" (copy-paste) |
| Healing Abilities/Lifesteal Ability | Lifesteal | "Chance to gain health on dealing damage" |
| Healing Abilities/Recovery Ability | Recovery | "Recover health over time" |
| Melee Abilities/Bat Ability | Bat | "Close-range knockback attack" |
| Melee Abilities/Dagger Ability | Dagger | "Close-range bleed attack" |
| Melee Abilities/Fixed Direction Stab Ability | Sword | "Only attacks to the left and right" |
| Projectile Abilities/Bazooka Gun Ability | Bazooka | "Long-range AOE attack" |
| Projectile Abilities/Machine Gun Ability | Machine Gun, "AK-47" | "Fast-firing low-damage attack" |
| Projectile Abilities/Shuriken Ability | Shuriken | "Thrown in quick succession" |
| Proximity Abilities/Book Ability | **Axe**, "Axe" (key/prefab mismatch; orbiting book) | Axe Description, "Orbits the player" |
| Throwable Abilities/Grenade Ability | Grenade | "Explodes in all directions" |
| Throwable Abilities/Molotov Ability | Molotov | "Creates pools of fire on the ground" |
| Upgrade Abilities/AOE Upgrade Ability | AOE Upgrade, "AOE+" | "Increased AOE". Its image is a built-in UI sprite (fileID 10913), a placeholder |
| Upgrade Abilities/Armor Upgrade Ability | Armor Upgrade, "Armor+" | "Flat damage reduction" |
| Upgrade Abilities/Cooldown Upgrade Ability | Cooldown Upgrade, "Cooldown+" | "Decreased attack cooldown" |
| Upgrade Abilities/Damage Upgrade Ability | Attack Damage Upgrade, "Damage+" | "Increased attack damage" |
| Upgrade Abilities/Ice Skate Ability | Speed Upgrade, "Speed+" | "Increased movement speed" |
| Upgrade Abilities/Knockback Upgrade Ability | Knockback Upgrade, "Knockback+" | "Increased knockback" |
| Upgrade Abilities/Projectile Count Upgrade Ability | Projectile Count Upgrade, "Projectiles+" | "Increased projectile count" |
| Upgrade Abilities/Projectile Speed Upgrade Ability | Projectile Speed Upgrade, "Projectile Speed+" | "Increased projectile speed" |
| (`Ability Card.prefab` `upgradeLocalization`) | Upgrade, "Upgrade" | - |

Owned abilities show the concatenated upgrade lines instead of the description (`Ability.cs:29-36, 84-88`).

### 3.4 Where UI keys are used

| Table / key | Used by |
|---|---|
| UI Text / TitleName, Start, Shop, Upgrades, Character Selection | Main Menu: Title (L2761-2765), Start Text (L606-610), Shop Text (L2443-2447), Upgrade Text (L1291-1295), dialog Title (L2070-2074) |
| Game Text / Ability Selection | Level 1 Ability Selection header (L14151-14153) |
| Game Text / Main Menu | Level 1 pause button text (L1971-1973); `Game Over Dialog.prefab` 回首頁 text (L496-498) |
| Game Text / Select | `Ability Card.prefab` `selectLocalization` (L798-802); no-op LocalizeStringEvent (L684) |
| Game Text / Level Passed, Level Lost | `Game Over Dialog.prefab` `GameOverDialog.levelPassedLocalization` (L879-883), `levelLostLocalization` (L888-892) |
| Game Text / Try Again | `Game Over Dialog.prefab` 再次挑戰 text (L749-751) |
| Character Text / Health, Armor, Movement Speed, Luck, Starting Abilities | `Character Card.prefab` labels (L2352, L1588, L428, L1411, L732) |
| Character Text / Buy, Select | `Character Card.prefab` `buyLocalization` (L251-255), `selectLocalization` (L260-264) |
| Ability Text / * | ability prefabs (3.3) and `AbilityCard.upgradeLocalization` |
| Upgradeable Values / * | code (`UpgradeableValues.cs`) |
| Fonts / Main Font | every `LocalizeFontEvent` |

### 3.5 Hard-coded strings, "Test" labels and placeholders

Hard-coded "Test" labels:

- Character names `name: Test` in `Test Character Blueprint 1.asset:15` and `Test Character Blueprint 2.asset:15`. These **are displayed** on the character cards (`CharacterCard.cs:50`). The main character's name is `name: Blue` (`Main Character Blueprint.asset:15`).
- `Ability Card.prefab:204` default description `'hello this is a test`, overwritten at runtime by `AbilityCard.SetText`.
- Unused: `Assets/Blueprints/Levels/Test Level.asset` (no references), `Assets/Textures/Flow Maps/FlowMapTest.png` (no references), `Assets/Scripts/Testing/MiscTesting.cs` (not attached).

Hard-coded UI strings in code (not localized): `"LV " + level` (`Character.cs:176`); `" (" + level + " -> " + (level+1) + ")"` (`AbilityCard.cs:45`); `"%"` (`CharacterCard.cs:53`); `"{0} (${1})"` (`CharacterCard.cs:132`); `": "`, `"+"`, `"%\n"` (`DescriptionUtils.cs:9-16`); `"+" + coins` (`GameOverDialog.cs:20`); `mm\:ss` (`GameTimer.cs:19`); damage numbers `ToString("N0")` (culture-dependent grouping, `DamageText.cs:25`).

Placeholder texts serialized in scenes/prefabs (decoded). Most are overwritten at runtime:

| Location | Default text | Meaning / fate |
|---|---|---|
| Main Menu Title | 吸血鬼倖存者克隆版 | Vampire Survivors Clone; replaced by TitleName |
| Main Menu buttons | 開始 / 商城 / 強化 | Start / Shop / Upgrades; replaced |
| Main Menu dialog title | 角色選擇\n | Character Selection; replaced |
| Main Menu Coins | 9999 | replaced by `CoinDisplay.Start` |
| Level 1 HUD | `LV 43`, `10:10`, `0`, `0` | replaced at runtime |
| Level 1 header / pause button | 技能選擇 / Main Menu | Ability Selection / Main Menu; replaced |
| Game Over | Game Over, Main Menu, 再次挑戰, `+300` x4 | replaced |
| Game Over pay button | 付費繼續 | "Pay to continue"; **not localized** (button inactive; glyphs 付/費/繼 are missing from the static CJK font) |
| Ability Card | `Garlic`, `'hello this is a test`, 選擇, `12` (level text, inactive) | replaced (level text unused) |
| Character Card | `Name`, 血量, `12341`, 裝甲減傷, `23`, 移動速度, `23`, 運氣, `123`, 初始能力, `購買 ($999)` | replaced |
| Locale Dropdown | `Option A/B/C`, `English` | replaced after localization init |
| Dialog Box | 回 (back), `X` | Main Menu instance overrides 回 to `<` and hides the back button |
| Mode Tile (unused) | 闖關模式\n, 選擇 | Stage mode, Select |
| Inventory Button / Damage Text | `9` / `92` | replaced |

Chinese GameObject names (for orientation): 首頁 Home page, 按鈕 Buttons, 背景 Background, 前景 Foreground, 畫面 Frame, 角色選擇頁 Character selection page, 經驗條 Exp bar, 血量條 Health bar, Level文本 Level text, 怪物已擊殺數量 Monsters killed count, 金幣量 Coin amount, 角色 Character, 怪物管理 Monster manager, 物件池 Object pools, 怪物池 Monster pool, 經驗球池 Exp-gem pool, 金幣池 Coin pool, 寶箱池 Chest pool, 文本池 Text pool, 回首頁 Back to home, 再次挑戰 Try again, 付費繼續 Pay to continue.

### 3.6 Translation and content defects

- English typo: `Profectile Speed` (Upgradeable Values/Projectile Speed).
- Copy-paste descriptions: Lightsword and Machete descriptions are "Boomerang attack".
- zh-Hant `Molotov` = 燃烧弹 (Simplified characters; expected 燃燒彈).
- zh `Grenade Description` 抛出去一个点后**回**往四处扩散 (typo for 会); zh-Hant has 會.
- zh `Armor Upgrade Description` 增加防击 (odd; zh-Hant 增加防禦).
- Key/content mismatches: `Axe` used for the Book ability; `Sword` for "Fixed Direction Stab"; `Speed Upgrade` for Ice Skate.
- Real-world/brand-like names: `AK-47`, title "Vampire Survivors Clone". The new game should not reuse them.
- Character Text `Movement Speed` English text is just "Speed".

### 3.7 Fonts and CJK coverage

- `Assets/Fonts/NotoSansMonoCJKtc-Regular SDF.asset` (33,727,692 bytes): `m_AtlasPopulationMode: 0` (**Static**, L174), atlas 4096x4096 (L8238-8239), padding 5, point size 272, `m_SourceFontFile: {fileID: 0}` (source not linked at runtime), `m_FallbackFontAssetTable: []`, 311 character entries.
- Source font: `NotoSansMonoCJKtc-Regular.otf` (16,392,304 bytes).
- Character set: `Assets/Fonts/CharacterSet.txt` (657 chars, 311 unique), generated by `CharacterSetGenerator`. The default character set also contains the locale names 简体中文繁體中文 (`Character Set Generation.unity` L250).
- Coverage check: **every character in every string table exists in the font**. Missing: `$` (used by the Buy button format `"{0} (${1})"` in zh locales; TMP's default-font fallback to LiberationSans likely draws it), and 付費繼 / 闖模 (only in inactive or unused placeholder texts).
- TMP Settings: default font LiberationSans SDF, no global fallbacks (`Assets/TextMesh Pro/Resources/TMP Settings.asset:24, 32`).
- Any new string requires regenerating the static atlas (open the Character Set Generation scene, Play, regenerate the SDF).

---

## 4. Rendering

### 4.1 Pipeline and global settings

- Built-in pipeline, Forward path, Gamma color space (see section 0). Sprites use the built-in `Sprites-Default` material (`m_SpritesDefaultMaterial: {fileID: 10754}`, `GraphicsSettings.asset:41`). Sprite packing is disabled (`m_SpritePackerMode: 0`, `EditorSettings.asset:12`). There is no Pixel Perfect Camera.
- **Sorting layers** (`ProjectSettings/TagManager.asset:40-49`): `Background` (uniqueID 1017377967), `Default` (0), `Foreground` (779922199).
- **Layers** (`TagManager.asset:7-39`): 0 Default, 1 TransparentFX, 2 Ignore Raycast, 4 Water, 5 UI, **6 Monster Full, 7 Monster Legs, 8 Player Full, 9 Player Legs, 10 Chest**.
- **Physics2D** (`ProjectSettings/Physics2DSettings.asset`): gravity (0,-9.81) (L7). `m_LayerCollisionMatrix` is all `f`, so **every layer collides with every layer** (L56). Layer filtering is done in code with LayerMask bit tests (for example `Book.cs:26`, `GarlicAbility.cs:76`, `BoomerangMonster.cs:54`, `BossMonster.cs:94`). `m_QueriesHitTriggers: 1`, `m_AutoSyncTransforms: 0`, velocity/position iterations 8/3.
- Time (`TimeManager.asset`): Fixed Timestep 0.02, Maximum Allowed Timestep 0.33333334.
- Quality (`QualitySettings.asset`): `m_CurrentQuality: 5` (Ultra). Per-platform defaults: Android 2 (Medium), iPhone 2 (Medium), Standalone 5, WebGL 3 (L219-232). Unity default level contents (vSync 0/0/1/1/1/1; AA 0/0/0/0/2/2). `Application.targetFrameRate` is never set (grep), so mobile defaults to 30 fps.

### 4.2 Camera

- Level 1 `Character Camera` (`Level 1.unity` L1054) is a **child of the player** at local (0,0,-10): a hard lock with no smoothing, bounds or shake. Orthographic, serialized size 3.5, near 0.3, far 1000, clear flags 1 (Skybox), bg `{r: 0.2325116, g: 0.2338095, b: 0.23584908}`, depth -1 (L1073).
- `CharacterCamera` (`CharacterCamera.cs:9-16`) sets `orthographicSize = width / aspect` once in Awake, with `width: 5` in the scene (L1151; code default 6.0). The visible **horizontal extent is always 2 x 5 = 10 world units** (480 art pixels at PPU 48). The vertical extent depends on aspect (16:9 gives 5.625 units). It is not recomputed if the aspect changes.
- Main Menu camera: orthographic size 5, solid color (Unity default blue); the UI is an Overlay canvas.

### 4.3 Infinite background

Component: `Infinite Background` GameObject (`Level 1.unity` L19463).

- It is a **child of the player**: local position (0,0,25), local scale (20,20,1), replaced in Awake by the screen size in world units.
- MeshFilter is the built-in Quad (fileID 10210). MeshRenderer uses `Assets/Materials/Infinite Background.mat`.
- `SortingGroup` with `m_SortingLayerID: 1017377967` (Background) and `m_SortingOrder: -10`. The shader is Opaque (geometry queue), so it renders before all sprites anyway.

`InfiniteBackground.cs`:

- Awake (L17-25) scales the quad to `Camera.main` viewport size (z scale 1) and assigns the shared material.
- `Init(texture, player)` (L27-35) sets `mainTexture` (from `LevelBlueprint.backgroundTexture` = `Assets/Textures/Backgrounds/DirtTile.png` in `Level 1.asset`) and resets `_Shockwave`, `_ResetOffset`, `_Resetting`.
- Update (L50-59): when the player is more than `resetDistance = 15` units from the last reset point, it starts `ResetBackground(toReset)`. Over `resetDuration = 5` s it cross-fades from the old UV offset to `_ResetOffset + toReset` via `_TempResetOffset` / `_ResetBlend`, then commits (L61-78). Purpose: keep UVs near zero far from the origin.
- `Shockwave(distance)` (L37-48) animates `_Shockwave` radius at 16 units/s (scaled time) around `_PlayerPosition`. It is used by bombs/explosions; callers are outside this report's scope.

Shader `Assets/Shaders/InfiniteTile.shader` ("Custom/InfiniteTile"; based on Inigo Quilez's MIT "texture repetition" technique, L1-19):

- Vertex: `worldPosition = (unity_ObjectToWorld * vertex).xy`, stored as **`half2`** (L60, L82).
- Fragment: `uv = (worldPosition + _ResetOffset) / _Scale` (L92), so the texture is world-anchored while the quad follows the player.
- Shockwave: for pixels with `|d - _Shockwave| < _ShockwaveWidth`, `uv -= normalize(i.worldPosition) * (width - |radius - d|) * _ShockwaveIntensity` (L93-101).
- Anti-tiling (`_AvoidRepitition`, L105-146): `k = noise(0.005*uv)`; `l = 8k`; two of 8 pseudo-random offsets `sin((3,7)*index)`; two `tex2D` with explicit derivatives; blend with `smoothstep(0.2, 0.8, f - 0.1*sum(cola-colb))`. While `_Resetting`, a second mapping with `_TempResetOffset` is computed and blended by `_ResetBlend`.
- Output `col * _Tint`.

Material values (`Assets/Materials/Infinite Background.mat`): `_MainTex` DirtTile.png, `_NoiseTex` `Assets/Textures/Noise/WhiteNoise256.png`, `_Scale` 4.5, `_AvoidRepitition` 1, `_ShockwaveWidth` 0.2, `_ShockwaveIntensity` 1, `_Shockwave` 0, `_Tint` white. Leftovers saved from play mode: `_TempResetOffset {r: -13.014173, g: 7.4808283}`, `_ResetBlend 1.0002403`. Stale properties: `_Ripple 2.76`, `_RippleWidth 0.4`, `_RippleIntensity 0.1`.

Issues: see B15 (overlapping resets, shockwave direction uses the world origin, asset mutation, half precision) and B16 (Awake order).

### 4.4 Sorting and z-positioning

- Global sort is Custom Axis (0,0,1): transparent renderers in the same sorting layer and order are sorted by z.
- `ZPositioner` (`ZPositioner.cs:19-24`) sets `z = 0.01 * (y - player.y)` every LateUpdate. Lower-on-screen objects get smaller z, are closer to the camera, and draw in front. The player is always at z = 0, which keeps z tiny around the view.
- It is added at runtime with `AddComponent` by Character (`Character.cs:71`), Monster (`Monster.cs:45`), Collectable (`Collectable.cs:28`), Chest (`Chest.cs:21`), Projectile (`Projectile.cs:32`), Throwable (`Throwable.cs:34`) and Boomerang (`Boomerang.cs:34`).
- Throwables use `ManuallySetZByY(groundY)` during their arc and `AutomaticallySetZ()` on landing (`Throwable.cs:93, 107`).
- Fixed exceptions via sortingOrder: player shadow `Circle` order -1, `Weapon` order 1, damage text order 5 (`Damage Text.prefab` L82), bomb `Flash` on the Foreground layer.

### 4.5 Sprite animation

- `SpriteAnimator` (`SpriteAnimator.cs`) is custom, with no Animator or AnimationClips. `Init(Sprite[] seq, float frameTime, bool useGlobalTime = true)`. Each Update, frame = `floor(t / frameTime) % length`, with `t = Time.time` (global, all instances in sync) or accumulated `Time.deltaTime` (local). Animations freeze at timeScale 0. Dead code: `AnimationSequence` struct, `animationsByName`, and duplicate `StartAnimation`/`StartAnimating` methods (L6-9, 17, 43-65).
- The player calls `Init(walkSpriteSequence, walkFrameTime, false)` (local time, `Character.cs:95`); all three blueprints use `walkFrameTime: 0.1`.
- `StartWalkAnimation` is called by the touch joystick start and on every PlayerInput Move callback. `FixedUpdate` calls `StopWalkAnimation()`, i.e. `StopAnimating(true)` (reset to frame 0), whenever `moveDirection == 0` (`Character.cs:115-123, 267-278`).
- There is **no separate idle animation**: idle is `walkSpriteSequence[0]`.
- Facing: `spriteRenderer.flipX = lookDirection.x < 0` (`Character.cs:112`). Left and right only, no up/down views.

### 4.6 Player character visual construction (relevant to the head/body redesign request)

Art:

- `Assets/Sprites/Characters/MainCharacter{Blue,Gray,Purple,White}.png` are each 96x24 PNG sheets of **4 frames of 24x24 px**. Import: Multiple, PPU **48** (one frame = 0.5 world units), pivot **bottom-center** (`alignment: 7`, `pivot {x: 0.5, y: 0}`), Point filter, mipmaps on, Normal compression (`MainCharacterBlue.png.meta:45-56, 144-222`).
- Each frame is **one merged silhouette: head and body form a single rounded "bean" shape** (no neck, no separate head sprite). It has a ninja-style headband with ties trailing behind, two large white eyes with dark pupils, a small mouth, stubby arms, two short legs, a 1-px near-black outline and flat color with a darker shade on the lower half and sides. The walk cycle is a 1-px vertical bob/stretch plus alternating legs.
- Variants are **palette swaps**: Blue body with red band (main), Gray with yellow band, Purple with cyan band, White unused.
- Walk sequence order in blueprints: Blue `_1,_2,_3,_0`; Gray/Purple `_3,_0,_1,_2` (by sprite internal IDs).

Rig in `Level 1.unity` (root 角色 on layer 9 Player Legs, with Rigidbody2D, two CircleCollider2D, Character, PlayerInput):

| Child | Settings |
|---|---|
| Character Sprite | SpriteRenderer (Sprites-Default), **local scale 1.25** (24 px gives 0.625 world units tall), sort point Pivot, placeholder sprite MainCharacterPurple frame 0; SpriteAnimator |
| Circle (shadow) | sprite color `{r: 0, g: 0, b: 0, a: 0.2901961}`, scale (0.5, 0.2), order -1 |
| Weapon | `Sword.png`, color alpha 0 (hidden), scale 2, order 1 |
| Center Transform / Attack Position | y 0.32 / y 0.351 |
| Full Hitbox | layer 8 Player Full, BoxCollider2D trigger, size (0.5, 0.7) at y 0.329 |
| Look Direction Indicator | inactive, scale 0.075; `lookIndicatorRadius: 0.5` |
| Flash | full-screen white sprite on Foreground, scale 100, SpriteRenderer disabled; used by `EntityManager.Flash()`, a 0.25 s fade in unscaled time (`EntityManager.cs:157-167`) |
| Run Particles, Death Particles, Level Up Particles | Level Up Particles is inactive and toggled by the ability dialog |

Feedback materials:

- Hit: `Assets/Materials/Red Sprite.mat` (shader "Sprites/Default" from `WhiteSprite.shader`; outputs `vertexColor * texture alpha`, i.e. a solid silhouette) with `_Color {r: 0.8470589, g: 0.21960786, b: 0.21960786}` for 0.15 s scaled (`Character.cs:211-216`).
- Death: `Assets/Materials/Player Death.mat` (VerticalWipe: silhouette, `uv.y < 1 - _Wipe`) with `_Color {r: 0.84705883, g: 0.21960784, b: 0.21960784}`, `_Wipe` 0 to 1 over 1 s (`Character.cs:218-242`).

Implications for a new character with distinct head and body:

- The reference code assumes **one SpriteRenderer per character**: `SpriteAnimator` swaps a single sprite, hit/death materials are set on that one renderer, `flipX` is on that renderer, and the card preview uses `walkSpriteSequence[0]` (`CharacterCard.cs:48, 72-79`).
- Head/body proportions must therefore be drawn into each frame, or a multi-renderer rig must apply flip, materials and sortingOrder offsets to every part. Sorting is per root z, so child parts need sortingOrder offsets.
- The VerticalWipe and the hit shader ignore texture RGB, so any palette detail disappears during those effects.

### 4.7 Other shaders and materials

| Shader (file:line of name) | Purpose | Notes |
|---|---|---|
| `Custom/InfiniteTile` (`InfiniteTile.shader:21`) | world-space anti-tiling background + shockwave + reset blend | 4.3 |
| `Custom/Dissolve` (`Dissolve.shader:3`) | noise-threshold discard + flow-map smear, alpha premultiplied blend `One OneMinusSrcAlpha` | `Dissolve.mat`: `_NoiseTex` WhiteNoise256 scale (4,1), `_FlowMap` VerticalFlow.png, `_UVScale` 0.1, `_Dissolve` 0. Referenced by 5 monster prefabs; the dissolve code in `Monster.cs:158-166` is commented out |
| `Custom/VerticalWipe` (`VerticalWipe.shader:3`) | top-down wipe silhouette | `Player Death.mat` (also holds unused `_NoiseTex`/`_FlowMap`, `_Wipe: 1` saved from play mode) |
| **`Sprites/Default`** (`WhiteSprite.shader:3`) | solid silhouette (`IN.color * tex.a`) | **Same name as Unity's built-in sprite shader** (B17). `White Sprite.mat` (white, 5 monster prefabs), `Red Sprite.mat` (player hit) |

Particle materials `Circle Particle.mat` (Circle500.png) and `Gem Particle.mat` (GemLightBlue.png) use built-in shader fileID 211, custom render queue 2450.

### 4.8 UI rendering and safe area

- Both canvases are Screen Space Overlay with Scale With Screen Size at 1920x1080 and Expand (match values 0.5 in the Main Menu, 1 in Level 1; ignored in Expand mode).
- `SafeArea` (`SafeArea.cs:7-26`) converts `Screen.safeArea` to anchors once in Start (not re-applied on change). `androidRenderOutsideSafeArea: 1` makes it necessary.
- `ScaleParticlesToScreen` (`ScaleParticlesToScreen.cs:7-17`) sizes the level-up particle emitter to the screen width at the screen top. `ScaleToScreen.cs` and `GoToTransform.cs` are unused.

---

## 5. Asset inventory

### 5.1 Counts

- Image files under `Assets` (extensions .png/.jpg/.jpeg/.tga/.psd, any case): **58**.
  - 57 `.png`: 50 in `Assets/Sprites` (Characters 4, Coins 6, Gems 3, Kenney 5, Monsters 10, UI 6, Weapons 16), 6 in `Assets/Textures`, 1 `Assets/TextMesh Pro/Sprites/EmojiOne.png`.
  - 1 `.jpeg` (`Assets/Textures/Noise/PerlinNoise512.jpeg`).
  - 0 `.jpg`, 0 `.tga`, 0 `.psd`.
- **Magic-byte check**: 56 `.png` files start with `89 50 4E 47` (real PNG). 1 `.jpeg` starts with `FF D8 FF E0` (real JPEG). **1 mismatch**: `Assets/Sprites/UI/PlayButton.png` starts with `52 49 46 46 ... 57 45 42 50 56 50 38 4C` (`RIFF....WEBPVP8L`). It is a **lossless WebP**, 512x512, 1,138 bytes, named `.png`.
  - Unity 2021.3's texture importer does not decode WebP, so this asset most likely fails to import. It is `PauseMenu.playSprite` (`Level 1.unity` L1626), the icon shown while paused (B18).
- Other notable binaries: `Assets/Fonts/NotoSansMonoCJKtc-Regular SDF.asset` 33,727,692 B; `NotoSansMonoCJKtc-Regular.otf` 16,392,304 B; `Assets/Textures/Backgrounds/DirtTileReddish.png` 2048x2048, 2,948,342 B (only used by the unused `Test Level.asset`).
- Import presets: `Assets/Presets/KenneyDefault.preset` (Sprite, Single) and `KenneyTile.preset` (Sprite, Multiple). Both use PPU 48, Point filter, mipmaps on, pivot center, Normal compression.

### 5.2 Full image table

"YAML refs" = number of `.unity`/`.prefab`/`.asset`/`.mat` files containing the image GUID. **0 means the file is not referenced by any serialized asset.** No script loads images by path (no `Resources` folder outside TextMesh Pro).

| # | File | Real format (magic) | Pixels | Bytes | Import type | Sprite mode (#) | PPU | Filter | Mips | Compression | YAML refs |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | `Assets/Sprites/Characters/MainCharacterBlue.png` | PNG | 96x24 | 971 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 2 |
| 2 | `Assets/Sprites/Characters/MainCharacterGray.png` | PNG | 96x24 | 914 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 1 |
| 3 | `Assets/Sprites/Characters/MainCharacterPurple.png` | PNG | 96x24 | 954 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 2 |
| 4 | `Assets/Sprites/Characters/MainCharacterWhite.png` | PNG | 96x24 | 916 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 0 |
| 5 | `Assets/Sprites/Coins/Coin1.png` | PNG | 16x16 | 146 | Sprite | Single | 48 | Point | 0 | Normal | 1 |
| 6 | `Assets/Sprites/Coins/Coin10.png` | PNG | 16x16 | 296 | Sprite | Single | 48 | Point | 0 | Normal | 0 |
| 7 | `Assets/Sprites/Coins/Coin2.png` | PNG | 16x16 | 174 | Sprite | Single | 48 | Point | 0 | Normal | 1 |
| 8 | `Assets/Sprites/Coins/Coin30.png` | PNG | 16x16 | 373 | Sprite | Single | 48 | Point | 0 | Normal | 1 |
| 9 | `Assets/Sprites/Coins/Coin5.png` | PNG | 16x16 | 233 | Sprite | Single | 48 | Point | 0 | Normal | 1 |
| 10 | `Assets/Sprites/Coins/Coin50.png` | PNG | 16x16 | 392 | Sprite | Single | 48 | Point | 0 | Normal | 1 |
| 11 | `Assets/Sprites/Gems/GemDarkBlue.png` | PNG | 14x12 | 201 | Sprite | Single | 48 | Point | 1 | Normal | 0 |
| 12 | `Assets/Sprites/Gems/GemLightBlue.png` | PNG | 14x12 | 201 | Sprite | Single | 48 | Point | 1 | Normal | 1 |
| 13 | `Assets/Sprites/Gems/Gems.png` | PNG | 56x12 | 513 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 1 |
| 14 | `Assets/Sprites/Kenney/Magnet.png` | PNG | 23x23 | 426 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 15 | `Assets/Sprites/Kenney/PlatformerTilemap.png` | PNG | 360x162 | 5811 | Sprite | Multiple(180) | 48 | Point | 1 | Normal | 6 |
| 16 | `Assets/Sprites/Kenney/Skull.png` | PNG | 16x16 | 264 | Sprite | Single | 48 | Point | 1 | Normal | 3 |
| 17 | `Assets/Sprites/Kenney/VampireTeeth.png` | PNG | 216x233 | 4650 | Sprite | Single | 48 | Point | 1 | Normal | 1 |
| 18 | `Assets/Sprites/Kenney/WizardTilemap.png` | PNG | 192x176 | 5294 | Sprite | Multiple(132) | 48 | Point | 1 | Normal | 20 |
| 19 | `Assets/Sprites/Monsters/Alien.png` | PNG | 96x24 | 1114 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 1 |
| 20 | `Assets/Sprites/Monsters/Boss.png` | PNG | 192x48 | 1558 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 2 |
| 21 | `Assets/Sprites/Monsters/CrabOrange.png` | PNG | 96x24 | 1001 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 2 |
| 22 | `Assets/Sprites/Monsters/CrabRed.png` | PNG | 96x24 | 975 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 0 |
| 23 | `Assets/Sprites/Monsters/ExplosiveGuy.png` | PNG | 96x24 | 936 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 0 |
| 24 | `Assets/Sprites/Monsters/GhostFairy.png` | PNG | 96x24 | 955 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 1 |
| 25 | `Assets/Sprites/Monsters/MiniBoss.png` | PNG | 96x24 | 1034 | Sprite | Multiple(4) | 24 | Point | 1 | Normal | 1 |
| 26 | `Assets/Sprites/Monsters/NailHead.png` | PNG | 96x24 | 843 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 1 |
| 27 | `Assets/Sprites/Monsters/PunchMonster.png` | PNG | 96x24 | 1004 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 1 |
| 28 | `Assets/Sprites/Monsters/WizardMonster.png` | PNG | 96x24 | 1160 | Sprite | Multiple(4) | 48 | Point | 1 | Normal | 1 |
| 29 | `Assets/Sprites/UI/Circle500.png` | PNG | 500x500 | 18165 | Sprite | Single | 500 | Bilinear | 1 | Normal | 12 |
| 30 | `Assets/Sprites/UI/CircleOutline.png` | PNG | 500x500 | 21259 | Sprite | Single | 100 | Bilinear | 1 | Normal | 0 |
| 31 | `Assets/Sprites/UI/PauseButton.png` | PNG | 512x512 | 3791 | Sprite | Single | 100 | Bilinear | 1 | Normal | 1 |
| 32 | `Assets/Sprites/UI/PlayButton.png` | **WEBP (MISMATCH)** | 512x512 | 1138 | Sprite | Single | 100 | Bilinear | 1 | Normal | 1 |
| 33 | `Assets/Sprites/UI/Square100.png` | PNG | 100x100 | 435 | Sprite | Single | 100 | Bilinear | 1 | Normal | 0 |
| 34 | `Assets/Sprites/UI/UICoin.png` | PNG | 12x12 | 171 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 35 | `Assets/Sprites/Weapons/Bat.png` | PNG | 28x10 | 201 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 36 | `Assets/Sprites/Weapons/Bazooka.png` | PNG | 34x13 | 417 | Sprite | Single | 48 | Point | 1 | Normal | 1 |
| 37 | `Assets/Sprites/Weapons/Bomb.png` | PNG | 24x27 | 419 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 38 | `Assets/Sprites/Weapons/BossGrenade.png` | PNG | 15x17 | 421 | Sprite | Single | 48 | Point | 1 | Normal | 1 |
| 39 | `Assets/Sprites/Weapons/EnemyBoomerang.png` | PNG | 14x12 | 174 | Sprite | Single | 48 | Point | 1 | Normal | 1 |
| 40 | `Assets/Sprites/Weapons/GravityGrenade.png` | PNG | 10x13 | 225 | Sprite | Single | 48 | Point | 1 | Normal | 1 |
| 41 | `Assets/Sprites/Weapons/GrenadeBlue.png` | PNG | 10x13 | 222 | Sprite | Single | 48 | Point | 1 | Normal | 0 |
| 42 | `Assets/Sprites/Weapons/LifestealDagger.png` | PNG | 20x8 | 183 | Sprite | Single | 48 | Point | 1 | Normal | 1 |
| 43 | `Assets/Sprites/Weapons/Lightsaber.png` | PNG | 34x10 | 195 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 44 | `Assets/Sprites/Weapons/Machete.png` | PNG | 50x15 | 591 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 45 | `Assets/Sprites/Weapons/MachineGun.png` | PNG | 34x16 | 426 | Sprite | Single | 48 | Point | 1 | Normal | 1 |
| 46 | `Assets/Sprites/Weapons/Molotov.png` | PNG | 10x13 | 210 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 47 | `Assets/Sprites/Weapons/PlayerBomb.png` | PNG | 15x17 | 459 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 48 | `Assets/Sprites/Weapons/Shuriken.png` | PNG | 32x32 | 543 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 49 | `Assets/Sprites/Weapons/ShurikenAlt.png` | PNG | 14x12 | 189 | Sprite | Single | 48 | Point | 1 | Normal | 0 |
| 50 | `Assets/Sprites/Weapons/Sword.png` | PNG | 36x8 | 174 | Sprite | Single | 48 | Point | 1 | Normal | 2 |
| 51 | `Assets/TextMesh Pro/Sprites/EmojiOne.png` | PNG | 512x512 | 112319 | Default | - | - | default | 1 | Normal | 1 |
| 52 | `Assets/Textures/Backgrounds/DirtTile.png` | PNG | 512x512 | 1050873 | Default | - | - | Bilinear | 1 | Normal | 2 |
| 53 | `Assets/Textures/Backgrounds/DirtTileReddish.png` | PNG | 2048x2048 | 2948342 | Default | - | - | Bilinear | 1 | Normal | 1 |
| 54 | `Assets/Textures/Backgrounds/DirtTileWhite.png` | PNG | 512x512 | 573639 | Default | - | - | Bilinear | 1 | Normal | 0 |
| 55 | `Assets/Textures/Flow Maps/FlowMapTest.png` | PNG | 1024x1024 | 170074 | Default | - | - | Bilinear | 1 | Normal | 0 |
| 56 | `Assets/Textures/Flow Maps/VerticalFlow.png` | PNG | 500x500 | 10607 | Default | - | - | Bilinear | 1 | Normal | 2 |
| 57 | `Assets/Textures/Noise/PerlinNoise512.jpeg` | JPEG | 512x512 | 49152 | Default | - | - | Point | 1 | Normal | 0 |
| 58 | `Assets/Textures/Noise/WhiteNoise256.png` | PNG | 256x256 | 67474 | Default | - | - | Bilinear | 1 | Normal | 3 |

Observations:

- Pixel art imports use Point filtering, but most also have **mipmaps enabled and Normal (lossy) compression**. Both can blur or create artifacts in small pixel sprites; coins are the only ones without mips.
- Unreferenced assets: MainCharacterWhite, Coin10, GemDarkBlue, CrabRed, ExplosiveGuy, CircleOutline, Square100, GrenadeBlue, ShurikenAlt, DirtTileWhite, FlowMapTest, PerlinNoise512, `Mode Tile.prefab`, `Test Level.asset`.
- Art credits (README): Kenney, Bonsaiheldin (gold icons), Noto Sans CJK TC font.

---

## 6. Editor-only code and build-breaking risks

| File | Editor API | Protected? | Verdict |
|---|---|---|---|
| `Assets/Editor/Scripts/EnumDataContainerDrawer.cs` | `using UnityEditor` (L3), `[CustomPropertyDrawer]` (L7, L65), `EditorGUI.*` | In a folder named `Editor` and no `.asmdef` exists anywhere in `Assets`, so it compiles into Assembly-CSharp-Editor | Safe |
| `Assets/Editor/Scripts/LootDrawer.cs` | `using UnityEditor` (L2), `[CustomPropertyDrawer(typeof(Loot<GameObject>))]` (L6) | Editor folder | Safe |
| `Assets/Editor/Scripts/LootTableDrawer.cs` | fully commented out (L1-54) | n/a | Safe (dead file) |
| `Assets/Scripts/Utilities/CharacterSetGenerator.cs` | `using UnityEditor.Localization` (L6), `StringTableCollection` (L18), `File.WriteAllText` (L35) | Whole file wrapped in `#if UNITY_EDITOR` ... `#endif` (L1, L41) | Safe. Only used by `Character Set Generation.unity`, which is not in the build list, so builds do not get a missing-script warning |

A grep for `UnityEditor`, `AssetDatabase`, `EditorApplication`, `[MenuItem]` and `#if` over `Assets/**/*.cs` found nothing else. **No build-breaking editor code was found.**

Editor-only defects (do not affect builds):

- `EnumDataContainerDrawerLarge.GetPropertyHeight` resizes only `content1` (`EnumDataContainerDrawer.cs:114-117`), but `OnGUI` indexes `content2` by the same index (L92). That breaks when `content2` is shorter.
- Both drawers mutate `arraySize` inside `GetPropertyHeight` (L50-53, L114-117).
- `LootDrawer.OnGUI` always draws child fields, but `GetPropertyHeight` reserves space only when `isExpanded` (`LootDrawer.cs:51-63`), so fields overlap when collapsed.

Other build or runtime risks (not editor code):

1. `PlayButton.png` is WebP (5.1).
2. Legacy `Input` calls require `activeInputHandler` to stay at Both (`TouchJoystick.cs:47`, `EscapeToQuit.cs:16`).
3. Localization tables live in Addressables. `m_BuildAddressablesWithPlayerBuild: 0` relies on the editor preference.
4. The static CJK font must be regenerated after any text change, and it adds about 34 MB.
5. Synchronous localization calls would break a WebGL build.

---

## 7. Other UI/input bugs and defects

Severity: H = high, M = medium, L = low.

| ID | Sev | Location | Defect, trigger and effect |
|---|---|---|---|
| B1 | H | `CharacterCard.cs:99-109`, `CharacterBlueprint.cs:9` | Buying sets `characterBlueprint.owned = true` on a ScriptableObject but subtracts coins from PlayerPrefs. **In a build the ownership is lost on restart while the coins stay spent.** In the Editor it permanently edits the `.asset`, so `Test Character Blueprint 2.asset` would become `owned: 1`. |
| B2 | M | `AbilitySelectionDialog.cs:61-64`, `AbilityCard.cs:61` | `Init()` (which calls `StartCoroutine(Appear)`) runs before `SetActive(true)`. A card that was deactivated in an earlier 3-card opening and reused in a 4-card opening logs "Coroutine couldn't be started because the game object is inactive" and pops in without animation. Frequent with luck 2 (`FourthChance = 1 - 1/Luck`, `AbilityManager.cs:213-216`). |
| B3 | M | `AbilityCard.cs:66-79` | `Appear` captures `initialScale = transform.localScale` every time. If the player picks a card before the other cards finish popping in (delay 0.1 s x index plus about 0.33 s), closing the dialog stops their coroutines at a partial or zero scale. That value becomes the next "initial" scale, so those card slots stay shrunken or invisible for the rest of the run. |
| B4 | M | `Level 1.unity` L2722-2785, `InventorySlot.cs:49-63`, `Bomb.cs:9-13`, `EntityManager.cs:137-145` | **Gameplay input is never gated.** Item keys (Z/X/C/V, 1-4, gamepad face buttons) work while paused, during level-up and after death or game over (Input System processes events at timeScale 0). The on-screen inventory buttons stay clickable during level-up because the dialog root has no full-screen blocker (`Level 1.unity` L8556). Bomb damage and healing apply instantly at timeScale 0. |
| B5 | M | `EscapeToQuit.cs:9-19` | `DontDestroyOnLoad` without a duplicate guard adds one more persistent instance every time the Main Menu loads. Esc or the Android Back button quits the app instantly from any screen. The run's coins are banked only in `GameOver`/`LevelPassed` (`LevelManager.cs:100-114`), so they are lost. |
| B6 | M | `TouchJoystick.cs:40-55, 57-62` | Tracking uses legacy `Input.mousePosition` with no pointer-id tracking, so a second finger can hijack the direction (likely). |
| B7 | L | `TouchJoystick.cs:100-110`; joystick rect = left half of screen | `EndTouch` sends `Move(Vector2.zero)`. On PC a mouse click on the left half cancels held keyboard movement until the key is re-pressed. The joystick is always visible on desktop. |
| B8 | L | `TouchJoystick.cs:91-97, 108`; `Level 1.unity` L13936 | Output is normalized with no dead zone or analog magnitude. `SendValueToControl` is commented out, so the OnScreenControl virtual gamepad (`<Gamepad>/leftStick`) is dead weight. |
| B9 | L | `PauseMenu.cs:11-31`, `AbilitySelectionDialog.cs:34-35, 76-77`, `LevelManager.cs:102, 110` | Pause is a single `timeIsFrozen` bool: `Close` always sets `timeScale = 1` and `GameOver` does not set the flag. It is safe today only because of sibling order and raycast blockers (1.8). |
| B10 | L | `AbilitySelectionDialog.cs:30-51` | No re-entrancy guard. If a chest (`Chest.cs:69-70`) and a level-up (`Character.cs:165`) open the dialog in the same frame, `displayedAbilities` is overwritten without `ReturnAbilities`, and the first batch is removed from both pools forever (`SelectAbilities` pulls abilities out, `AbilityManager.cs:80-120`). Rare. |
| B11 | L | `GameOverDialog.cs:22-23` | Damage dealt and taken are shown with raw `float.ToString()`, which can show many decimals. In-world damage text uses `"N0"` (`DamageText.cs:25`). |
| B12 | L | `Localization Settings.asset` L15-43, `LocaleDropdown.cs:35-38` | The language choice is not persisted (no PlayerPref selector). The system locale or English applies on every launch. |
| B13 | L | `Character.cs:176`, `AbilityCard.cs:45`, `CharacterCard.cs:50, 53, 132`, `DescriptionUtils.cs:9-16`, `GameOverDialog.cs:20` | Hard-coded English or format strings and non-localized character names (`Blue`, `Test`, `Test`). |
| B14 | L | `DialogBox.cs:36, 42` | `previousDialog?.Open()` / `nextDialog?.Open()` use C# `?.` on UnityEngine.Object, which bypasses Unity's null check. In the Editor, unassigned serialized fields are "fake null" objects, so `Return()` would throw before `Close()`. Latent: the only Back button (Main Menu instance) is inactive. |
| B15 | L | `InfiniteBackground.cs:50-78`; `InfiniteTile.shader:60, 82, 99`; `InfiniteBackground.cs:30-34, 43-44, 63-77`; `Character.cs:232, 236` | (a) Moving more than 15 units within 5 s starts overlapping reset coroutines; the first to finish clears `_Resetting` mid-blend, causing a visual pop. (b) The shockwave offset uses `normalize(i.worldPosition)` (direction from the world origin) instead of `worldPosition - _PlayerPosition`. (c) Code writes to shared material assets, so play-mode values are saved into the `.mat` files (evidence in 4.3; `Player Death.mat` `_Wipe: 1`). (d) World position passes through a `half2` interpolator; on mobile GPUs with true 16-bit half, background UVs degrade far from the origin, and the reset offset cannot fix that. |
| B16 | L | `InfiniteBackground.cs:17-25`, `CharacterCamera.cs:12-16` | Both run in Awake with no script execution order (no non-zero `executionOrder` in any `.cs.meta`). If the background's Awake runs first it is sized for the serialized ortho size 3.5 instead of `5/aspect`. With aspect below 10/7 (about 1.4286, e.g. 4:3 iPad, which is a target) the quad would not cover the view. Order-dependent. |
| B17 | L | `WhiteSprite.shader:3` | A project shader named `"Sprites/Default"` collides with Unity's built-in shader name. `Shader.Find("Sprites/Default")` or new materials could get the silhouette shader. |
| B18 | L | `Assets/Sprites/UI/PlayButton.png`; `Level 1.unity` L1626 | The file is WebP, so it likely fails to import. The pause button's "play" icon (shown while paused) would be missing; the Image would draw a flat black square. |
| B19 | L | `Main Menu.unity` L1805, L2180; `Game Over Dialog.prefab` L1169, L1292; `Mode Tile.prefab` L203; `Level 1.unity` L8345; `PageManager.cs` | Unfinished UI: Shop and Upgrades buttons do nothing; Pay-to-continue button is inactive with a null target; Mode Tile is unused; the HUD Abilities grid is unused; the page manager is unused. |
| B20 | L | `Character.cs:74, 89`; `README.md` | Level 1 throws a NullReferenceException when played directly. The README names a non-existent `Main` scene. |
| B21 | L | `Level 1.unity` Ability Cards (1078 wide, spacing 50, cards 300) | 4 cards need 1350 px, so the row overflows its 1078 px container (still inside the 1920 reference width). |
| B22 | L | `ProjectSettings.asset:79`; no `OnApplicationPause` | No auto-pause on focus loss or app suspend. Desktop builds keep running in the background. No `targetFrameRate`, so mobile runs at the 30 fps default. |
| B23 | L | `Main Menu.unity` L196-227, `Level 1.unity` L489-520 | Legacy StandaloneInputModule with no first-selected object: controller users cannot navigate the level-up, pause or game-over UI. There is no pause key binding. |
| B24 | L | `CharacterCard.cs:132`; static CJK font | `$` is not in the static CJK atlas used in zh locales for the Buy button. It likely renders via TMP's default-font fallback (mixed font). |
| B25 | L | `SpriteAnimator.cs:6-9, 17, 43-65`; `DialogBox.cs:58-69`; `Character.cs:271, 277` | Dead or duplicate code: unused animation dictionary and duplicate methods, unused close animation, dust particles commented out. |

---

## 8. Takeaways for the new (medieval) game

- Keep: the Overlay canvas at 1920x1080 with Expand scaling plus a SafeArea root; level-up dialog behavior (3 cards, 4th with chance `1 - 1/luck`, 0.1 s stagger, unscaled pop-in, failsafe chest when no abilities remain); the four consumable slots on Z/X/C/V, 1-4 and gamepad face buttons with stack sizes Bomb 2, Health 2, Magnet 1, Red Potion 2; the y-to-z sort (`z = 0.01*(y - playerY)` with Custom Axis (0,0,1)); camera width 5 (10 units visible horizontally); PPU 48 art with 24 px frames scaled 1.25 and a bottom-center pivot; 4-frame walk at 0.1 s with flipX facing; the world-space anti-tiling background.
- Fix:
  - Use a pause counter or stack instead of one bool, and gate gameplay input.
  - Add one full-screen blocker per modal.
  - Activate cards before animating them, and do not capture scale.
  - Persist purchases and the chosen locale.
  - Localize character names and all formats.
  - Track the joystick by pointer id, with analog output and a dead zone.
  - Use the Input System UI module with a first-selected object for controllers.
  - Re-import PlayButton as a real PNG.
  - Avoid the `Sprites/Default` shader name.
  - Do not write to shared material assets at runtime.
  - Regenerate the static CJK font for new text, or use a dynamic font.
- Character art: the reference merges head and body into one 24x24 silhouette and the code assumes one SpriteRenderer. A distinct head and body should be drawn inside each frame, or the animator, flip and feedback materials must be extended to every part renderer.
