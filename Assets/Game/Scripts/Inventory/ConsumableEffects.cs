using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Loot;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Inventory
{
    /// <summary>
    /// Applies consumable effects. Healing goes through DamageService.HealPlayer; the bomb damages
    /// every living enemy inside the camera view through DamageService, so statistics count only
    /// the damage actually applied. Heal-over-time potions run in parallel on simulation time.
    /// </summary>
    public sealed class ConsumableEffects
    {
        struct HealOverTime
        {
            public float Rate;
            public float Remaining;
        }

        static readonly Color BombColor = new Color32(246, 184, 90, 255);
        static readonly Color MagnetColor = new Color32(110, 200, 218, 255);
        static readonly Color HealColor = new Color32(214, 86, 74, 255);
        const float BombKnockback = 3f;

        readonly RunContext _ctx;
        readonly List<HealOverTime> _heals = new List<HealOverTime>(4);
        readonly List<EnemyUnit> _targets = new List<EnemyUnit>(128);

        public int ActiveHealOverTime => _heals.Count;

        public ConsumableEffects(RunContext ctx) { _ctx = ctx; }

        public void Apply(ConsumableDefinition def)
        {
            if (def == null) return;
            var player = _ctx.Player;
            switch (def.effect)
            {
                case ConsumableEffect.HealInstant:
                    _ctx.Damage.HealPlayer(def.amount);
                    Flash(HealColor, 1.4f);
                    break;
                case ConsumableEffect.HealOverTime:
                    if (def.duration <= 0f) _ctx.Damage.HealPlayer(def.amount);
                    else if (def.amount > 0f) _heals.Add(new HealOverTime { Rate = def.amount / def.duration, Remaining = def.duration });
                    Flash(HealColor, 1.2f);
                    break;
                case ConsumableEffect.Magnet:
                    _ctx.Get<PickupSystem>()?.MagnetizeAll(def.duration);
                    Flash(MagnetColor, 4f);
                    break;
                case ConsumableEffect.Bomb:
                    Detonate(def.amount, player != null ? player.Position : Vector2.zero);
                    break;
            }
        }

        void Detonate(float damage, Vector2 origin)
        {
            _targets.Clear();
            Rect view = _ctx.Camera != null ? _ctx.Camera.ViewRect : new Rect(origin - new Vector2(11f, 6.25f), new Vector2(22f, 12.5f));
            _ctx.Enemies?.CollectVisible(view, _targets);
            for (int i = 0; i < _targets.Count; i++)
            {
                var e = _targets[i];
                Vector2 dir = e.Position - origin;
                _ctx.Damage.DamageEnemy(e, damage, null, dir, BombKnockback);
            }
            _targets.Clear();

            var vfx = _ctx.Get<VfxService>();
            var art = _ctx.Config != null ? _ctx.Config.art : null;
            if (vfx != null && art != null)
            {
                vfx.Spawn(art.explosionRing, origin + new Vector2(0f, 0.4f), 0f, 0.6f, Mathf.Max(view.width, view.height) * 0.6f,
                          0.55f, BombColor, SortingLayers.AirFX, additive: true);
                vfx.Spawn(art.glow, origin + new Vector2(0f, 0.4f), 0f, 2f, 9f, 0.4f, new Color(1f, 0.96f, 0.87f, 0.85f),
                          SortingLayers.AirFX, additive: true, fade: VfxService.FadeCurve.Pulse);
                vfx.Burst(origin + new Vector2(0f, 0.5f), BombColor, 10, 7f, 0.35f, 0.5f);
            }
            _ctx.Camera?.AddShake(0.7f);
        }

        void Flash(Color color, float size)
        {
            var vfx = _ctx.Get<VfxService>();
            var art = _ctx.Config != null ? _ctx.Config.art : null;
            if (vfx == null || art == null || _ctx.Player == null) return;
            vfx.Spawn(art.glow, _ctx.Player.Position + new Vector2(0f, 0.6f), 0f, size * 0.3f, size, 0.45f,
                      new Color(color.r, color.g, color.b, 0.8f), SortingLayers.AirFX, additive: true, fade: VfxService.FadeCurve.Pulse);
        }

        public void Tick(float dt)
        {
            for (int i = _heals.Count - 1; i >= 0; i--)
            {
                var h = _heals[i];
                float step = Mathf.Min(dt, h.Remaining);
                if (step > 0f) _ctx.Damage.HealPlayer(h.Rate * step);
                h.Remaining -= dt;
                if (h.Remaining <= 0f) _heals.RemoveAt(i);
                else _heals[i] = h;
            }
        }

        public void Clear()
        {
            _heals.Clear();
            _targets.Clear();
        }
    }
}
