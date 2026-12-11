using AshenOath.Core;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.Loot
{
    /// <summary>
    /// Small procedural sprites used only while the exported loot art is missing, so pickups and
    /// chests stay visible and readable during development. Created once, never saved.
    /// </summary>
    public static class FallbackSprites
    {
        const float Ppu = 128f;
        static Sprite _diamond, _disc, _chestClosed, _chestOpen;

        /// <summary>White rhombus (experience gems; tinted per tier).</summary>
        public static Sprite Diamond => _diamond != null ? _diamond : (_diamond = Build(40, 52, DiamondAlpha));

        /// <summary>White disc (coins and consumables; tinted).</summary>
        public static Sprite Disc => _disc != null ? _disc : (_disc = Build(44, 44, DiscAlpha));

        public static Sprite ChestClosed => _chestClosed != null ? _chestClosed : (_chestClosed = BuildChest(false));
        public static Sprite ChestOpen => _chestOpen != null ? _chestOpen : (_chestOpen = BuildChest(true));

        // Palette (ART_BIBLE.md): arcane_400, teal, sun_gold, eclipse_400, brass.
        static readonly Color[] GemColors =
        {
            new Color32(110, 200, 218, 255), new Color32(79, 181, 154, 255),
            new Color32(244, 213, 126, 255), new Color32(166, 139, 192, 255),
        };
        static readonly Color[] CoinColors =
        {
            new Color32(201, 140, 74, 255), new Color32(217, 164, 65, 255), new Color32(214, 214, 205, 255),
            new Color32(232, 184, 76, 255), new Color32(244, 213, 126, 255),
        };

        public static Color GemColor(int tier) => GemColors[Mathf.Clamp(tier, 0, GemColors.Length - 1)];
        public static Color CoinColor(int tier) => CoinColors[Mathf.Clamp(tier, 0, CoinColors.Length - 1)];

        public static Color ConsumableColor(ConsumableDefinition def)
        {
            if (def == null) return Color.white;
            switch (def.effect)
            {
                case ConsumableEffect.HealInstant: return new Color32(214, 86, 74, 255);
                case ConsumableEffect.HealOverTime: return new Color32(150, 40, 58, 255);
                case ConsumableEffect.Magnet: return new Color32(110, 200, 218, 255);
                default: return new Color32(226, 106, 44, 255);
            }
        }

        delegate float AlphaFn(float u, float v);

        static float DiamondAlpha(float u, float v)
        {
            float d = Mathf.Abs(u - 0.5f) * 2f + Mathf.Abs(v - 0.5f) * 2f;
            return Mathf.Clamp01((1f - d) * 14f);
        }

        static float DiscAlpha(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            return Mathf.Clamp01((1f - d) * 18f);
        }

        static Sprite Build(int w, int h, AlphaFn alpha)
        {
            var tex = NewTexture(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float a = alpha(u, v);
                // soft upper-left light so the placeholder still reads as a lit object
                float shade = Mathf.Lerp(0.78f, 1f, Mathf.Clamp01(1.2f - u + v * 0.6f));
                byte c = (byte)(255f * shade);
                px[y * w + x] = new Color32(c, c, c, (byte)(255f * a));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Finish(tex, new Vector2(0.5f, 0.5f));
        }

        static Sprite BuildChest(bool open)
        {
            const int w = 96, h = 84;
            var tex = NewTexture(w, h);
            var px = new Color32[w * h];
            var wood = new Color32(122, 78, 44, 255);
            var woodDark = new Color32(78, 49, 30, 255);
            var iron = new Color32(43, 38, 36, 255);
            var gold = new Color32(244, 213, 126, 255);
            var glow = new Color32(255, 236, 170, 255);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 c = new Color32(0, 0, 0, 0);
                bool body = x >= 6 && x < w - 6 && y >= 4 && y < 46;
                bool lid = !open && x >= 4 && x < w - 4 && y >= 44 && y < 70;
                bool openLid = open && x >= 10 && x < w - 10 && y >= 62 && y < 80;
                bool inside = open && x >= 10 && x < w - 10 && y >= 40 && y < 50;
                if (body) c = (y % 12 < 2) ? woodDark : wood;
                if (lid || openLid) c = (x % 18 < 2) ? woodDark : wood;
                if (inside) c = glow;
                bool band = (body || lid || openLid) && (Mathf.Abs(x - 24) < 3 || Mathf.Abs(x - (w - 24)) < 3);
                if (band) c = iron;
                bool rim = body && (x < 9 || x >= w - 9 || y < 7);
                if (rim) c = iron;
                bool lockPlate = !open && Mathf.Abs(x - w / 2) < 6 && y >= 36 && y < 52;
                if (lockPlate) c = gold;
                px[y * w + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Finish(tex, new Vector2(0.5f, 0.06f));
        }

        static Texture2D NewTexture(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
                name = "LootFallback",
            };
        }

        static Sprite Finish(Texture2D tex, Vector2 pivot)
        {
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, Ppu);
            s.hideFlags = HideFlags.DontSave;
            s.name = tex.name;
            return s;
        }
    }

    /// <summary>Null-safe sound playback through the persistent audio service.</summary>
    public static class LootSfx
    {
        public static void Play(AudioCue cue, Vector2 worldPosition)
        {
            if (cue == null) return;
            var root = GameRoot.Instance;
            if (root != null && root.Audio != null) root.Audio.Play(cue, worldPosition);
        }

        public static void PlayUi(AudioCue cue)
        {
            if (cue == null) return;
            var root = GameRoot.Instance;
            if (root != null && root.Audio != null) root.Audio.Play(cue);
        }
    }
}
