# Ashen Oath – The Last Vigil

A 2D **survivors-like** action game made in **Unity 6**. Hold the line in a ruined medieval borderland during an eclipse: your weapons fire on their own, the hordes keep growing, and after ten minutes the final boss arrives.

![Ashen Oath logo](Docs/Marketing/Logo/logo_full.png)

![Horde](Docs/Marketing/Screenshots/01_horde.png)

| Level up | Boss |
|---|---|
| ![Level up](Docs/Marketing/Screenshots/02_level_up.png) | ![Eclipse Regent](Docs/Marketing/Screenshots/04_eclipse_regent.png) |
| ![Greek fire](Docs/Marketing/Screenshots/06_greek_fire.png) | ![Victory](Docs/Marketing/Screenshots/07_victory.png) |

## Play it

Download the latest Windows build from the **[Releases](../../releases)** page, unzip it and run `AshenOath.exe`. The trailer is attached to the release as well.

## Features

- 10-minute runs in an endless arena, with a miniboss at 5:00 and the final boss at 10:00
- 3 heroes, 22 abilities (weapons and passives) and level-up cards with rarities
- 6 enemy types in 4 behaviour families, plus 2 bosses with telegraphed attacks
- Chests, consumables and a 4-slot inventory
- Coins that carry over between runs to unlock heroes and permanent upgrades
- Articulated, procedurally animated characters (idle, walk, attacks, hit and death)
- English UI on a localization system built for right-to-left languages such as Arabic (translations can be added as JSON tables)
- Saves that survive crashes (atomic writes with a backup)

## How it was made

This game is my project. I designed it and directed every part of it through **prompt engineering** with an AI coding assistant (Claude Code), which wrote the code and the content pipelines to my specification.

- **Art:** every sprite, rig, icon, tile and UI frame was made for this game as vector (SVG) sources in [`ArtSource/`](ArtSource), rendered by the in-repo pipeline in [`Tools/ArtPipeline/`](Tools/ArtPipeline). Style rules: [`ART_BIBLE.md`](ART_BIBLE.md).
- **Audio:** all music and sound effects are generated procedurally by [`Tools/Audio/`](Tools/Audio).
- **Code and data:** original. Design and decisions: [`GAME_SPEC.md`](GAME_SPEC.md), progress: [`IMPLEMENTATION_STATUS.md`](IMPLEMENTATION_STATUS.md).

No third-party art or audio packs are used. Fonts and references are listed below.

## Credits

| What | Source | License |
|---|---|---|
| Almarai font | The Almarai Project Authors | SIL OFL 1.1 |
| Bodoni Moda font | The Bodoni Moda Project Authors | SIL OFL 1.1 |
| Gameplay reference (structure only, no assets) | VampireSurvivorsClone by Matthias Broske | MIT |
| Engine | Unity 6, URP, Input System, UI Toolkit | Unity terms |

Font files and license text: [`Assets/Game/Fonts/`](Assets/Game/Fonts). Full details: [`ASSET_CREDITS.md`](ASSET_CREDITS.md).

## Building from source

1. Install **Unity 6000.6.0f1** with Unity Hub.
2. Open this folder as a project.
3. Build with **Ashen Oath → Build → Windows x64** (output goes to `Builds/Windows/`).

Optional: rebuild art with `Tools/ArtPipeline` (Node + Python) and audio with `python Tools/Audio/make_audio.py`.

---

### بالعربي

**Ashen Oath** لعبة أكشن 2D من نوع survivors معمولة بـ Unity 6: بتصمد بوجه موجات أعداء بتزيد، والأسلحة بتضرب لحالها، وبعد عشر دقايق بيطلع الزعيم الأخير.

اللعبة مشروعي، أنا صممتها ووجّهت كل جزء فيها عن طريق **هندسة البرومبت** مع مساعد برمجة بالذكاء الاصطناعي (Claude Code). الرسومات والموسيقى معمولين خصيصاً للعبة (رسومات SVG وصوت مولَّد بالكود)، وما في باكات جاهزة من حدا تاني. الخطوط مفتوحة المصدر (OFL) ومذكورة فوق.

للعب: حمّل الملف من صفحة **Releases**، فك الضغط، وشغّل `AshenOath.exe`.
