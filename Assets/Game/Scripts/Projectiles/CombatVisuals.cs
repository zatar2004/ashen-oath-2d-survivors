using System.Collections.Generic;
using UnityEngine;

namespace AshenOath.Projectiles
{
    /// <summary>Colour language for combat effects (ART_BIBLE section 3.3).</summary>
    public static class CombatColors
    {
        /// <summary>danger_500-like telegraph red; always paired with shape, dash pattern and motion.</summary>
        public static readonly Color Danger = new Color(0.88f, 0.27f, 0.23f, 1f);
        /// <summary>Crisp light border for danger zones.</summary>
        public static readonly Color TelegraphBorder = new Color(1f, 0.9f, 0.86f, 1f);
        /// <summary>Warm telegraph for the player's own delayed areas (never red, never green).</summary>
        public static readonly Color PlayerTelegraph = new Color(0.96f, 0.72f, 0.35f, 1f);

        /// <summary>Placeholder tints, used only when an exported sprite is missing.</summary>
        public static readonly Color EnemyProjectile = new Color(0.65f, 0.45f, 0.94f, 1f);   // eclipse violet
        public static readonly Color PlayerProjectile = new Color(0.96f, 0.84f, 0.49f, 1f);  // sun gold
        public static readonly Color EnemyThrown = new Color(0.49f, 0.67f, 0.31f, 1f);       // corruption green
        public static readonly Color EnemyHazard = new Color(0.58f, 0.22f, 0.91f, 0.5f);     // gravity disk
        public static readonly Color PlayerHazard = new Color(0.89f, 0.42f, 0.17f, 0.5f);    // ember
        public static readonly Color EnemyImpact = new Color(0.75f, 0.55f, 1f, 1f);
        public static readonly Color PlayerImpact = new Color(1f, 0.95f, 0.8f, 1f);

        public static Color ProjectileFallback(Team team) => team == Team.Enemy ? EnemyProjectile : PlayerProjectile;
        public static Color HazardFallback(Team team) => team == Team.Enemy ? EnemyHazard : PlayerHazard;
        public static Color Impact(Team team) => team == Team.Enemy ? EnemyImpact : PlayerImpact;
        public static Color Telegraph(Team team) => team == Team.Enemy ? Danger : PlayerTelegraph;
    }

    public enum FallbackShape { Disc, DashedRing, RectFill, RectOutline, ConeFill, ConeOutline, Bolt, Crescent }

    /// <summary>
    /// Procedural white placeholder sprites, used when an exported sprite is missing so the game
    /// stays readable before (or without) the art. Each missing asset is logged once.
    /// Conventions match the exported art: circles are centred (2 units across at scale 1); rect
    /// and cone sprites are anchored on their left edge, vertically centred, and point along +x;
    /// the cone spans 60 degrees.
    /// </summary>
    public static class FallbackSprites
    {
        static readonly Dictionary<FallbackShape, Sprite> Cache = new Dictionary<FallbackShape, Sprite>();
        static readonly HashSet<string> Logged = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Logged.Clear();

        /// <summary>Returns <paramref name="authored"/>, or a placeholder (logging once per <paramref name="what"/>).</summary>
        public static Sprite Resolve(Sprite authored, FallbackShape fallback, string what)
        {
            if (authored != null) return authored;
            if (Logged.Add(what))
                Debug.LogWarning($"[Combat] No sprite for '{what}'; using a procedural placeholder.");
            return Get(fallback);
        }

        public static Sprite Get(FallbackShape shape)
        {
            if (Cache.TryGetValue(shape, out var s) && s != null) return s;
            s = Build(shape);
            Cache[shape] = s;
            return s;
        }

        static Sprite Build(FallbackShape shape)
        {
            switch (shape)
            {
                case FallbackShape.Disc: return Make("fallback_disc", 128, 128, new Vector2(0.5f, 0.5f), 64f, Disc);
                case FallbackShape.DashedRing: return Make("fallback_ring", 128, 128, new Vector2(0.5f, 0.5f), 64f, DashedRing);
                case FallbackShape.RectFill: return Make("fallback_rect_fill", 128, 64, new Vector2(0f, 0.5f), 64f, RectFill);
                case FallbackShape.RectOutline: return Make("fallback_rect", 128, 64, new Vector2(0f, 0.5f), 64f, RectOutline);
                case FallbackShape.ConeFill: return Make("fallback_cone_fill", 128, 128, new Vector2(0f, 0.5f), 64f, ConeFill);
                case FallbackShape.ConeOutline: return Make("fallback_cone", 128, 128, new Vector2(0f, 0.5f), 64f, ConeOutline);
                case FallbackShape.Bolt: return Make("fallback_bolt", 64, 16, new Vector2(0.5f, 0.5f), 128f, Bolt);
                default: return Make("fallback_crescent", 64, 64, new Vector2(0.5f, 0.5f), 128f, Crescent);
            }
        }

        delegate float AlphaFn(float x, float y, int w, int h);

        static Sprite Make(string name, int w, int h, Vector2 pivot, float ppu, AlphaFn alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f, w, h));
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        // Alpha functions (pixel-centre coordinates, 1-pixel anti-aliased edges) -------------------

        static float Edge(float signedInside) => Mathf.Clamp01(signedInside + 0.5f);

        static float Dash(float t, int dashes, float duty = 0.6f)
        {
            float f = t * dashes;
            return f - Mathf.Floor(f) < duty ? 1f : 0f;
        }

        static float Disc(float x, float y, int w, int h)
        {
            float r = w * 0.5f - 1f;
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.5f, h * 0.5f));
            return Edge(r - d);
        }

        static float DashedRing(float x, float y, int w, int h)
        {
            Vector2 p = new Vector2(x - w * 0.5f, y - h * 0.5f);
            float rOuter = w * 0.5f - 1f;
            const float thickness = 5f;
            float d = p.magnitude;
            float band = Mathf.Min(Edge(rOuter - d), Edge(d - (rOuter - thickness)));
            float angle01 = (Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f)) + 0.5f;
            return band * Dash(angle01, 24);
        }

        static float RectFill(float x, float y, int w, int h)
        {
            return Mathf.Min(Edge(x), Edge(w - x), Edge(y), Edge(h - y));
        }

        static float RectOutline(float x, float y, int w, int h)
        {
            const float t = 4f;
            float inside = Mathf.Min(Edge(x), Edge(w - x), Edge(y), Edge(h - y));
            float inner = Mathf.Min(Edge(x - t), Edge(w - t - x), Edge(y - t), Edge(h - t - y));
            float border = Mathf.Clamp01(inside - inner);
            // dash along the perimeter
            float perimeter = 2f * (w + h);
            float s;
            if (y < t) s = x;
            else if (x > w - t) s = w + y;
            else if (y > h - t) s = w + h + (w - x);
            else s = 2f * w + h + (h - y);
            return border * Dash(s / perimeter, 22);
        }

        const float ConeHalfAngle = 30f * Mathf.Deg2Rad;

        static float ConeFill(float x, float y, int w, int h)
        {
            Vector2 p = new Vector2(x, y - h * 0.5f);
            float r = w - 1f;
            float radial = Edge(r - p.magnitude);
            // signed distance to the cone's straight edges
            float side = (Mathf.Tan(ConeHalfAngle) * p.x - Mathf.Abs(p.y)) * Mathf.Cos(ConeHalfAngle);
            return Mathf.Min(radial, Edge(side));
        }

        static float ConeOutline(float x, float y, int w, int h)
        {
            const float t = 4f;
            Vector2 p = new Vector2(x, y - h * 0.5f);
            float r = w - 1f;
            float d = p.magnitude;
            float side = (Mathf.Tan(ConeHalfAngle) * p.x - Mathf.Abs(p.y)) * Mathf.Cos(ConeHalfAngle);
            float inside = Mathf.Min(Edge(r - d), Edge(side));
            float inner = Mathf.Min(Edge(r - t - d), Edge(side - t));
            float border = Mathf.Clamp01(inside - inner);
            bool onArc = r - d < t + 0.5f;
            float s = onArc ? Mathf.Atan2(p.y, p.x) / (2f * ConeHalfAngle) + 0.5f : d / r;
            return border * Dash(s, onArc ? 8 : 10);
        }

        static float Bolt(float x, float y, int w, int h)
        {
            // capsule along x with a pointed head on the right
            float r = h * 0.5f - 1f;
            float cx = Mathf.Clamp(x, r + 1f, w - r - 1f);
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, h * 0.5f));
            float body = Edge(r - d);
            float taper = Mathf.Clamp01(0.35f + 0.65f * x / w);
            return body * taper;
        }

        static float Crescent(float x, float y, int w, int h)
        {
            Vector2 c = new Vector2(w * 0.5f, h * 0.5f);
            float r = w * 0.5f - 1f;
            float outer = Edge(r - Vector2.Distance(new Vector2(x, y), c));
            float cut = Edge(Vector2.Distance(new Vector2(x, y), c + new Vector2(r * 0.45f, r * 0.2f)) - r * 0.8f);
            return Mathf.Min(outer, cut);
        }
    }

    /// <summary>Creates the sprite renderers used by combat systems (shared material and layer setup).</summary>
    public static class CombatRender
    {
        public static SpriteRenderer Create(Transform parent, string name, string sortingLayer, int order, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = order;
            if (material != null) sr.sharedMaterial = material;
            go.SetActive(false);
            return sr;
        }

        /// <summary>Uniform scale that makes the sprite's width equal <paramref name="worldWidth"/>.</summary>
        public static float ScaleForWidth(Sprite sprite, float worldWidth)
        {
            if (sprite == null) return 1f;
            float native = sprite.bounds.size.x;
            return native > 1e-4f ? worldWidth / native : 1f;
        }

        /// <summary>Places a sprite so the centre of its bounds sits on <paramref name="center"/> with the given diameter.</summary>
        public static void PlaceCircle(Transform t, Sprite sprite, Vector2 center, float diameter, float angleDegrees)
        {
            if (sprite == null) return;
            var b = sprite.bounds;
            float sx = b.size.x > 1e-4f ? diameter / b.size.x : 1f;
            float sy = b.size.y > 1e-4f ? diameter / b.size.y : 1f;
            var rot = Quaternion.Euler(0f, 0f, angleDegrees);
            Vector3 local = new Vector3(b.center.x * sx, b.center.y * sy, 0f);
            t.SetPositionAndRotation((Vector3)center - rot * local, rot);
            t.localScale = new Vector3(sx, sy, 1f);
        }
    }
}
