using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Projectiles;
using AshenOath.Utilities;
using UnityEngine;

namespace AshenOath.Abilities.Weapons
{
    /// <summary>
    /// Warding Grimoire (reference "Axe" orbiter / BookAbility): spinning grimoires circle the hero
    /// and strike every enemy they touch, pushing it outward.
    /// <para>Design decisions (differences from the reference):</para>
    /// <list type="bullet">
    /// <item>Reference defect fixed: its radius upgrade and AOE+ were never read (orbit hard-coded to 1).
    /// Here the orbit radius comes from <see cref="orbitRadius"/> at the current level × the global area
    /// multiplier, and the books' contact size scales with the area multiplier too.</item>
    /// <item>The reference only hit on trigger entry. Contact is tested every step instead, with a
    /// per-book, per-enemy re-hit interval, so an enemy pinned against a book is struck again after
    /// <see cref="rehitInterval"/> rather than never (or every frame).</item>
    /// <item>Book count = level count + PlayerStats.ExtraProjectiles, re-read every step so a new Quiver
    /// level adds a book at once; books stay evenly spaced.</item>
    /// <item>Base orbit 2.5 units = the reference's effective 1.0 unit × 2.49, growing ~10 % per level
    /// as its (dead) radius upgrade intended.</item>
    /// </list>
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Warding Grimoire")]
    public sealed class WardingGrimoireDefinition : AbilityDefinition
    {
        public LeveledFloat damage = new LeveledFloat(10f, 15f, 20f, 25f, 50f);
        [Tooltip("Books in orbit (before extra projectiles).")]
        public LeveledInt count = new LeveledInt(1, 2, 3, 4, 5);
        [Tooltip("Orbit radius around the hero's feet in units (× global area).")]
        public LeveledFloat orbitRadius = new LeveledFloat(2.5f, 2.75f, 3f, 3.3f, 3.6f);
        [Tooltip("Orbit speed in radians per second.")]
        public LeveledFloat orbitSpeed = new LeveledFloat(2f, 2.2f, 2.42f, 2.662f, 2.928f);
        public LeveledFloat knockback = new LeveledFloat(7f, 7.7f, 8.47f, 9.32f, 10.25f);
        [Tooltip("A book cannot strike the same enemy again within this many seconds.")]
        public LeveledFloat rehitInterval = new LeveledFloat(0.6f);
        [Tooltip("Contact radius of one book in units (reference 0.221 × 2.49; × global area).")]
        public float hitRadius = 0.55f;

        [Header("Presentation")]
        public Sprite bookSprite;
        [Tooltip("Drawn width of one book in units (× global area).")]
        public float bookWidth = 0.7f;
        [Tooltip("Visual spin of each book in degrees per second (reference 400°/s ≈ 4 rad/s shown).")]
        public float spinDegreesPerSecond = 400f;
        public float hoverHeight = 0.45f;

        public override AbilityInstance CreateInstance() => new WardingGrimoireInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Damage, damage.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Amount, count.At(level), StatFormat.Count));
            lines.Add(new StatLine(Set1StatKeys.OrbitRadius, orbitRadius.At(level), StatFormat.Units));
            lines.Add(new StatLine(StatKeys.Orbit, orbitSpeed.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Knockback, knockback.At(level), StatFormat.Number));
            lines.Add(new StatLine(Set1StatKeys.RehitInterval, rehitInterval.At(level), StatFormat.Seconds));
        }
    }

    public sealed class WardingGrimoireInstance : AbilityInstance
    {
        struct RehitRecord
        {
            public PoolHandle<EnemyUnit> Enemy;
            public int Book;
            public float Until;
        }

        readonly List<SpriteRenderer> _books = new List<SpriteRenderer>(8);
        readonly List<RehitRecord> _cooldowns = new List<RehitRecord>(64);
        readonly List<EnemyUnit> _query = new List<EnemyUnit>(32);
        float _phase;   // radians; the reference orbit starts at the top and runs clockwise
        float _spin;
        float _time;

        WardingGrimoireDefinition Def => (WardingGrimoireDefinition)Definition;

        public override void Tick(float dt)
        {
            var p = Ctx.Player;
            _time += dt;
            _phase += Def.orbitSpeed.At(Level) * dt;
            if (_phase > Mathf.PI * 2f) _phase -= Mathf.PI * 2f;
            _spin = Mathf.Repeat(_spin + Def.spinDegreesPerSecond * dt, 360f);

            int n = ProjectileCount(Def.count.At(Level));
            float area = Ctx.PlayerStats.AreaMultiplier;
            float radius = Area(Def.orbitRadius.At(Level));
            float hitRadius = Def.hitRadius * area;
            float dmg = Damage(Def.damage.At(Level));
            float kb = Def.knockback.At(Level);
            float rehit = Mathf.Max(0.05f, Def.rehitInterval.At(Level));

            PruneCooldowns();
            EnsureBooks(n);

            for (int i = 0; i < n; i++)
            {
                float a = _phase + Mathf.PI * 2f * i / n;
                Vector2 pos = p.Position + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radius;

                _query.Clear();
                Ctx.Enemies.QueryCircle(pos, hitRadius + Set1Fx.QueryMargin, _query);
                for (int k = 0; k < _query.Count; k++)
                {
                    var e = _query[k];
                    if (!e.Alive) continue;
                    float reach = hitRadius + e.HurtRadius;
                    if ((e.Position - pos).sqrMagnitude > reach * reach) continue;
                    if (OnCooldown(e, i)) continue;
                    _cooldowns.Add(new RehitRecord { Enemy = new PoolHandle<EnemyUnit>(e), Book = i, Until = _time + rehit });
                    Vector2 push = e.Position - p.Position;
                    if (push.sqrMagnitude < 1e-6f) push = pos - p.Position;
                    Hit(e, dmg, push, kb);
                }

                PlaceBook(_books[i], pos, area, i);
            }
        }

        bool OnCooldown(EnemyUnit e, int book)
        {
            for (int i = 0; i < _cooldowns.Count; i++)
            {
                var c = _cooldowns[i];
                if (c.Book == book && c.Enemy.Target == e && c.Enemy.Generation == e.Generation) return true;
            }
            return false;
        }

        void PruneCooldowns()
        {
            for (int i = _cooldowns.Count - 1; i >= 0; i--)
            {
                var c = _cooldowns[i];
                if (c.Until <= _time || !c.Enemy.IsValid || !c.Enemy.Target.Alive)
                {
                    int last = _cooldowns.Count - 1;
                    _cooldowns[i] = _cooldowns[last];
                    _cooldowns.RemoveAt(last);
                }
            }
        }

        /// <summary>Keeps exactly <paramref name="n"/> visible books; extra renderers are hidden for reuse.</summary>
        void EnsureBooks(int n)
        {
            while (_books.Count < n)
            {
                var sr = Set1Fx.CreateRenderer(Ctx, "WardingGrimoire", 1);
                sr.sprite = FallbackSprites.Resolve(Def.bookSprite, FallbackShape.Disc, "warding grimoire book");
                sr.color = Def.bookSprite != null ? Color.white : new Color(0.55f, 0.75f, 1f, 1f);
                _books.Add(sr);
            }
            for (int i = 0; i < _books.Count; i++)
            {
                bool on = i < n;
                if (_books[i].gameObject.activeSelf != on) _books[i].gameObject.SetActive(on);
            }
        }

        void PlaceBook(SpriteRenderer sr, Vector2 ground, float area, int index)
        {
            float s = CombatRender.ScaleForWidth(sr.sprite, Def.bookWidth * area);
            var t = sr.transform;
            float bob = Mathf.Sin(_time * 4f + index * 1.3f) * 0.05f;
            t.SetPositionAndRotation(ground + new Vector2(0f, Def.hoverHeight + bob), Quaternion.Euler(0f, 0f, _spin + index * 37f));
            t.localScale = new Vector3(s, s, 1f);
        }

        public override void OnRemoved()
        {
            Set1Fx.DestroyAll(_books);
            _cooldowns.Clear();
        }
    }
}
