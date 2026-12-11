using AshenOath.Animation;
using AshenOath.Enemies;
using AshenOath.Enemies.Brains;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Bosses
{
    /// <summary>
    /// Bullet hell (optional, kept out of the default loadouts): a circle telegraph around the boss
    /// during the windup, then for <c>duration</c> seconds <c>arms</c> evenly spaced streams of the
    /// <c>projectile</c> rotate at <c>rotationSpeed</c> degrees per second, one shot per arm every
    /// <c>fireInterval</c>. The boss stands still. (The reference wired a throwable prefab here and
    /// would have crashed - defect L2; this version fires real projectiles.)
    /// </summary>
    public sealed class BulletHellAttack : BossAttackBehaviour
    {
        public BulletHellAttack(BossServices services) : base(services) { }

        public override void Begin(BossRuntime rt)
        {
            var e = rt.Unit;
            var a = rt.Attack;
            rt.Direction = DirectionToPlayer(e, new Vector2(e.FacingSign, 0f));
            rt.Angle = CombatMath.Angle(rt.Direction);
            rt.Timer = 0f;
            e.View?.SetAttackStyle(AttackStyle.Swing);
            rt.Enter(BossPhase.Windup, a.windup);
            var spec = a.projectile;
            float reach = spec != null ? Mathf.Min(spec.speed * spec.lifetime, 6f) : 4f;
            rt.Telegraph = S.Telegraphs?.ShowCircle(e.Position, Mathf.Max(e.BodyRadius + 1f, reach), 0f, Team.Enemy, e) ?? default;
        }

        public override bool Tick(BossRuntime rt, float dt)
        {
            var e = rt.Unit;
            var a = rt.Attack;
            switch (rt.Phase)
            {
                case BossPhase.Windup:
                    S.Telegraphs?.Move(rt.Telegraph, e.Position, Vector2.right);
                    S.Telegraphs?.SetProgress(rt.Telegraph, rt.Progress);
                    Anticipate(e, rt.Direction, rt.Progress);
                    if (rt.PhaseTime >= rt.PhaseDuration)
                    {
                        S.Telegraphs?.Hide(rt.Telegraph, flash: true);
                        rt.Telegraph = default;
                        rt.Timer = 0f;
                        rt.Enter(BossPhase.Execute, a.duration);
                        PlayAttackSound(rt);
                    }
                    return false;

                case BossPhase.Execute:
                {
                    e.MoveVelocity = Vector2.zero;
                    rt.Angle += a.rotationSpeed * dt;
                    rt.Timer -= dt;
                    int guard = 0;
                    while (rt.Timer <= 0f && guard++ < 4)
                    {
                        rt.Timer += Mathf.Max(0.03f, a.fireInterval);
                        FireArms(e, a, rt.Angle);
                    }
                    AttackPose.Hold(e, AttackPose.FollowThrough);
                    if (rt.PhaseTime >= rt.PhaseDuration) rt.Enter(BossPhase.Recovery, a.recovery);
                    return false;
                }

                default:
                    return TickRecovery(rt, AttackPose.FollowThrough);
            }
        }

        void FireArms(EnemyUnit e, Data.BossAttack a, float angle)
        {
            var projectiles = S.Projectiles;
            if (projectiles == null) return;
            int arms = Mathf.Max(1, a.arms);
            for (int i = 0; i < arms; i++)
            {
                Vector2 dir = CombatMath.FromAngle(angle + 360f * i / arms);
                projectiles.Spawn(BossProjectile(e, a.projectile, dir));
            }
        }
    }
}
