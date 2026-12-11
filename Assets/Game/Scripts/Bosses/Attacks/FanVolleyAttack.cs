using AshenOath.Animation;
using AshenOath.Enemies;
using AshenOath.Enemies.Brains;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Bosses
{
    /// <summary>
    /// Fan volley: a cone telegraph (apex at the boss, spread = <c>spreadDegrees</c>, length = the
    /// bolts' reach) tracks the player and locks at <c>lockDirectionAt</c>; at the end of the windup
    /// <c>projectileCount</c> bolts fly symmetrically across the cone (reference defect B8 fixed).
    /// With several <c>volleys</c>, each later volley re-aims with its own telegraph over
    /// <c>volleyInterval</c>. The boss stands still while aiming so the cone stays truthful.
    /// </summary>
    public sealed class FanVolleyAttack : BossAttackBehaviour
    {
        public FanVolleyAttack(BossServices services) : base(services) { }

        static float Reach(EnemyUnit e, Data.BossAttack a)
        {
            var spec = a.projectile;
            float reach = spec != null ? spec.speed * spec.lifetime + spec.radius : 6f;
            return Mathf.Max(1f, reach + e.BodyRadius * 0.7f);
        }

        public override void Begin(BossRuntime rt)
        {
            rt.Count = 0;
            rt.Unit.View?.SetAttackStyle(AttackStyle.Swing);
            StartAim(rt, rt.Attack.windup);
        }

        void StartAim(BossRuntime rt, float duration)
        {
            var e = rt.Unit;
            var a = rt.Attack;
            rt.Locked = false;
            rt.Direction = DirectionToPlayer(e, new Vector2(e.FacingSign, 0f));
            rt.Enter(BossPhase.Windup, Mathf.Max(0.15f, duration));
            rt.Telegraph = S.Telegraphs?.ShowCone(e.Position, rt.Direction, Reach(e, a), a.spreadDegrees, 0f, Team.Enemy, e) ?? default;
        }

        public override bool Tick(BossRuntime rt, float dt)
        {
            var e = rt.Unit;
            var a = rt.Attack;
            if (rt.Phase == BossPhase.Recovery) return TickRecovery(rt, AttackPose.Contact);

            float p = rt.Progress;
            if (!rt.Locked)
            {
                rt.Direction = DirectionToPlayer(e, rt.Direction);
                if (p >= a.lockDirectionAt)
                {
                    rt.Locked = true;
                    S.Telegraphs?.Lock(rt.Telegraph);
                }
            }
            S.Telegraphs?.Move(rt.Telegraph, e.Position, rt.Direction);
            S.Telegraphs?.SetProgress(rt.Telegraph, p);
            Anticipate(e, rt.Direction, p);

            if (rt.PhaseTime < rt.PhaseDuration) return false;

            S.Telegraphs?.Hide(rt.Telegraph, flash: true);
            rt.Telegraph = default;
            Fire(rt, e, a);
            rt.Count++;
            if (rt.Count < Mathf.Max(1, a.volleys)) StartAim(rt, a.volleyInterval);
            else rt.Enter(BossPhase.Recovery, a.recovery);
            return false;
        }

        void Fire(BossRuntime rt, EnemyUnit e, Data.BossAttack a)
        {
            var projectiles = S.Projectiles;
            if (projectiles == null) return;
            int n = Mathf.Max(1, a.projectileCount);
            float spread = Mathf.Max(0f, a.spreadDegrees);
            for (int i = 0; i < n; i++)
            {
                float angle = n == 1 ? 0f : -spread * 0.5f + spread * i / (n - 1);
                Vector2 dir = CombatMath.Rotate(rt.Direction, angle);
                projectiles.Spawn(BossProjectile(e, a.projectile, dir));
            }
            PlayAttackSound(rt);
        }
    }
}
