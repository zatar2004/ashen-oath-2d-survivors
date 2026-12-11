using System.Collections.Generic;
using UnityEngine;

namespace AshenOath.VFX
{
    /// <summary>
    /// Floating combat numbers drawn with TextMesh (numbers only, so no shaping is needed).
    /// Pooled and capped; when the cap is reached the oldest number is reused. Hits on the same
    /// target (or at the same spot) while its last number is still young merge into that number,
    /// which re-pops and keeps rising, so dense late-game fights show one readable value per target.
    /// </summary>
    public sealed class DamageNumbers
    {
        sealed class Entry
        {
            public TextMesh Text;
            public MeshRenderer Renderer;
            public Vector3 Start;
            public float Age;
            public float Life;
            public Color Color;
            public float Drift;
            public float PopAge;
            public float Value;
            public object Owner;
            public Kind Kind;
        }

        enum Kind { Enemy, Kill, Player, Heal }

        /// <summary>A number accepts merges for this many seconds after it appeared.</summary>
        const float MergeWindow = 0.3f;
        const float RiseTime = 0.7f;
        const float FadeTime = 0.28f;
        const float MergeDistance = 0.5f;

        static readonly Color EnemyColor = new Color(1f, 0.97f, 0.9f);
        static readonly Color KillColor = new Color(0.96f, 0.84f, 0.49f);
        static readonly Color PlayerColor = new Color(0.88f, 0.27f, 0.23f);
        static readonly Color HealColor = new Color(0.56f, 0.82f, 0.48f);

        readonly Transform _root;
        readonly int _max;
        readonly List<Entry> _active = new List<Entry>();
        readonly Stack<Entry> _free = new Stack<Entry>();
        readonly Font _font;

        public DamageNumbers(Transform parent, int max)
        {
            var go = new GameObject("DamageNumbers");
            go.transform.SetParent(parent, false);
            _root = go.transform;
            _max = Mathf.Max(8, max);
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        Entry Rent()
        {
            if (_active.Count >= _max)
            {
                var oldest = _active[0];
                _active.RemoveAt(0);
                return oldest;
            }
            if (_free.Count > 0) return _free.Pop();
            var go = new GameObject("Num");
            go.transform.SetParent(_root, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 48;
            tm.characterSize = 0.06f;
            tm.fontStyle = FontStyle.Bold;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _font.material;
            mr.sortingLayerName = "Overhead";
            return new Entry { Text = tm, Renderer = mr };
        }

        public void Show(Vector2 at, float amount, bool kill, bool isPlayer = false, object owner = null)
        {
            var kind = isPlayer ? Kind.Player : (kill ? Kind.Kill : Kind.Enemy);
            var merged = FindMergeTarget(at, owner, kind);
            if (merged != null)
            {
                merged.Value += amount;
                if (kind == Kind.Kill) merged.Kind = Kind.Kill;
                Restyle(merged);
                merged.PopAge = 0f;
                merged.Life = Mathf.Max(merged.Life, merged.Age + 0.5f);
                return;
            }
            var e = Rent();
            e.Value = amount;
            e.Kind = kind;
            e.Owner = owner;
            Restyle(e);
            Begin(e, at, 0.7f);
        }

        public void ShowHeal(Vector2 at, float amount)
        {
            var merged = FindMergeTarget(at, null, Kind.Heal);
            if (merged != null)
            {
                merged.Value += amount;
                Restyle(merged);
                merged.PopAge = 0f;
                merged.Life = Mathf.Max(merged.Life, merged.Age + 0.5f);
                return;
            }
            var e = Rent();
            e.Value = amount;
            e.Kind = Kind.Heal;
            e.Owner = null;
            Restyle(e);
            Begin(e, at, 0.8f);
        }

        Entry FindMergeTarget(Vector2 at, object owner, Kind kind)
        {
            bool heal = kind == Kind.Heal;
            Entry best = null;
            float bestDist = MergeDistance * MergeDistance;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                if (e.Age > MergeWindow) continue;
                if ((e.Kind == Kind.Heal) != heal || (e.Kind == Kind.Player) != (kind == Kind.Player)) continue;
                if (owner != null && ReferenceEquals(e.Owner, owner)) return e;
                float d = ((Vector2)e.Start - at).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = e; }
            }
            return best;
        }

        static void Restyle(Entry e)
        {
            int value = Mathf.Max(1, Mathf.RoundToInt(e.Value));
            switch (e.Kind)
            {
                case Kind.Heal:
                    e.Text.text = "+" + value;
                    e.Color = HealColor;
                    e.Text.characterSize = 0.06f;
                    break;
                case Kind.Player:
                    e.Text.text = value.ToString();
                    e.Color = PlayerColor;
                    e.Text.characterSize = 0.07f;
                    break;
                default:
                    e.Text.text = value.ToString();
                    bool kill = e.Kind == Kind.Kill;
                    e.Color = kill ? KillColor : EnemyColor;
                    // Merged totals grow slightly so big combined hits still stand out.
                    float grow = Mathf.Clamp(Mathf.Log10(Mathf.Max(1f, e.Value)) * 0.004f, 0f, 0.012f);
                    e.Text.characterSize = (kill ? 0.065f : 0.055f) + grow;
                    break;
            }
        }

        void Begin(Entry e, Vector2 at, float life)
        {
            e.Start = new Vector3(at.x + Random.Range(-0.15f, 0.15f), at.y, 0f);
            e.Age = 0f;
            e.PopAge = 0f;
            e.Life = life;
            e.Drift = Random.Range(-0.25f, 0.25f);
            e.Text.gameObject.SetActive(true);
            _active.Add(e);
        }

        /// <summary>Hides every number (e.g. when the setting is switched off mid-run).</summary>
        public void Clear()
        {
            foreach (var e in _active)
            {
                e.Text.gameObject.SetActive(false);
                e.Owner = null;
                _free.Push(e);
            }
            _active.Clear();
        }

        public int ActiveCount => _active.Count;

        public void Tick(float dt)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                e.Age += dt;
                e.PopAge += dt;
                if (e.Age < e.Life) continue;
                e.Text.gameObject.SetActive(false);
                e.Owner = null;
                _active.RemoveAt(i);
                _free.Push(e);
            }
        }

        public void Sync()
        {
            foreach (var e in _active)
            {
                // Absolute-time rise and fade, so merges can extend a number's life without jumps.
                float t = Mathf.Clamp01(e.Age / RiseTime);
                float rise = 0.55f * (1f - (1f - t) * (1f - t));
                e.Text.transform.position = e.Start + new Vector3(e.Drift * t, rise, 0f);
                const float popTime = 0.1f;
                float pop = e.PopAge < popTime ? Mathf.Lerp(1.3f, 1f, e.PopAge / popTime) : 1f;
                e.Text.transform.localScale = Vector3.one * pop;
                var c = e.Color;
                float remaining = e.Life - e.Age;
                c.a = remaining >= FadeTime ? 1f : Mathf.Clamp01(remaining / FadeTime);
                e.Text.color = c;
            }
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root.gameObject);
            _active.Clear();
            _free.Clear();
        }
    }
}
