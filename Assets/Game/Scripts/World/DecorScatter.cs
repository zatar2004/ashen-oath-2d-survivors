using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using UnityEngine;

namespace AshenOath.World
{
    /// <summary>
    /// Deterministic, chunked set dressing (ART_BIBLE section 10). The world is divided into
    /// 8 x 8 unit chunks; each chunk's contents come from a hash of its coordinates and the run
    /// seed, so revisiting an area shows the same layout. Only chunks around the camera exist and
    /// their renderers are pooled.
    ///   small decor (tufts, pebbles):         3-6 per 10 x 10 units, sorting layer GroundDecor
    ///   medium decor (bones, cracks, stains): 1-2 per 10 x 10 units, sorting layer GroundDecor
    ///   large props (banners, masonry, ...):  ~0.3 per 10 x 10 units, sorting layer Actors (y-sorted)
    /// Props are purely visual (no colliders) and never appear near the run start. Banners sway.
    /// </summary>
    public sealed class DecorScatter : MonoBehaviour
    {
        const float ChunkSize = 8f;
        const float AreaScale = ChunkSize * ChunkSize / 100f;   // chunk area relative to 10 x 10
        const float SmallPer100 = 4.5f;
        const float MediumPer100 = 1.5f;
        const float PropsPer100 = 0.3f;
        const float StartClearRadius = 4.5f;

        struct Sway
        {
            public Transform Transform;
            public float Phase;
            public float Amplitude;
            public float Speed;
        }

        sealed class Chunk
        {
            public readonly List<SpriteRenderer> Renderers = new List<SpriteRenderer>();
            public readonly List<Sway> Sways = new List<Sway>();
        }

        /// <summary>Small deterministic generator (xorshift32) seeded from the chunk hash.</summary>
        struct ChunkRng
        {
            uint _s;
            public ChunkRng(uint seed) { _s = seed == 0 ? 0x9E3779B9u : seed; }
            public uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
            public float Value() => (Next() & 0xFFFFFF) / 16777216f;
            public float Range(float a, float b) => a + (b - a) * Value();
            public int Index(int count) => count <= 0 ? 0 : (int)(Next() % (uint)count);
        }

        readonly Dictionary<long, Chunk> _chunks = new Dictionary<long, Chunk>();
        readonly Stack<SpriteRenderer> _pool = new Stack<SpriteRenderer>();
        readonly List<long> _scratch = new List<long>();
        readonly List<Sprite> _small = new List<Sprite>();
        readonly List<Sprite> _medium = new List<Sprite>();
        readonly List<Sprite> _props = new List<Sprite>();

        CameraRig _camera;
        Material _material;
        uint _seed;
        bool _hasStart;
        Vector2 _start;
        RectInt _range = new RectInt(int.MinValue, int.MinValue, 0, 0);

        public void Init(ArtCatalog art, CameraRig camera)
        {
            _camera = camera;
            _material = art.spriteMaterial;
            _seed = (uint)System.Environment.TickCount * 2654435761u + 1u;
            if (art.groundDecor != null)
                foreach (var s in art.groundDecor)
                {
                    if (s == null) continue;
                    (IsMedium(s.name) ? _medium : _small).Add(s);
                }
            if (art.props != null)
                foreach (var s in art.props) if (s != null) _props.Add(s);
            if (_small.Count == 0 && _medium.Count == 0 && _props.Count == 0) enabled = false;
        }

        static bool IsMedium(string name)
        {
            name = name.ToLowerInvariant();
            return name.Contains("bone") || name.Contains("skull") || name.Contains("crack") || name.Contains("stain")
                   || name.Contains("stone") || name.Contains("scorch") || name.Contains("rubble");
        }

        static bool IsFlatDecal(string name)
        {
            name = name.ToLowerInvariant();
            return name.Contains("crack") || name.Contains("stain") || name.Contains("scorch");
        }

        static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

        void LateUpdate()
        {
            if (_camera == null) return;
            if (!_hasStart)
            {
                // First frame of the run: the camera has just been snapped onto the player.
                _start = _camera.ViewCenter;
                _hasStart = true;
            }

            Vector2 c = _camera.ViewCenter;
            Vector2 half = _camera.HalfExtents + new Vector2(2f, 3f);   // margin for tall props
            int x0 = Mathf.FloorToInt((c.x - half.x) / ChunkSize), x1 = Mathf.FloorToInt((c.x + half.x) / ChunkSize);
            int y0 = Mathf.FloorToInt((c.y - half.y) / ChunkSize), y1 = Mathf.FloorToInt((c.y + half.y) / ChunkSize);
            var range = new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            if (!range.Equals(_range))
            {
                _range = range;
                Refresh(range);
            }
            AnimateSway();
        }

        void Refresh(RectInt range)
        {
            // Release chunks that left the range (one chunk of hysteresis avoids churn at borders).
            _scratch.Clear();
            foreach (var kv in _chunks)
            {
                int cx = (int)(kv.Key >> 32), cy = (int)(uint)(kv.Key & 0xFFFFFFFF);
                if (cx < range.xMin - 1 || cx > range.xMax || cy < range.yMin - 1 || cy > range.yMax) _scratch.Add(kv.Key);
            }
            foreach (var key in _scratch)
            {
                var chunk = _chunks[key];
                foreach (var r in chunk.Renderers) Release(r);
                _chunks.Remove(key);
            }

            for (int y = range.yMin; y < range.yMax; y++)
                for (int x = range.xMin; x < range.xMax; x++)
                {
                    long key = Key(x, y);
                    if (!_chunks.ContainsKey(key)) _chunks[key] = Populate(x, y);
                }
        }

        Chunk Populate(int cx, int cy)
        {
            var chunk = new Chunk();
            uint h = (uint)cx * 73856093u ^ (uint)cy * 19349663u ^ _seed;
            h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
            var rng = new ChunkRng(h);
            Vector2 origin = new Vector2(cx * ChunkSize, cy * ChunkSize);

            int small = Count(ref rng, SmallPer100 * AreaScale);
            for (int i = 0; i < small && _small.Count > 0; i++)
                AddDecor(chunk, ref rng, _small[rng.Index(_small.Count)], origin);

            int medium = Count(ref rng, MediumPer100 * AreaScale);
            for (int i = 0; i < medium && _medium.Count > 0; i++)
                AddDecor(chunk, ref rng, _medium[rng.Index(_medium.Count)], origin);

            int props = Count(ref rng, PropsPer100 * AreaScale);
            for (int i = 0; i < props && _props.Count > 0; i++)
            {
                var sprite = _props[rng.Index(_props.Count)];
                Vector2 p = origin + new Vector2(rng.Range(0.8f, ChunkSize - 0.8f), rng.Range(0.8f, ChunkSize - 0.8f));
                if (_hasStart && (p - _start).sqrMagnitude < StartClearRadius * StartClearRadius) continue;
                var r = Rent(sprite, SortingLayers.Actors, 0);
                r.transform.position = new Vector3(p.x, p.y, 0f);
                r.transform.rotation = Quaternion.identity;
                float s = rng.Range(0.9f, 1.08f);
                r.transform.localScale = new Vector3(s, s, 1f);
                r.flipX = rng.Value() < 0.5f;
                float v = rng.Range(0.88f, 0.97f);
                r.color = new Color(v, v * 0.98f, v * 0.95f, 1f);
                chunk.Renderers.Add(r);
                if (sprite.name.ToLowerInvariant().Contains("banner"))
                    chunk.Sways.Add(new Sway { Transform = r.transform, Phase = rng.Range(0f, 6.283f), Amplitude = rng.Range(1.8f, 3f), Speed = rng.Range(1.1f, 1.6f) });
            }
            return chunk;
        }

        static int Count(ref ChunkRng rng, float mean)
        {
            // floor(mean + u): integer counts whose average is exactly the mean.
            return Mathf.FloorToInt(mean + rng.Value());
        }

        void AddDecor(Chunk chunk, ref ChunkRng rng, Sprite sprite, Vector2 origin)
        {
            Vector2 p = origin + new Vector2(rng.Range(0f, ChunkSize), rng.Range(0f, ChunkSize));
            var r = Rent(sprite, SortingLayers.GroundDecor, rng.Index(8));
            r.transform.position = new Vector3(p.x, p.y, 0f);
            float angle = IsFlatDecal(sprite.name) ? rng.Range(0f, 360f) : rng.Range(-6f, 6f);
            r.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            float s = rng.Range(0.82f, 1.15f);
            r.transform.localScale = new Vector3(s, s, 1f);
            r.flipX = rng.Value() < 0.5f;
            // Low contrast: slightly darkened, desaturated toward earth, a little transparent.
            float v = rng.Range(0.8f, 0.94f);
            r.color = new Color(v, v * rng.Range(0.96f, 1f), v * rng.Range(0.9f, 0.96f), rng.Range(0.82f, 0.95f));
            chunk.Renderers.Add(r);
        }

        SpriteRenderer Rent(Sprite sprite, string layer, int order)
        {
            SpriteRenderer r;
            if (_pool.Count > 0) r = _pool.Pop();
            else
            {
                var go = new GameObject("Decor");
                go.transform.SetParent(transform, false);
                r = go.AddComponent<SpriteRenderer>();
                if (_material != null) r.sharedMaterial = _material;
            }
            r.sprite = sprite;
            r.sortingLayerName = layer;
            r.sortingOrder = order;
            r.gameObject.SetActive(true);
            return r;
        }

        void Release(SpriteRenderer r)
        {
            if (r == null) return;
            r.gameObject.SetActive(false);
            _pool.Push(r);
        }

        void AnimateSway()
        {
            float t = Time.time;
            foreach (var kv in _chunks)
            {
                var sways = kv.Value.Sways;
                for (int i = 0; i < sways.Count; i++)
                {
                    var s = sways[i];
                    float a = Mathf.Sin(t * s.Speed + s.Phase) * s.Amplitude + Mathf.Sin(t * s.Speed * 2.3f + s.Phase * 1.7f) * s.Amplitude * 0.25f;
                    s.Transform.localRotation = Quaternion.Euler(0f, 0f, a);
                }
            }
        }
    }
}
