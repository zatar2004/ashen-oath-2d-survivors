using AshenOath.Animation;
using AshenOath.Enemies;
using AshenOath.Enemies.Brains;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Bosses
{
    /// <summary>
    /// Flask barrage: after an anticipation pose the boss lobs <c>flaskCount</c> flasks in quick
    /// succession - the first at the player, the rest scattered within <c>flaskScatter</c> of them.
    /// Each landing point shows a circle telegraph that fills over <c>flaskFlightTime</c>; on landing
    /// a flask deals <c>flaskDamage</c> within <c>flaskRadius</c> and bursts into a ring of
    /// <c>fragments</c> (the <c>fragment</c> projectile). The flask visual uses <c>projectile.sprite</c>.
    /// </summary>
    public sealed class FlaskBarrageAttack : BossAttackBehaviour
    {
        public const float ThrowInterval = 0.16f;
        public const float ArcHeight = 2.4f;

        public FlaskBarrageAttack(BossServices services) : base(services) { }

        public override void Begin(BossRuntime rt)
        {
            rt.Count = 0;
            rt.Timer = 0f;
            rt.Direction = DirectionToPlayer(rt.Unit, new Vector2(rt.Unit.FacingSign, 0f));
            rt.Unit.View?.SetAttackStyle(AttackStyle.Throw);
            rt.Enter(BossPhase.Windup, rt.Attack.windup);
        }

        public override bool Tick(BossRuntime rt, float dt)
        {
            var e = rt.Unit;
            var a = rt.Attack;
            switch (rt.Phase)
            {
                case BossPhase.Windup:
                    rt.Direction = DirectionToPlayer(e, rt.Direction);
                    Anticipate(e, rt.Direction, rt.Progress);
                    if (rt.PhaseTime >= rt.PhaseDuration)
                    {
                        rt.Timer = 0f;
                        rt.Enter(BossPhase.Execute, ThrowInterval * Mathf.Max(1, a.flaskCount) + 1f);
                        PlayAttackSound(rt);
                    }
                    return false;

                case BossPhase.Execute:
                {
                    e.MoveVelocity = Vector2.zero;
                    int total = Mathf.Max(1, a.flaskCount);
                    rt.Timer -= dt;
                    if (rt.Timer <= 0f && rt.Count < total)
                    {
                        ThrowFlask(rt, e, a, rt.Count);
                        rt.Count++;
                        rt.Timer += ThrowInterval;
                    }
                    BrainMotion.Face(e, Ctx.Player.Position);
                    // one throwing motion per flask: contact at each release, easing toward follow-through
                    float sub = Mathf.Clamp01(1f - rt.Timer / ThrowInterval);
                    AttackPose.Hold(e, Mathf.Lerp(AttackPose.Contact, AttackPose.FollowThrough, sub));
                    if ((rt.Count >= total && rt.Timer <= 0f) || rt.PhaseTime >= rt.PhaseDuration)
                        rt.Enter(BossPhase.Recovery, a.recovery);
                    return false;
                }

                default:
                    return TickRecovery(rt, AttackPose.FollowThrough);
            }
        }

        void ThrowFlask(BossRuntime rt, EnemyUnit e, Data.BossAttack a, int index)
        {
            var thrown = S.Thrown;
            if (thrown == null) return;
            var player = Ctx.Player;
            Vector2 target = player.Position;
            if (index > 0) target += Ctx.Rng.InsideUnitCircle() * Mathf.Max(0f, a.flaskScatter);
            Vector2 dir = CombatMath.Direction(target - e.Position, rt.Direction);
            var spec = a.projectile;
            float spin = spec != null && Mathf.Abs(spec.spinDegreesPerSecond) > 0.01f ? spec.spinDegreesPerSecond : 360f;

            thrown.Throw(new ThrownParams
            {
                Team = Team.Enemy,
                From = e.Position + dir * (e.BodyRadius * 0.6f),
                To = target,
                StartHeight = e.AimHeight + 0.4f,
                FlightTime = a.flaskFlightTime,
                ArcHeight = ArcHeight,
                Sprite = spec?.sprite,
                VisualScale = spec != null ? spec.visualScale : 1f,
                SpinDegreesPerSecond = dir.x >= 0f ? -spin : spin,
                ShowMarker = true,
                MarkerRadius = a.flaskRadius,
                ImpactDamage = a.flaskDamage,
                ImpactRadius = a.flaskRadius,
                FragmentCount = Mathf.Max(0, a.fragments),
                FragmentSpec = a.fragment,
                FragmentAngleOffset = Ctx.Rng.Range(0f, 360f),
                FragmentHeight = 0.35f,
                LandSound = spec?.hitSound,
            });
        }
    }
}
