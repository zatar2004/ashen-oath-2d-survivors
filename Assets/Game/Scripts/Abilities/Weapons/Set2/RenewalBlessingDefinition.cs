using System.Collections.Generic;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.Abilities.Weapons.Set2
{
    /// <summary>
    /// Blessing of Renewal (reference Recovery): heals a flat amount every interval. The timer starts
    /// at zero, so the first heal comes one interval after the pick. The global Cooldown stat does
    /// not shorten it (reference: the recovery cooldown is a separate value type).
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Renewal Blessing")]
    public sealed class RenewalBlessingDefinition : AbilityDefinition
    {
        public LeveledFloat heal = new LeveledFloat(1f, 2f, 3f, 4f, 5f);
        [Tooltip("Seconds between heals.")]
        public LeveledFloat interval = new LeveledFloat(10f);
        public Sprite healSprite;
        public float healVisualWidth = 1.4f;
        public Color healTint = new Color(0f, 0f, 0f, 0f);

        void Reset() { kind = AbilityKind.Recovery; }

        public override AbilityInstance CreateInstance() => new RenewalBlessingInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Heal, heal.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Interval, interval.At(level), StatFormat.Seconds));
        }
    }

    public sealed class RenewalBlessingInstance : AbilityInstance
    {
        float _elapsed;
        bool _removed;

        RenewalBlessingDefinition Def => (RenewalBlessingDefinition)Definition;

        public override void Tick(float dt)
        {
            if (_removed) return;
            float interval = Mathf.Max(0.1f, Def.interval.At(Level));
            _elapsed += dt;
            if (_elapsed < interval) return;
            _elapsed -= interval;
            if (_elapsed > interval) _elapsed = 0f;   // never bank several heals after a long stall

            float healed = Ctx.Damage.HealPlayer(Def.heal.At(Level));
            if (healed > 0f)
            {
                HealVisuals.Play(Ctx, Def.healSprite, Def.healVisualWidth, Def.healTint);
                PlayActivate();
            }
        }

        public override void OnRemoved() { _removed = true; }
    }
}
