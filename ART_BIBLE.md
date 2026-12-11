# ASHEN OATH — Art Bible

Working title: **Ashen Oath — The Last Vigil** (provisional; the title lives in one localization key, `game.title`, and in Player Settings).

This document is the contract every vector asset must satisfy. It is written so that several artists (human or agent) can produce sources independently and still land on one consistent look. When a rule here conflicts with taste, the rule wins; change the rule here first, then the art.

---

## 1. Visual identity in one paragraph

Illustrated medieval dark fantasy during an eclipse. Clean, confident vector shapes with a warm ink outline, two or three flat shading steps lit from the upper left, and restrained gradients only where they explain form (cloaks, plate armour, glass). Materials must read at gameplay size: iron is cool and banded, leather is warm and matte, cloth is soft and layered, parchment is pale and warm, brass is saturated and small. The world is muted and low-contrast; characters, threats and loot are higher in contrast and saturation than anything on the ground. Supernatural effects are controlled: a few saturated accents (ember, sun-gold, eclipse violet, grave green) used sparingly so they always mean something.

Forbidden: pixel art, pixel grids, point filtering as a look, jagged outlines, photographic textures, emoji or stock symbols, text baked into artwork, unrelated illustration styles, generic geometric placeholder characters.

## 2. Camera, perspective and world scale

- **Presentation:** three-quarter top-down (camera tilted roughly 40° from vertical). The ground is seen from above; props show a top face and a front face; characters are drawn in a three-quarter side view.
- **Facing:** characters are authored facing **screen-right**. Facing left is produced by mirroring the whole rig. Designs must therefore avoid lateral details that become wrong when mirrored (no lettering, no one-sided heraldry that would read as an error). Weapons are carried on the near (front) side so they stay readable either way.
- **World unit:** 1 Unity unit = **128 export pixels** (Pixels Per Unit = 128 for every world sprite).
- **Camera:** orthographic. The camera rig guarantees a minimum visible area of about 22 × 12.5 units and derives the orthographic size from the current aspect ratio (16:9 desktop ≈ size 7; 4:3 shows more height; 20:9 phones show more width). No pixel-perfect camera constraints.
- **Reference heights** (feet to top of head, excluding raised weapons):

| Asset | Height (px @1x) | Height (units) | Source canvas (px) |
|---|---:|---:|---|
| Heroes | 176–190 | ~1.4 | 256 × 256 |
| Gravebound Footman | 160 | 1.25 | 256 × 256 |
| Corrupted Guard | 172 (bulky) | 1.35 | 256 × 256 |
| Fallen Iron Knight | 198 | 1.55 | 256 × 256 |
| Blackwood Crossbowman | 164 | 1.3 | 256 × 256 |
| Plague Alchemist | 150 (hunched) | 1.2 | 256 × 256 |
| Crescent Reaver | 180 | 1.4 | 256 × 256 |
| The Hollow Castellan (miniboss) | 360 | 2.8 | 512 × 512 |
| The Eclipse Regent (final boss) | 460 | 3.6 | 640 × 640 |

- **Ground anchor:** every character canvas puts the point between the feet (the ground contact point) at **x = canvas centre, y = 7/8 of canvas height** (256 canvas → (128, 224); 512 → (256, 448); 640 → (320, 560)). This is the sprite pivot, the sorting point and the shadow centre.

## 3. Palette

All art uses these colours. Shading steps come from the same ramp; do not invent near-duplicates. Effect accents are reserved for magic, fire, loot glow, danger and UI highlights.

### 3.1 Core colours (40)

| Token | Hex | Use |
|---|---|---|
| ink | `#1E1813` | Outer outline of everything; deepest shadow |
| shadow_deep | `#2B231D` | Cast-shadow core, darkest interior lines |
| stone_900 | `#353230` | Deep masonry shadow |
| stone_700 | `#4E4A45` | Masonry shadow side |
| stone_500 | `#6D675F` | Masonry base |
| stone_300 | `#938B7E` | Masonry lit face |
| earth_800 | `#3A2D22` | Soil shadow, dark leather straps |
| earth_600 | `#56412F` | Soil base |
| earth_400 | `#725840` | Soil light, timber base |
| earth_200 | `#8E7356` | Timber light, dust |
| grass_700 | `#3E4A2C` | Vegetation shadow |
| grass_500 | `#5B6A3A` | Vegetation base |
| grass_300 | `#8A8A4E` | Dry straw, lit grass tips |
| parchment_500 | `#BFA77C` | Parchment shadow, bone shadow |
| parchment_300 | `#D8C7A1` | Parchment base, bone |
| parchment_100 | `#EEE4CC` | Parchment light, cloth highlight |
| iron_900 | `#262B33` | Blackened iron |
| iron_700 | `#3E4652` | Iron shadow |
| steel_500 | `#66717E` | Steel base |
| steel_300 | `#98A3AE` | Steel lit |
| steel_100 | `#D2D9DE` | Steel highlight, edge glint |
| brass_700 | `#6A4B20` | Brass shadow |
| brass_500 | `#A57A33` | Brass base |
| brass_300 | `#D6AC5E` | Brass highlight |
| leather_600 | `#643F28` | Leather base |
| leather_400 | `#8E5E3B` | Leather lit |
| oath_800 | `#26303D` | Blue-grey cloth shadow, cool darks |
| oath_600 | `#3E4D60` | Blue-grey cloth base |
| oath_400 | `#61758C` | Blue-grey cloth lit |
| oath_200 | `#93A6B9` | Blue-grey highlight |
| violet_800 | `#2D1F3A` | Violet shadow |
| violet_600 | `#4D3466` | Violet cloth base |
| violet_400 | `#765693` | Violet lit |
| violet_200 | `#A68BC0` | Violet highlight |
| crimson_800 | `#4E1717` | Dark red cloth shadow |
| crimson_600 | `#7E2622` | Red cloth, banners |
| crimson_400 | `#B03E33` | Red lit |
| skin_400 | `#D29C7C` | Living skin |
| skin_600 | `#A87458` | Living skin shadow |
| grave_400 | `#A9AE8F` | Undead / grey-green skin |

### 3.2 Effect accents (10)

| Token | Hex | Meaning |
|---|---|---|
| ember_500 | `#E26A2C` | Fire, Greek fire, embers (player-side heat) |
| ember_300 | `#F6B85A` | Fire core, sparks |
| sun_gold | `#F4D57E` | Holy / sunforged / level-up / gold loot |
| holy_white | `#FFF6DE` | Brightest flash, slash core |
| corruption_500 | `#7DAA4E` | Enemy alchemy, plague, grave magic |
| corruption_300 | `#B6D774` | Enemy alchemy highlight |
| arcane_400 | `#6EC8DA` | Runes, grimoire, low-tier experience |
| eclipse_400 | `#A673F0` | Eclipse magic (bosses, Warden accents, top-tier experience) |
| danger_500 | `#E0443A` | Danger telegraphs (always combined with shape and pattern) |
| heal_400 | `#8FD27A` | Healing |

### 3.3 Colour-language rules

- **Player attacks** are warm and light: steel white, holy white, sun-gold, ember. **Enemy attacks** are dark-outlined and use corruption green, eclipse violet or crimson. A player effect never uses corruption green; an enemy projectile never uses sun-gold.
- **Danger zones** use a translucent danger_500 fill (≈25–30% opacity), a crisp light border with a dash pattern, and an animated fill sweep showing time to impact. Shape, pattern and motion carry the meaning, never colour alone.
- **Experience gems** differ by shape *and* colour: value 1 = small arcane_400 shard (rhombus); value 2 = teal-green hexagonal gem; value 10 = sun_gold faceted oval; value 50 = large eclipse_400 crystal cluster with a soft halo.
- **Coins** are brass/gold with denomination conveyed by size and form: 1 = small copper-brass coin, 2 = two stacked coins, 5 = silver-rimmed coin, 30 = small coin pile, 50 = pouch with spilling coins.

## 4. Line work

- **Outer outline:** `ink`, round joins and caps. Draw it as a stroke on the silhouette shape with `paint-order="stroke"` so only the outer half shows; the *visible* thickness is the reference below (so the stroke-width attribute is double the visible width).

| Asset class | Visible outer line (px @1x) |
|---|---:|
| Heroes, regular enemies (256 canvas) | 3 |
| Bosses (512 / 640 canvas) | 4.5 |
| Weapons held by characters | 2.5 |
| Projectiles, small loot (≤ 64 px) | 2 |
| Chests, props | 3 |
| Ability / UI icons (128 canvas) | 3.5 |
| Terrain decals (ground stains, cracks) | none or 1.5 in a darker local colour |

- **Interior detail lines:** 1–1.5 px in a darker shade of the local colour (for example `iron_900` on steel), never pure ink, never thicker than the outer line.
- **Line weight scales with object size**, not with export scale. When a source is exported at a different scale, the line weight scales with it — so never change a line width to compensate for export size; re-export instead.

## 5. Light and shading

- **Key light:** upper left (from about 10–11 o'clock, 45° down). Lit planes face up-left; shadow sides face down-right.
- **Steps:** base colour + one shadow step (lower-right side and under overhangs, one ramp step darker and slightly cooler) + one highlight step (upper-left edges, one step lighter and slightly warmer). Metal may add a third step: a thin specular glint in `steel_100` or `brass_300`.
- **Gradients:** allowed only on large curved surfaces (cloaks, breastplates, flasks, boss armour, sky/eclipse UI) and only along the light direction (top-left → bottom-right). Two stops, one ramp step apart. No rainbow, no multi-stop banding.
- **Cast shadows:** each character has a soft ground shadow: an ink ellipse at 35% opacity under the anchor, width ≈ 70% of the character's foot span, height ≈ 30% of its width. In-game the shadow is a shared runtime sprite so every actor matches; the source keeps a `shadow` group as placement reference.
- **Eclipse rim light (optional):** supernatural characters may carry a 1 px `eclipse_400` or `sun_gold` rim on the right-hand edge of the silhouette. Use it on the Warden and the bosses only.

## 6. Character design rules

- **Proportions:** natural, lightly stylised human proportions, about 5–5.5 heads tall (not chibi, no oversized heads). Hands, feet and weapons may be very slightly enlarged (≈1.1×) so they read at 1.4 units tall. Shoulders are wide on fighters.
- **Every character needs:** a distinct head shape (helmet / hood / hair), at least two cloth or armour layers, gloves and boots that differ from the torso material, a belt or strap line, one recognisable piece of equipment, and material highlights. Faces are simple: eyes as small shapes or helmet slits, no tiny facial lines that vanish at 1.4 units.
- **Silhouette test:** filled with solid ink at 96 px tall, each character must still be identifiable. Heroes: Knight = broad, crested helm, long sword; Alchemist = hood, stooped, flask rack on back, satchel; Warden = tall cloak, crescent halo shapes, mace. Enemies: Footman = thin, ragged, spear; Guard = squat with round shield; Iron Knight = massive square pauldrons, greatsword; Crossbowman = hood, large crossbow; Alchemist enemy = hunchback with smoking vessel; Reaver = lean, curved crescent blade, tattered cape. Bosses must read as a different class of threat at a glance (scale, horns/crown, glowing core).
- **Hero identities:** Ash Knight — blue-grey cloth (oath ramp), battered steel, crimson plume; Court Alchemist — grey hood (stone ramp), leather (leather ramp), brass fittings, coloured flasks; Eclipse Warden — violet cloak, pale steel, restrained sun-gold magic.
- **Enemy identities:** undead and corrupted soldiers use grave_400 skin, rusted iron (iron + earth tones), torn crimson tabards; magic users add corruption green; the Eclipse Regent combines violet, blackened iron and a sun-gold eclipse corona.

### 6.1 Anatomy and construction (head, body, limbs)

Characters are built on a proportion skeleton before any detail is drawn. Write the landmarks as an XML comment at the top of the master SVG and keep every shape faithful to them.

**Hero landmarks on the 256 × 256 canvas** (y grows downward; feet on y = 224; character faces right):

| Landmark | y (px) | Notes |
|---|---:|---|
| Top of head / helmet crown | 44 | Plumes, horns and hoods may rise above this |
| Eyes / visor slit | 58–62 | Just above the middle of the head |
| Chin / jaw / bottom of helmet | 78 | Head height ≈ 34 px (≈ 5.3 heads per body) |
| Neck / gorget | 78–86 | Visible but short; never a thin stalk |
| Shoulder line | 88–92 | Pauldron tops may reach 84 |
| Chest (widest torso) | 102 | |
| Waist / belt | 132–136 | Narrowest part of the torso |
| Hips / crotch | 146–150 | Leg pivots; legs are about half the body height |
| Knees | 186 | Knee armour or shape change marks it |
| Ankles | 216 | |
| Soles | 224 | Both feet planted in the rest pose |

**Widths:** head 28–32 px (helmet slightly taller than wide), shoulders including armour 56–64 px, waist 32–36 px, hips 36–40 px, feet 22–26 px long, stance 16–24 px between ankles. Hands (fists) ≈ 10–12 px.

**Head:** three-quarter view facing right. The face or visor sits on the right two-thirds of the head; the back of the skull or helmet bulges to the left. The jaw/chin points down-right. A helmet is a designed object, not a ball: a domed or flat crown, a brim or brow ridge, a faceplate that projects forward, a dark visor slit with a breath hole, a neck guard at the back. Hair or hood shapes overlap the head outline and follow the skull. Never draw a head as a plain circle.

**Torso:** a tapered shape — broad chest, narrower waist, slight forward lean of the chest in three-quarter view. Show the torso's centre line (keel of a breastplate, tabard seam, laces) shifted toward the facing side so the body reads as turned. The far shoulder is smaller and partly hidden behind the chest; the near shoulder overlaps the chest edge. Pauldrons are layered plates (two or three overlapping arcs), not single circles.

**Limbs:** every segment tapers away from its joint (thigh wider than knee, upper arm wider than forearm), then flares at gauntlets and boots. Elbows and knees are marked by a change of shape or an armour cop. Feet point toward the facing direction and have a heel, an instep and a toe. The far arm and far leg are drawn one shading step darker and slightly smaller (they are further away).

**Gesture:** even at rest the pose has weight: a slight lean forward, weight on the front foot, the weapon arm ready. Avoid perfect left-right symmetry and stiff vertical stacks of shapes.

**Shapes:** build forms from smooth custom curves (cubic béziers) with S-curves along long contours. Rectangles, plain circles and capsules are acceptable only as hidden construction or for tiny details (rivets, studs).

Enemies follow the same construction with their own landmarks (the Footman's head sits lower and further forward because of the hunch; the Iron Knight's shoulders are wider than his height suggests; bosses are scaled up with heavier, more imposing proportions, about 6 heads).

## 7. Rigged character sources (articulated vector parts)

Characters are animated as articulated cutout rigs built from vector parts. Each character is **one master SVG** containing every part in its rest pose, aligned on the shared canvas, so the source stays a single editable illustration.

- Each part is a top-level group: `<g id="part-<name>" data-pivot="x y" data-parent="<name>" data-z="<int>">`.
  - `data-pivot` — the joint position in canvas pixels (shoulder for an arm, hip for a leg, neck for a head). The exporter writes it into the sprite pivot.
  - `data-parent` — parent part name (`root` for top-level).
  - `data-z` — draw order inside the character (higher draws in front).
- Standard humanoid parts (names are fixed so shared animation clips work): `cape` (optional, behind), `leg-back`, `arm-back`, `torso`, `head`, `leg-front`, `arm-front`, `weapon` (child of `arm-front`), optional `offhand` (child of `arm-back`, e.g. shield or flask), optional `fx` (glow, child of any part).
- Hand attachment: the `arm-front` group carries `data-hand="x y"`; a `weapon` group carries `data-grip="x y"`. In the rest pose the grip sits on the hand.
- Root metadata on the `<svg>` element: `data-asset="<asset_id>"`, `data-anchor="x y"` (ground anchor), `data-rig="humanoid"` or `"boss-castellan"` / `"boss-regent"`.
- Parts must overlap at joints (a few pixels of hidden material under the neighbouring part) so rotations never open gaps. Joints are round where they rotate.
- Shadow placement group: `<g id="shadow">` (not exported as a part; documents placement).

## 8. SVG construction rules (all sources)

- Plain SVG 1.1 plus `paint-order`. Allowed: `path`, `rect`, `circle`, `ellipse`, `line`, `polyline`, `polygon`, `g` with `transform`, `linearGradient`, `radialGradient`, `clipPath`, `mask` (sparingly), `opacity` / `fill-opacity` / `stroke-opacity`.
- Forbidden: `filter` effects (blur, drop-shadow), `<image>` / embedded bitmaps, `<text>`, external references (`href` to files or URLs), `<style>` blocks with selectors, `<foreignObject>`, scripts, fonts.
- `viewBox` equals the canvas in pixels at 1× (for example `viewBox="0 0 256 256"`), with matching `width` and `height`.
- Gradient and clip ids are prefixed with the asset id (`hero_ash_knight-cloak-grad`) so files can be combined without id collisions.
- Colours are written as palette hex values. Each file starts with an XML comment naming its asset id and listing the palette tokens it uses.
- Keep node counts reasonable (a character master typically 150–400 elements). Prefer fewer, well-shaped paths over many tiny ones.

## 9. Animation conventions

Shared humanoid clips are parameterised per character (stride, bob, speed scale); special attacks and boss moves have dedicated clips. All clips are driven by simulation time, so they pause with the game.

| State | Timing (base) | Content |
|---|---|---|
| Idle | 1.6 s loop | Torso breathing (scale Y 1.00–1.02), head follow-through 1 px, cape and cloth sway ±3° |
| Walk | 0.55 s per cycle at base speed (scaled by actual speed) | Legs ±24° with feet planted at the extremes (contact), hips bob 3 px on passing positions, arms counter-swing ±16°, cape lags by 0.08 s |
| Hit | 0.18 s | 0.06 s white flash, lean back 8°, recover with slight overshoot |
| Attack (melee) | anticipation 0.12 s → contact 0.05 s → follow-through 0.12 s → recovery 0.15 s | Wind-up away from the target, fast strike, overshoot, settle |
| Attack (throw / shoot) | anticipation 0.15 s → release 0.04 s → follow-through 0.10 s → recovery 0.15 s | Arm cocks back, snaps forward at release, body leans into the throw |
| Death | 0.6 s | Knees buckle, torso tips 70–90°, sink 6 px, fade over the last 0.25 s |
| Boss anticipation | 0.6–0.9 s | Readable pose change (rear back, raise weapon, glow builds), telegraph appears at the same time |
| Boss execution | per attack | Charge, volley release or throw |
| Boss recovery | 0.5–0.8 s | Visible exhaustion (lowered weapon, slower breathing); a window for the player |

Limbs rotate around their joints only; no stretching of limbs or distortion of outlines. Squash and stretch is limited to the torso (±3%) and to effects.

## 10. Arena and ground (The Fallen Watch)

- **Base ground:** seamless 512 × 512 tiles (earth, trampled grass, broken flagstones) authored so that every shape crossing an edge is repeated on the opposite edge. In-game a ground material blends two or three tiles with large-scale noise so the repeat is not visible.
- **Decoration density** (per 10 × 10 units): 3–6 small grass tufts or pebbles, 1–2 stones or bones, ~0.3 large props (broken banner, fallen masonry, cart wheel, grave marker). Large props are non-blocking set dressing and stay out of the spawn ring's line of sight to the player.
- **Contrast budget:** ground and decorations stay in the stone, earth and grass ramps with value contrast kept within about 3 ramp steps and no effect accents. Anything the player must react to (enemies, projectiles, loot, telegraphs) must be more saturated and higher contrast than the ground.
- **Subtle motion:** banner cloth sway, drifting ember motes and slow fog bands; never fast or bright enough to be mistaken for a threat.

## 11. UI materials

- **Panels:** parchment (`parchment_300` base, `parchment_500` edges, very soft inner vignette) framed by blackened iron (`iron_900`/`iron_700`) with small brass rivets and corner caps (`brass_500`/`brass_300`). Dark panels use `oath_800` / `shadow_deep` with a 1 px `brass_700` inner rule.
- **Text:** real text only. Ink-coloured text on parchment; `parchment_100` text on dark panels; `sun_gold` for emphasis and selected states. Body font: Almarai (Latin + Arabic). Headings: Bodoni Moda (Latin), Almarai ExtraBold (Arabic). Chinese: Noto Sans Mono CJK TC as fallback. No ornamental fonts for descriptions.
- **States:** normal, hover (brighter frame + subtle lift), focused (sun_gold double rule, also visible on gamepad), pressed (frame darkens, content shifts 1 px), selected (sun_gold border + check mark shape), disabled (45% opacity, desaturated, no hover response).
- **Icons:** 128 × 128 sources, shown at 40–96 px. One silhouette idea per icon, centred, ink outline 3.5 px, consistent upper-left light, on a transparent background. The card frame provides the background.

## 12. VFX and rendering priorities

Sorting layers, back to front:

1. `Ground` — terrain tiles
2. `GroundDecor` — decals, cracks, grass tufts, small props
3. `GroundFX` — fire pools, plague clouds, blood/ash stains, explosion scorch
4. `Telegraph` — boss and enemy danger indicators (always above ground effects)
5. `Shadow` — actor ground shadows
6. `Pickups` — gems, coins, chests, consumables
7. `Actors` — player, enemies, bosses, projectiles; sorted by Y (lower on screen draws in front) using a custom transparency sort axis (0, 1, 0)
8. `AirFX` — slashes, impacts, explosions, auras
9. `Overhead` — damage numbers, boss nameplates, direction indicator

Effect rules: slashes are crisp vector arcs with a holy_white core fading to the weapon's accent; impacts are short (≤ 0.25 s) bursts of 4–8 vector shards; explosions use an expanding ring plus shards and a brief scorch decal; glows use a single additive material and a soft radial sprite. Late-game readability budget: at most ~120 simultaneous transient effects; damage numbers merge per target when they would overlap.

## 13. Source organisation and export

```
ArtSource/
  heroes/        hero_<id>.svg          (rig masters)
  enemies/       enemy_<id>.svg         (rig masters)
  bosses/        boss_<id>.svg          (rig masters)
  weapons/       wpn_<id>.svg           (held weapons, projectiles, thrown objects)
  vfx/           vfx_<id>.svg           (slashes, rings, shards, telegraph shapes)
  pickups/       pickup_<id>.svg        (gems, coins, chests)
  consumables/   item_<id>.svg
  icons/         icon_ability_<id>.svg, icon_ui_<id>.svg, icon_stat_<id>.svg
  ui/            ui_<id>.svg            (frames, ornaments, buttons, bars; 9-slice frames carry data-slice="l t r b")
  terrain/       ground_<id>.svg, prop_<id>.svg
  palette.json   (machine-readable copy of section 3)
Tools/ArtPipeline/
  svg-render.mjs         headless Chromium rasteriser (transparent PNG, no external refs)
  export_art.py          exports every manifest entry, crops rig parts, writes pivots, dilates edge colour
  asset_manifest.json    one entry per asset (id, source, exports, role, sizes, states, authorship, licence, status)
Assets/Game/Art/Generated/<category>/   runtime PNGs and rig JSON (never edit by hand; regenerate)
```

**Runtime export settings**

- PNG, RGBA, straight (non-premultiplied) alpha, sRGB. Fully transparent pixels receive the colour of the nearest opaque edge (colour dilation) so bilinear filtering never pulls in dark or white fringes.
- Export scale: 1× of the source canvas for world sprites (PPU 128). UI frames and icons export at 1× of their 128 px / 2× layout size.
- Rig parts are cropped to their visible bounds plus 4 px padding; the pivot (joint) is recomputed in the cropped image.
- Unity import: Sprite (Single), PPU 128, pivot from the rig JSON (or the asset's anchor), Mesh Type Tight, bilinear filtering, mipmaps on for world sprites (trilinear) and UI, Alpha Is Transparency on, max size equal to the export size, compression decided per atlas after an edge-quality check (see the asset manifest for the result).
- Sprite atlases per category with 8 px padding.

## 14. Review checklist (every asset)

- Reads at actual gameplay size and as an ink silhouette.
- Palette tokens only; light from upper left; correct line weights.
- No forbidden SVG features; validates and renders through `svg-render.mjs` with no warnings.
- Rigs: parts overlap at joints, pivots on joints, grip on hand, anchor at (½ w, ⅞ h).
- Export checked on a dark and a light background for halos, and while moving and scaling in the game.
