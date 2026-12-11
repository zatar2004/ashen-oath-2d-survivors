using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using UnityEngine;

namespace AshenOath.VFX
{
    /// <summary>
    /// Short-lived sprite effects (thrust streaks, slashes, impact shards, explosions, telegraph
    /// fills) on simulation time, so they freeze with the game. Pooled; a hard budget keeps
    /// late-game scenes readable and cheap.
    /// </summary>
    public sealed class VfxService : IRunSystem, IRunView, IRunDisposable
    {
        public const int Budget = 160;

        sealed class Fx
        {
            public SpriteRenderer Renderer;
            public Transform Transform;
            public float Age;
            public float Life;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public Color Color;
            public FadeCurve Fade;
            public Vector2 Velocity;
            public float Spin;
            public bool Active;
        }

        public enum FadeCurve { Linear, LateFade, Pulse }

        readonly RunContext _ctx;
        readonly Transform _root;
        readonly ArtCatalog _art;
        readonly List<Fx> _active = new List<Fx>(Budget);
        readonly Stack<Fx> _free = new Stack<Fx>();

        public int Order => SystemOrder.Vfx;
        public int ActiveCount => _active.Count;

        public VfxService(RunContext ctx, Transform root, ArtCatalog art)
        {
            _ctx = ctx;
            _root = root;
            _art = art;
        }

        Fx Rent(Sprite sprite, string layer, bool additive)
        {
            if (_active.Count >= Budget)
            {
                // Recycle the oldest effect instead of exceeding the budget.
                var oldest = _active[0];
                _active.RemoveAt(0);
                oldest.Active = false;
                _free.Push(oldest);
            }
            Fx fx;
            if (_free.Count > 0) fx = _free.Pop();
            else
            {
                var go = new GameObject("Fx");
                go.transform.SetParent(_root, false);
                fx = new Fx { Renderer = go.AddComponent<SpriteRenderer>(), Transform = go.transform };
            }
            fx.Renderer.sprite = sprite;
            fx.Renderer.sortingLayerName = layer;
            fx.Renderer.sortingOrder = 0;
            var mat = additive ? _art.additiveMaterial : _art.spriteMaterial;
            if (mat != null) fx.Renderer.sharedMaterial = mat;
            fx.Renderer.gameObject.SetActive(true);
            fx.Age = 0f;
            fx.Velocity = Vector2.zero;
            fx.Spin = 0f;
            fx.Active = true;
            _active.Add(fx);
            return fx;
        }

        /// <summary>A sprite anchored at origin, stretched along ±x (thrusts, beams).</summary>
        public void SpawnStretch(Sprite sprite, Vector2 origin, float side, float scaleX, float scaleY, float life)
        {
            var fx = Rent(sprite, SortingLayers.AirFX, false);
            fx.Transform.position = origin;
            fx.Transform.rotation = Quaternion.identity;
            fx.StartScale = new Vector3(side * scaleX * 0.55f, scaleY * 0.8f, 1f);
            fx.EndScale = new Vector3(side * scaleX, scaleY, 1f);
            fx.Life = life;
            fx.Color = Color.white;
            fx.Fade = FadeCurve.LateFade;
        }

        /// <summary>A sprite at a point with rotation, scaling from start to end while fading.</summary>
        public void Spawn(Sprite sprite, Vector2 position, float angleDegrees, float startScale, float endScale,
                          float life, Color color, string layer = SortingLayers.AirFX, bool additive = false,
                          FadeCurve fade = FadeCurve.Linear, Vector2 velocity = default, float spin = 0f)
        {
            if (sprite == null) return;
            var fx = Rent(sprite, layer, additive);
            fx.Transform.position = position;
            fx.Transform.rotation = Quaternion.Euler(0f, 0f, angleDegrees);
            fx.StartScale = Vector3.one * startScale;
            fx.EndScale = Vector3.one * endScale;
            fx.Life = Mathf.Max(0.02f, life);
            fx.Color = color;
            fx.Fade = fade;
            fx.Velocity = velocity;
            fx.Spin = spin;
        }

        /// <summary>A small burst of shards (impacts).</summary>
        public void Burst(Vector2 position, Color color, int count, float speed, float life, float scale = 0.35f)
        {
            if (_art.impactSpark == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = _ctx.Rng.OnUnitCircle();
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                Spawn(_art.impactSpark, position, angle, scale, scale * 0.4f, life * _ctx.Rng.Range(0.7f, 1.1f), color,
                      SortingLayers.AirFX, false, FadeCurve.Linear, dir * speed * _ctx.Rng.Range(0.6f, 1.2f));
            }
        }

        public void Tick(float dt)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var fx = _active[i];
                fx.Age += dt;
                if (fx.Age >= fx.Life)
                {
                    fx.Active = false;
                    fx.Renderer.gameObject.SetActive(false);
                    _active.RemoveAt(i);
                    _free.Push(fx);
                    continue;
                }
                if (fx.Velocity != Vector2.zero)
                {
                    fx.Transform.position += (Vector3)(fx.Velocity * dt);
                    fx.Velocity *= Mathf.Exp(-6f * dt);
                }
                if (fx.Spin != 0f) fx.Transform.Rotate(0f, 0f, fx.Spin * dt);
            }
        }

        public void SyncViews(float frameDelta)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                var fx = _active[i];
                float t = Mathf.Clamp01(fx.Age / fx.Life);
                float eased = 1f - (1f - t) * (1f - t);
                fx.Transform.localScale = Vector3.LerpUnclamped(fx.StartScale, fx.EndScale, eased);
                float a;
                switch (fx.Fade)
                {
                    case FadeCurve.LateFade: a = t < 0.45f ? 1f : 1f - (t - 0.45f) / 0.55f; break;
                    case FadeCurve.Pulse: a = Mathf.Sin(t * Mathf.PI); break;
                    default: a = 1f - t; break;
                }
                var c = fx.Color;
                c.a *= Mathf.Clamp01(a);
                fx.Renderer.color = c;
            }
        }

        public void DisposeRun()
        {
            foreach (var fx in _active) if (fx.Renderer != null) Object.Destroy(fx.Renderer.gameObject);
            foreach (var fx in _free) if (fx.Renderer != null) Object.Destroy(fx.Renderer.gameObject);
            _active.Clear();
            _free.Clear();
        }
    }
}
