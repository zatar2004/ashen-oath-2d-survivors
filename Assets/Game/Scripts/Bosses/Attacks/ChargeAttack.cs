using AshenOath.Animation;
using AshenOath.Enemies;
using AshenOath.Enemies.Brains;
using AshenOath.Projectiles;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Bosses
{
    /// <summary>
    /// Charge: during the windup a lane telegraph runs from the boss toward the player and tracks
    /// them until <c>lockDirectionAt</c> of the windup, then locks (outline pulses faster) so the
    /// player can sidestep. The boss then dashes along the locked, normalised direction at
    /// <c>chargeSpeed</c> for exactly <c>chargeDistance</c> (reference defect A3/B7: the dash
    /// speed no longer depends on the distance to the player), dealing <c>chargeDamage</c> once if
    /// the player is inside the lane it sweeps, then recovers.
    /// </summary>
    public sealed class ChargeAttack : BossAttackBehaviour
    {
        public ChargeAttack(BossServices services) : base(services) { }

        static float LaneLength(EnemyUnit e, Data.BossAttack a) => Mathf.Max(0.5f, a.chargeDistance + e.BodyRadius);

        public override void Begin(BossRuntime rt)
        {
            var e = rt.Unit;
            var a = rt.Attack;
            rt.Direction = DirectionToPlayer(e, new Vector2(e.FacingSign, 0f));
            rt.Origin = e.Position;
            rt.Locked = false;
            rt.HitLanded = false;
            rt.Travelled = 0f;
            rt.Enter(BossPhase.Windup, a.windup);
            rt.Telegraph = S.Telegraphs?.ShowRect(e.Position, rt.Direction, LaneLength(e, a), a.chargeWidth, 0f, Team.Enemy, e) ?? default;
            e.View?.SetAttackStyle(AttackStyle.Thrust);
        }

        public override bool Tick(BossRuntime rt, float dt)
        {
            var e = rt.Unit;
            var a = rt.Attack;
            var player = Ctx.Player;

            switch (rt.Phase)
            {
                case BossPhase.Windup:
                {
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
                    rt.Origin = e.Position;   // the lane stays attached to the body if it is nudged
                    S.Telegraphs?.Move(rt.Telegraph, rt.Origin, rt.Direction);
                    S.Telegraphs?.SetProgress(rt.Telegraph, p);
                    Anticipate(e, rt.Direction, p);
                    if (rt.PhaseTime >= rt.PhaseDuration)
                    {
                        S.Telegraphs?.Hide(rt.Telegraph, flash: true);
                        rt.Telegraph = default;
                        rt.Origin = e.Position;
                        rt.Travelled = 0f;
                        float speed = Mathf.Max(0.1f, a.chargeSpeed);
                        rt.Enter(BossPhase.Execute, a.chargeDistance / speed * 1.5f + 0.25f);   // failsafe only
                        PlayAttackSound(rt);
                    }
                    return false;
                }

                case BossPhase.Execute:
                {
                    float speed = Mathf.Max(0.1f, a.chargeSpeed);
                    float remaining = Mathf.Max(0f, a.chargeDistance - rt.Travelled);
                    float stepLength = Mathf.Min(speed * dt, remaining);
                    Vector2 step = rt.Direction * stepLength;

                    // the boss body sweeps the lane: one hit per charge, swept so speed cannot skip the player
                    if (!rt.HitLanded && player.Alive)
                    {
                        float reach = a.chargeWidth * 0.5f + player.HurtRadius;
                        if (CombatMath.SegmentPointDistanceSq(e.Position, e.Position + step, player.Position) <= reach * reach)
                        {
                            rt.HitLanded = true;
                            Ctx.Damage.DamagePlayer(a.chargeDamage, e.Position);
                            // contact damage must not stack on the same impact
                            e.ContactTimer = Mathf.Max(e.ContactTimer, e.ContactCooldown);
                            if (Ctx.Camera != null) Ctx.Camera.AddShake(0.25f);
                        }
                    }

                    e.MoveVelocity = dt > 0f ? step / dt : Vector2.zero;   // EnemySystem integrates it this step
                    rt.Travelled += stepLength;
                    AttackPose.Hold(e, Mathf.Lerp(AttackPose.Contact, AttackPose.FollowThrough,
                                                  rt.Travelled / Mathf.Max(0.01f, a.chargeDistance)));
                    SpawnDust(e, rt.Direction);

                    if (rt.Travelled >= a.chargeDistance - 1e-3f || rt.PhaseTime >= rt.PhaseDuration)
                        rt.Enter(BossPhase.Recovery, a.recovery);
                    return false;
                }

                default:
                    return TickRecovery(rt, AttackPose.FollowThrough);
            }
        }

        void SpawnDust(EnemyUnit e, Vector2 direction)
        {
            var vfx = Ctx.Get<VfxService>();
            var art = Ctx.Config.art;
            if (vfx == null || art.impactSpark == null) return;
            if (Ctx.Rng.Value > 0.35f) return;
            Vector2 at = e.Position - direction * (e.BodyRadius * 0.6f) + Ctx.Rng.InsideUnitCircle() * 0.3f;
            vfx.Spawn(art.impactSpark, at, CombatMath.Angle(-direction), 0.5f, 0.2f, 0.25f,
                      new Color(0.72f, 0.64f, 0.55f, 0.8f), Enemies.SortingLayers.GroundFX, false,
                      VfxService.FadeCurve.Linear, -direction * 2f);
        }
    }
}
