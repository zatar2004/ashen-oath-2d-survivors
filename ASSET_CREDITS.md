# Ashen Oath - Asset Credits

## Original content (made for this project)

- **Art:** every sprite, rig part, icon, portrait, terrain tile, decoration, prop, VFX sprite and UI
  frame was authored for Ashen Oath as vector sources under `ArtSource/` and exported with the
  in-repo pipeline (`Tools/`) into `Assets/Game/Art/Generated/`. Style rules: `ART_BIBLE.md`.
- **Audio:** all music and sound effects were made for the project with the in-repo audio pipeline.
- **Shaders:** `Assets/Game/Shaders/` (SpriteFlash, SpriteAdditive, GroundBlend) are original.
- **Code and data:** original, see `GAME_SPEC.md` and `IMPLEMENTATION_STATUS.md`.

## Fonts (SIL Open Font License 1.1)

Files and full license text: `Assets/Game/Fonts/` and `Assets/Game/Fonts/OFL.txt`.

| Font | Use | Copyright | License |
|---|---|---|---|
| Almarai (Regular, Bold, ExtraBold) | UI body text, labels, numbers | The Almarai Project Authors (designed by Boutros) | SIL OFL 1.1 |
| Bodoni Moda (variable, opsz/wght) | UI titles and headings | The Bodoni Moda Project Authors | SIL OFL 1.1 |

The fonts are bundled unmodified; they are not sold separately.

## Reference project (no assets reused)

- **VampireSurvivorsClone** by Matthias Broske (MIT License) was consulted only as a reference for
  general survivors-like gameplay structure. No code, art, audio or other assets from it are used
  in Ashen Oath.

## Engine and packages

- Unity 6 (6000.6.0f1) and the Universal Render Pipeline (URP), Input System and UI Toolkit,
  used under the Unity Terms of Service / Unity Companion License.
- Damage numbers use Unity's built-in `LegacyRuntime.ttf` resource.
