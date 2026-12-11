using System;
using System.Collections.Generic;
using AshenOath.Combat;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.Abilities.Weapons.Set2
{
    /// <summary>
    /// Sanguine Seal (reference Lifesteal): every valid hit by a player ability rolls a chance to heal
    /// a flat amount. Only hits that removed health from a living enemy count (DamageResult.Applied
    /// &gt; 0, which the DamageService guarantees only for living targets), so corpses and overkill
    /// never proc it (reference bugs 5, 6, 12 do not apply).
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Sanguine Seal")]
    public sealed class SanguineSealDefinition : AbilityDefinition
    {
        public LeveledFloat heal = new LeveledFloat(1f, 2f, 3f, 4f, 5f);
        [Tooltip("Chance per valid hit (0-1).")]
        public LeveledFloat chance = new LeveledFloat(0.025f, 0.025f, 0.05f, 0.05f, 0.1f);
        [Tooltip("Minimum seconds between heal effects (presentation only; every proc still heals).")]
        public float visualThrottle = 0.25f;
        public Sprite healSprite;
        public float healVisualWidth = 1.1f;
        public Color healTint = new Color(1f, 0.45f, 0.45f, 0.9f);

        void Reset() { kind = AbilityKind.Recovery; }

        public override AbilityInstance CreateInstance() => new SanguineSealInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Chance, chance.At(level), StatFormat.Percent));
            lines.Add(new StatLine(StatKeys.Heal, heal.At(level), StatFormat.Number));
        }
    }

    public sealed class SanguineSealInstance : AbilityInstance
    {
        Action<DamageResult> _handler;
        float _visualCooldown;

        SanguineSealDefinition Def => (SanguineSealDefinition)Definition;

        protected override void OnAcquired()
        {
            _handler = OnDamageDealt;
            Ctx.DamageDealt += _handler;
        }

        public override void Tick(float dt)
        {
            if (_visualCooldown > 0f) _visualCooldown -= dt;
        }

        void OnDamageDealt(DamageResult result)
        {
            if (_handler == null) return;
            if (result.Applied <= 0f || result.Source == null) return;
            if (result.Source.Definition == null || result.Source.Definition.kind == AbilityKind.Passive) return;
            var p = Ctx.Player;
            if (p == null || !p.Alive) return;
            if (!Ctx.Rng.Chance(Def.chance.At(Level))) return;

            float healed = Ctx.Damage.HealPlayer(Def.heal.At(Level));
            if (healed > 0f && _visualCooldown <= 0f)
            {
                _visualCooldown = Mathf.Max(0f, Def.visualThrottle);
                HealVisuals.Play(Ctx, Def.healSprite, Def.healVisualWidth, Def.healTint);
            }
        }

        public override void OnRemoved()
        {
            if (_handler != null && Ctx != null) Ctx.DamageDealt -= _handler;
            _handler = null;
        }
    }
}
