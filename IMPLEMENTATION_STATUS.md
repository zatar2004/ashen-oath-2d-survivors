# Implementation Status

Last updated: 2026-11-01. Honest record of what exists, what is verified, and what is next.

## Done (code written)

- Project setup decisions, package cleanup, `.gitignore`, art pipeline (renderer, exporter with rig parts and pivots, review sheets with stress poses and silhouette) — pipeline verified on test SVGs.
- `ART_BIBLE.md` (palette, proportions with natural anatomy landmarks, rig and SVG rules, animation, UI, VFX, export), `GAME_SPEC.md`.
- Runtime core: services (`GameRoot`, save with atomic writes and idempotent payouts, localization, audio with concurrency limits, input with touch hooks, pause tokens, scene flow), simulation loop, damage, stats, enemies (melee brain, contact damage for all families, statuses, relocation), abilities framework, Oathsteel Thrust, wave director (all keys of the brief), camera, ground, rig view and procedural animator, VFX, damage numbers, HUD with pause and results.
- Editor: project setup (identity, sorting layers, Y sorting, landscape), content builder (materials, rigs, hero, thrust, footman, stage tables, UI assets, config, scenes), import postprocessor, build script.

## Milestone 1 — reached

- Art: Ash Knight and Gravebound Footman rigs (natural proportions, verified stress poses), UI frames, ground tile, thrust, shadow, thrust icon.
- Compiles in Unity with 0 errors / 0 warnings; content builder creates config, data, materials, rigs and the MainMenu + Arena scenes.
- Windows x64 player builds (101 MB) and runs: auto-capture run of 40 s showed the menu, the run, movement, footmen pursuing and hitting, the thrust killing, HUD updating (screenshots in Docs/Screenshots/m1).
- Fast compile check without Unity: `python Tools/Dev/compile_check.py`.

## Milestone 2 — code and art complete, partly verified

- Loot/pickups (gems, coins, consumables, merging cap), level system + OfferGenerator (exact brief formulas) + level-up panel, chests (schedule, placement, treasure/ability/boss reward), 4-slot inventory with reservations and all four consumable effects, run extras HUD — `Scripts/Loot`, `Inventory`, `Progression`, `UI/LevelUp`, `UI/RunExtras`.
- Projectiles, hazards, thrown objects, returning blades (team-aware, reusable by player weapons), ranged/throwing/returning brains, boss brain with weighted attacks (Walk, Charge, FanVolley, FlaskBarrage, optional BulletHell), telegraph system, boss HUD/music — `Scripts/Projectiles`, `Enemies/Brains`, `Bosses`.
- Data: all 6 regular enemies, both bosses, 4 consumables, 3 chests (ContentBuilder.*). Art: 5 enemy rigs, 2 boss rigs, 36 pickup/item/telegraph/projectile/hazard sprites.
- EditMode tests in `Assets/Game/Tests/EditMode` (OfferGenerator, LevelCurve, LootRoller, Inventory). Pure-logic ones passed outside Unity (24/24); not yet run in Unity Test Runner.

## Milestone 3 — complete, verified in a Windows build

- All 22 abilities (Set1: dagger, mace, knives, crossbow, arbalest, grimoire; Set2: shatterflask, greek fire, hatchet, falchion, sunblade, renewal, sanguine seal; 8 passives; Oathsteel Thrust) with per-level data and upgrade cards — `Scripts/Abilities/Weapons/Set1|Set2`, `ContentBuilder.Weapons1/2/Passives.cs`.
- Three heroes (Court Alchemist and Eclipse Warden rigs + portraits), Eclipse Warden locked at 799 coins; six permanent upgrades; full main menu (title, Hero Hall with purchase/select, Upgrades, Settings incl. language and reset-with-confirm, Credits); Settings also in the pause menu; touch controls (joystick, item and pause buttons, auto/always/never) — `Scripts/UI/Menu`, `UI/Touch`.
- Art: 21 ability icons, 6 stat icons, 15 weapon sprites, 2 hero rigs, 3 portraits.

## Milestone 4 — complete (English only, by the owner's decision)

- Audio: 62 synthesized SFX (with variations) + 3 loopable music tracks (menu, arena, boss), all generated locally by `python Tools/Audio/make_audio.py`; cues assigned to UI, abilities, enemies, bosses, consumables, chests, stage music (ContentBuilder.Audio.cs). Mixed by numeric checks only; not judged by ear.
- Fonts: Almarai (body) and Bodoni Moda (titles), SIL OFL, in Assets/Game/Fonts with OFL.txt.
- Arena: noise-blended ground (3 tiles, GroundBlend shader), chunked deterministic decor (tufts, pebbles, bones, cracks, stains) and props (banner with sway, ruined wall, column, cart wheel, grave marker, dead tree).
- Accessibility: reduced flashes (tint instead of white silhouette, fewer shards), screen-shake scale (0 = off), damage-number toggle; merged damage numbers for readability; hit flash rate-limited.
- Fixed the weak sprites (explosion ring, coin pile); menu title/focus styling fixed after a screenshot review.
- ASSET_CREDITS.md written. Arabic/Chinese localization intentionally NOT done (owner chose English only).

## Marketing and branding (2026-11-02)

- Snuggy Lap studio intro (copied only `snuggy-lap-intro.mp4` from the owner's Nightbound build) plays once at launch above the menu, skippable; "Created by Snuggy Lap" in the menu footer, credits, trailer and key art.
- Run coin purse moved to the top-left under the health bar (with coin icon).
- Boss health retuned after playtest: Hollow Castellan 250 → 3000, Eclipse Regent 500 → 12000 (both died in ~2 s against mid/late builds).
- Trailer `Docs/Marketing/AshenOath_Trailer.mp4` (52.6 s, 1080p30, real gameplay recorded by `TrailerRecorder` at fixed 30 fps, cut by `Tools/Trailer/make_trailer.py`); key art, itch.io cover 630x500 and 8 screenshots in `Docs/Marketing`.

## Owner bug list (2026-11-04)

- Intro was hidden behind the menu (panel sort order); fixed. Consumable stacks are all 5.
- Four new heroes and classes (Berserker, Rogue, Cleric, Pyromancer), each with a class label; art is recoloured from existing heroes by `Tools/ArtPipeline/make_hero_variants.py`. Recorded in a real run; balance not tuned.
- Menu: logo, painted background, styling pass. Hero Hall with the new cards and the intro on screen have not been seen in a capture.

## Reels and posters (2026-11-07)

- Five 9:16 reels in `Docs/Marketing/Reels` (1080x1920, 30 fps; four with voice, one music only; game music and sound) and five 4:5 posters in `Docs/Marketing/Posters`. Text stays inside the Reels safe area (top 220, sides 35, bottom 450; rail clear below y 1340). Sources and how to rebuild: `Tools/Reels/README.md`.
- `TrailerRecorder` gained a portrait mode (`-recrt 1440x2560 -recortho 7`): real gameplay rendered straight to a vertical texture, no HUD, sound muted, no frozen level-up frames, hero not flashing white. It is off unless the flag is passed; normal play is unchanged. `BuildScript.BuildWindowsReelRecorder` builds to `Builds/ReelRecorder`, leaving `Builds/Windows` alone.

## NEXT SESSION — start here (Milestone 5)

1. Run EditMode tests in Unity (`-runTests -testPlatform EditMode`), fix failures; add a few PlayMode checks if cheap.
2. Observe a victory (final boss kill) in a capture; check layouts at 4:3 and 20:9 (`-screen-width/-screen-height`).
3. Android build (module installed) with IL2CPP ARM64.
4. Write README.md, BALANCE.md (could be generated from the data assets), TEST_REPORT.md, an asset contact sheet (`python Tools/ArtPipeline/preview.py --sheet all --out Docs/contact_sheet.png`), vector-editing instructions.
5. Optional polish: telegraph/consumable flashes ignore reduced-flashes; ember motes/fog not implemented; damage numbers use the built-in font; grimoire has no sound by design.

## Verification log

| Date | What | Result |
|---|---|---|
| 2026-11-01 | Unity 6000.6.0f1 batch mode opens the project, licence OK | Pass (template state) |
| 2026-11-01 | SVG → PNG rendering (gradients, clip, mask, opacity, strokes, alpha edges) | Pass |
| 2026-11-01 | Rig export + stress-pose preview on a test rig | Pass |
| 2026-11-01 | Unity compile (Runtime + Editor) | Pass, 0 errors, 0 warnings |
| 2026-11-01 | Windows x64 build + 40 s auto-capture (1600×900, RTX 3050 Ti laptop, i7-12700H) | Pass: avg frame 10.1 ms, worst 617 ms (scene load); 4 kills, 63 enemies alive |

| 2026-11-02 | M2 compile + content build (0 warnings) + Windows build (106 MB) | Pass |
| 2026-11-02 | 4× auto-capture: reached level 4, consumable pickup, death → results screen | Pass: avg frame 8.4 ms, worst 10.7 ms; 45 kills; bosses/specialists not reached |

| 2026-11-02 | M3 content build (22 abilities, 0 warnings) + Windows build (109 MB) | Pass |
| 2026-11-02 | 4x capture, 240 s real / 618 s game: abilities acquired to level 15, all 6 enemy types, telegraphs, miniboss at 5:00 and final boss at 10:00 with boss bars, coins persisted across runs | Pass: avg frame 10.5 ms, worst 158 ms, 0 exceptions; victory not reached in the capture |

| 2026-11-02 | M4 content + Windows build (118 MB), 3x capture 217 s game time | Pass: avg frame 8.3 ms, worst 67 ms, 0 exceptions; menu fonts/focus verified by screenshot |

## Notes for the owner

- `D:\ArtTest\test.svg` is a leftover test file from the pipeline check; the folder could not be removed automatically. Safe to delete.
- Security leftovers from the removed Unity AI package must be cleaned by hand (see the project review summary in the chat): firewall rules named "Relay server for Unity AI Assistant", `%USERPROFILE%\.unity\relay`, and the access token in `Logs\Editor.log`.
