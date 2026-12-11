using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Projectiles;
using AshenOath.Utilities;
using UnityEngine;

namespace AshenOath.Bosses
{
    public enum TelegraphShape { Circle, Rect, Cone }

    /// <summary>Weak reference to a shown telegraph; invalid once it is hidden and recycled.</summary>
    public readonly struct TelegraphHandle
    {
        internal readonly Telegraph Telegraph;
        internal readonly int Generation;

        internal TelegraphHandle(Telegraph t)
        {
            Telegraph = t;
            Generation = t?.Generation ?? 0;
        }

        public bool IsValid => Telegraph != null && Telegraph.InUse && Telegraph.Generation == Generation && !Telegraph.Ending;
        internal Telegraph Live => IsValid ? Telegraph : null;
    }

    /// <summary>State of one danger indicator (three sprites: area fill, progress sweep, dashed outline).</summary>
    public sealed class Telegraph : IPoolable
    {
        public bool InUse { get; set; }
        public int Generation { get; set; }

        internal TelegraphShape Shape;
        internal Vector2 Origin;
        internal Vector2 Direction = Vector2.right;
        /// <summary>Radius (circle), length (rect) or range (cone).</summary>
        internal float Length;
        /// <summary>Width (rect) or spread in degrees (cone).</summary>
        internal float Width;
        internal float Duration;
        internal float Age;
        internal float Progress;
        internal bool Manual;
        internal bool Locked;
        internal Color Color;
        internal bool HasOwner;
        internal PoolHandle<EnemyUnit> Owner;
        internal bool Ending;
        internal bool Flash;
        internal float EndAge;
        internal float PulsePhase;
        internal float Spin;

        internal SpriteRenderer Base;
        internal SpriteRenderer Sweep;
        internal SpriteRenderer Outline;
    }

    /// <summary>
    /// Ground danger indicators for bosses and enemy area attacks (ART_BIBLE 3.3 and 12): real
    /// sprites on the Telegraph sorting layer, made of a faint full-area fill, a ~30% danger fill
    /// that grows or sweeps with the windup progress (time to impact), and a crisp light dashed
    /// outline that pulses faster as impact nears (and faster still once a direction is locked);
    /// circles also crawl their dashes. Meaning is carried by shape and motion, not only colour.
    /// Missing sprites fall back to procedural shapes (logged once). Runs on simulation time,
    /// so telegraphs freeze with the game. A telegraph with an owner disappears if the owner dies.
    /// </summary>
    public sealed class TelegraphSystem : IRunSystem, IRunView, IRunDisposable
    {
        public const float BaseAlpha = 0.12f;
        public const float FillAlpha = 0.30f;
        public const float OutlineAlpha = 0.95f;
        public const float FlashSeconds = 0.14f;
        public const float FadeSeconds = 0.08f;
        const float NativeConeHalfAngle = 30f;

        readonly RunContext _ctx;
        readonly ArtCatalog _art;
        readonly Transform _root;
        readonly ObjectPool<Telegraph> _pool;
        readonly List<Telegraph> _active = new List<Telegraph>(32);
        readonly List<Telegraph> _all = new List<Telegraph>(32);
        readonly Sprite[] _fill = new Sprite[3];
        readonly Sprite[] _outline = new Sprite[3];
        readonly bool[] _resolved = new bool[3];

        public int Order => SystemOrder.Vfx - 10;
        public int ActiveCount => _active.Count;

        public TelegraphSystem(RunContext ctx, Transform worldRoot, ArtCatalog art)
        {
            _ctx = ctx;
            _art = art;
            _root = new GameObject("Telegraphs").transform;
            _root.SetParent(worldRoot, false);
            _pool = new ObjectPool<Telegraph>(() => new Telegraph());
        }

        // Showing ------------------------------------------------------------------------------

        /// <param name="duration">Seconds to impact: the sweep fills automatically and the telegraph
        /// flashes and disappears at the end. 0 = manual (drive it with SetProgress and Hide).</param>
        public TelegraphHandle ShowCircle(Vector2 center, float radius, float duration, Team team = Team.Enemy,
                                          EnemyUnit owner = null)
            => Show(TelegraphShape.Circle, center, Vector2.right, radius, 0f, duration, team, owner);

        /// <summary>A lane from <paramref name="origin"/> along <paramref name="direction"/> (charges).</summary>
        public TelegraphHandle ShowRect(Vector2 origin, Vector2 direction, float length, float width, float duration,
                                        Team team = Team.Enemy, EnemyUnit owner = null)
            => Show(TelegraphShape.Rect, origin, direction, length, width, duration, team, owner);

        /// <summary>A cone with its apex at <paramref name="apex"/> (volleys).</summary>
        public TelegraphHandle ShowCone(Vector2 apex, Vector2 direction, float range, float spreadDegrees, float duration,
                                        Team team = Team.Enemy, EnemyUnit owner = null)
            => Show(TelegraphShape.Cone, apex, direction, range, spreadDegrees, duration, team, owner);

        TelegraphHandle Show(TelegraphShape shape, Vector2 origin, Vector2 direction, float length, float width,
                             float duration, Team team, EnemyUnit owner)
        {
            var t = _pool.Get();
            if (t.Base == null)
            {
                var mat = _art?.spriteMaterial;
                t.Base = CombatRender.Create(_root, "TelegraphArea", SortingLayers.Telegraph, 0, mat);
                t.Sweep = CombatRender.Create(_root, "TelegraphSweep", SortingLayers.Telegraph, 1, mat);
                t.Outline = CombatRender.Create(_root, "TelegraphOutline", SortingLayers.Telegraph, 2, mat);
                _all.Add(t);
            }
            ResolveSprites(shape);
            int s = (int)shape;
            t.Base.sprite = _fill[s];
            t.Sweep.sprite = _fill[s];
            t.Outline.sprite = _outline[s];

            t.Shape = shape;
            t.Origin = origin;
            t.Direction = CombatMath.Direction(direction, Vector2.right);
            t.Length = Mathf.Max(0.05f, length);
            t.Width = shape == TelegraphShape.Cone ? Mathf.Clamp(width, 2f, 170f) : Mathf.Max(0.05f, width);
            t.Duration = Mathf.Max(0f, duration);
            t.Manual = duration <= 0f;
            t.Age = 0f;
            t.Progress = 0f;
            t.Locked = false;
            t.Color = CombatColors.Telegraph(team);
            t.HasOwner = owner != null;
            t.Owner = owner != null ? new PoolHandle<EnemyUnit>(owner) : default;
            t.Ending = false;
            t.Flash = false;
            t.EndAge = 0f;
            t.PulsePhase = 0f;
            t.Spin = 0f;
            t.Base.gameObject.SetActive(true);
            t.Sweep.gameObject.SetActive(true);
            t.Outline.gameObject.SetActive(true);
            _active.Add(t);
            Layout(t);
            return new TelegraphHandle(t);
        }

        void ResolveSprites(TelegraphShape shape)
        {
            int s = (int)shape;
            if (_resolved[s]) return;
            _resolved[s] = true;
            switch (shape)
            {
                case TelegraphShape.Circle:
                    _fill[s] = FallbackSprites.Resolve(_art?.telegraphCircleFill, FallbackShape.Disc, "telegraphCircleFill");
                    _outline[s] = FallbackSprites.Resolve(_art?.telegraphCircle, FallbackShape.DashedRing, "telegraphCircle");
                    break;
                case TelegraphShape.Rect:
                    _fill[s] = FallbackSprites.Resolve(_art?.telegraphRectFill, FallbackShape.RectFill, "telegraphRectFill");
                    _outline[s] = FallbackSprites.Resolve(_art?.telegraphRect, FallbackShape.RectOutline, "telegraphRect");
                    break;
                default:
                    _fill[s] = FallbackSprites.Resolve(_art?.telegraphConeFill, FallbackShape.ConeFill, "telegraphConeFill");
                    _outline[s] = FallbackSprites.Resolve(_art?.telegraphCone, FallbackShape.ConeOutline, "telegraphCone");
                    break;
            }
        }

        // Control ------------------------------------------------------------------------------

        /// <summary>Re-aims a tracking telegraph (e.g. a charge lane following the player).</summary>
        public void Move(TelegraphHandle handle, Vector2 origin, Vector2 direction)
        {
            var t = handle.Live;
            if (t == null) return;
            t.Origin = origin;
            t.Direction = CombatMath.Direction(direction, t.Direction);
        }

        /// <summary>Sets the windup progress (0..1) and switches the telegraph to manual timing.</summary>
        public void SetProgress(TelegraphHandle handle, float progress01)
        {
            var t = handle.Live;
            if (t == null) return;
            t.Manual = true;
            t.Progress = Mathf.Clamp01(progress01);
        }

        /// <summary>Marks the direction as committed: the outline brightens and pulses faster.</summary>
        public void Lock(TelegraphHandle handle)
        {
            var t = handle.Live;
            if (t != null) t.Locked = true;
        }

        /// <summary>Removes the telegraph; <paramref name="flash"/> plays the short impact flash first.</summary>
        public void Hide(TelegraphHandle handle, bool flash = false)
        {
            var t = handle.Live;
            if (t == null) return;
            BeginEnd(t, flash);
        }

        static void BeginEnd(Telegraph t, bool flash)
        {
            if (t.Ending) return;
            t.Ending = true;
            t.Flash = flash;
            t.EndAge = 0f;
            if (flash) t.Progress = 1f;
        }

        // Simulation ---------------------------------------------------------------------------

        public void Tick(float dt)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var t = _active[i];
                if (t.Ending)
                {
                    t.EndAge += dt;
                    if (t.EndAge >= (t.Flash ? FlashSeconds : FadeSeconds)) Release(i);
                    continue;
                }

                t.Age += dt;
                if (t.HasOwner && (!t.Owner.IsValid || !t.Owner.Target.Alive))
                {
                    BeginEnd(t, false);
                    continue;
                }
                if (!t.Manual && t.Duration > 0f)
                {
                    t.Progress = Mathf.Clamp01(t.Age / t.Duration);
                    if (t.Age >= t.Duration) BeginEnd(t, true);
                }
                float frequency = t.Locked ? 9f : Mathf.Lerp(2.5f, 6.5f, t.Progress);
                t.PulsePhase += dt * frequency * Mathf.PI * 2f;
                if (t.PulsePhase > 1000f) t.PulsePhase -= 1000f;
                if (t.Shape == TelegraphShape.Circle) t.Spin += dt * (t.Locked ? 60f : 30f);
            }
        }

        void Release(int index)
        {
            var t = _active[index];
            int last = _active.Count - 1;
            _active[index] = _active[last];
            _active.RemoveAt(last);
            t.Base.gameObject.SetActive(false);
            t.Sweep.gameObject.SetActive(false);
            t.Outline.gameObject.SetActive(false);
            t.Owner = default;
            _pool.Release(t);
        }

        // Views --------------------------------------------------------------------------------

        public void SyncViews(float frameDelta)
        {
            for (int i = 0; i < _active.Count; i++) Layout(_active[i]);
        }

        void Layout(Telegraph t)
        {
            float fade = 1f, sweepAlpha = FillAlpha, outlineAlpha;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t.PulsePhase);
            if (t.Ending)
            {
                float k = Mathf.Clamp01(t.EndAge / (t.Flash ? FlashSeconds : FadeSeconds));
                fade = 1f - k;
                if (t.Flash) sweepAlpha = Mathf.Lerp(0.6f, 0f, k);
                else sweepAlpha *= fade;
                outlineAlpha = OutlineAlpha * fade;
            }
            else outlineAlpha = OutlineAlpha * (t.Locked ? 0.85f + 0.15f * pulse : 0.6f + 0.4f * pulse);

            Color c = t.Color;
            t.Base.color = new Color(c.r, c.g, c.b, BaseAlpha * fade);
            t.Sweep.color = new Color(c.r, c.g, c.b, sweepAlpha);
            Color border = Color.Lerp(CombatColors.TelegraphBorder, c, t.Locked ? 0.05f : 0.2f);
            border.a = outlineAlpha;
            t.Outline.color = border;

            float angle = CombatMath.Angle(t.Direction);
            float outlinePulse = t.Ending ? 1f : 1f + 0.025f * pulse;
            Place(t.Base, t, angle, 1f, 1f, 0f);
            float sweep = Mathf.Max(0f, t.Progress);
            bool showSweep = sweep > 0.001f;
            if (t.Sweep.gameObject.activeSelf != showSweep) t.Sweep.gameObject.SetActive(showSweep);
            if (showSweep) Place(t.Sweep, t, angle, sweep, 1f, 0f);
            Place(t.Outline, t, angle, 1f, outlinePulse, t.Spin);
        }

        /// <param name="lengthScale">Scales the radius / length / range (the sweep).</param>
        /// <param name="crossScale">Scales the circle diameter or the rect width (the outline pulse).</param>
        static void Place(SpriteRenderer sr, Telegraph t, float angle, float lengthScale, float crossScale, float spin)
        {
            var sprite = sr.sprite;
            if (sprite == null) return;
            var tr = sr.transform;
            var b = sprite.bounds;
            if (t.Shape != TelegraphShape.Rect && sr.drawMode != SpriteDrawMode.Simple) sr.drawMode = SpriteDrawMode.Simple;
            switch (t.Shape)
            {
                case TelegraphShape.Circle:
                    CombatRender.PlaceCircle(tr, sprite, t.Origin, 2f * t.Length * lengthScale * crossScale, spin);
                    break;
                case TelegraphShape.Rect:
                {
                    float length = t.Length * lengthScale;
                    float width = t.Width * crossScale;
                    if (sprite.border.sqrMagnitude > 0f)
                    {
                        // 9-slice lane: borders and dashes stay crisp however long the lane is
                        if (sr.drawMode != SpriteDrawMode.Sliced) sr.drawMode = SpriteDrawMode.Sliced;
                        sr.size = new Vector2(length, width);
                        Vector2 pivot01 = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
                        var rot = Quaternion.Euler(0f, 0f, angle);
                        Vector3 anchor = new Vector3(-pivot01.x * length, (0.5f - pivot01.y) * width, 0f);
                        tr.SetPositionAndRotation((Vector3)t.Origin - rot * anchor, rot);
                        tr.localScale = Vector3.one;
                        break;
                    }
                    if (sr.drawMode != SpriteDrawMode.Simple) sr.drawMode = SpriteDrawMode.Simple;
                    PlaceAnchored(tr, b, t.Origin, angle, length / Mathf.Max(1e-4f, b.size.x), width / Mathf.Max(1e-4f, b.size.y));
                    break;
                }
                default:
                {
                    // The sprites span a 60-degree cone; a y-scale maps the edges to the wanted spread.
                    float sx = t.Length * lengthScale / Mathf.Max(1e-4f, b.size.x);
                    float k = Mathf.Tan(t.Width * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(NativeConeHalfAngle * Mathf.Deg2Rad);
                    PlaceAnchored(tr, b, t.Origin, angle, sx, sx * k);
                    break;
                }
            }
        }

        /// <summary>Puts the sprite's left-edge midpoint on <paramref name="origin"/>, pointing along <paramref name="angle"/>.</summary>
        static void PlaceAnchored(Transform tr, Bounds b, Vector2 origin, float angle, float sx, float sy)
        {
            var rot = Quaternion.Euler(0f, 0f, angle);
            Vector3 anchor = new Vector3(b.min.x * sx, b.center.y * sy, 0f);
            tr.SetPositionAndRotation((Vector3)origin - rot * anchor, rot);
            tr.localScale = new Vector3(sx, sy, 1f);
        }

        public void DisposeRun()
        {
            foreach (var t in _all)
            {
                if (t.Base != null) Object.Destroy(t.Base.gameObject);
                if (t.Sweep != null) Object.Destroy(t.Sweep.gameObject);
                if (t.Outline != null) Object.Destroy(t.Outline.gameObject);
            }
            _all.Clear();
            _active.Clear();
            if (_root != null) Object.Destroy(_root.gameObject);
        }
    }
}
