using AshenOath.Abilities;
using AshenOath.Animation;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Enemies.Brains
{
    /// <summary>
    /// Throwing family (Plague Alchemist): keep about holdDistance from the player, wind up, then lob
    /// a vessel at the player's position at the moment of release. The vessel flies for exactly
    /// ThrowingParams.flightTime with a landing marker, then leaves its hazard (pull plus a small
    /// damage per tick). Unlike the reference gravity thrower it walks (slowly) and its hazard is
    /// never harmless. All per-life state is reset on spawn.
    ///
    /// EnemyUnit fields: State (Approach / Engage / Windup), StateTimer, AttackTimer, TargetPoint
    /// (aim point, tracked until release; the landing marker is the warning).
    /// </summary>
    public sealed class ThrowingBrain : IEnemyBrain
    {
        public const int Approach = 0;
        public const int Engage = 1;
        public const int Windup = 2;

        public const float SettleDelay = 0.5f;
        public const float LeaveRangeGrace = 0.8f;
        public const float RangeHysteresis = 1.15f;
        /// <summary>Throws never reach further than this multiple of throwRange.</summary>
        public const float MaxThrowFactor = 1.25f;

        readonly ThrownSystem _thrown;

        public ThrowingBrain(ThrownSystem thrown) { _thrown = thrown; }

        public void OnSpawn(EnemyUnit e, RunContext ctx)
        {
            e.State = Approach;
            e.StateTimer = 0f;
            e.AttackTimer = 0f;
            e.Counter = 0;
            e.LockedDirection = Vector2.zero;
            e.TargetPoint = Vector2.zero;
            e.MoveVelocity = Vector2.zero;
            AttackPose.Clear(e);
            e.View?.SetAttackStyle(AttackStyle.Throw);
        }

        public void Tick(EnemyUnit e, float dt, RunContext ctx)
        {
            var tp = e.Definition.throwing;
            var player = ctx.Player;
            Vector2 to = player.Position - e.Position;
            float dist = to.magnitude;
            Vector2 dir = CombatMath.Direction(to, new Vector2(e.FacingSign, 0f));
            if (e.State != Windup && e.AttackTimer > 0f) e.AttackTimer -= dt;

            switch (e.State)
            {
                case Approach:
                    BrainMotion.Move(e, dir, 1f);
                    if (dist <= tp.throwRange)
                    {
                        e.State = Engage;
                        e.StateTimer = 0f;
                        e.AttackTimer = Mathf.Max(e.AttackTimer, SettleDelay);
                    }
                    break;

                case Engage:
                    if (dist > tp.holdDistance + 0.5f && dist <= tp.throwRange) BrainMotion.Move(e, dir, 0.6f);
                    else if (dist < tp.holdDistance * 0.6f) BrainMotion.Move(e, -dir, 0.6f);
                    else e.MoveVelocity = Vector2.zero;
                    BrainMotion.Face(e, player.Position);
                    if (dist > tp.throwRange * RangeHysteresis)
                    {
                        e.StateTimer += dt;
                        if (e.StateTimer >= LeaveRangeGrace) { e.State = Approach; e.StateTimer = 0f; }
                        break;
                    }
                    e.StateTimer = 0f;
                    if (e.AttackTimer <= 0f && player.Alive)
                    {
                        e.State = Windup;
                        e.StateTimer = 0f;
                        e.TargetPoint = player.Position;
                        e.MoveVelocity = Vector2.zero;
                        // anticipation spans the windup; the contact frame lands on the release
                        e.TriggerAttackAnimation(Mathf.Max(0.05f, tp.windup) / AttackPose.Contact);
                    }
                    break;

                default: // Windup
                {
                    e.MoveVelocity = Vector2.zero;
                    e.StateTimer += dt;
                    float windup = Mathf.Max(0.05f, tp.windup);
                    float p = Mathf.Clamp01(e.StateTimer / windup);
                    e.TargetPoint = player.Position;   // aimed at the player's position at release
                    BrainMotion.Face(e, e.TargetPoint);
                    if (e.StateTimer >= windup)
                    {
                        Throw(e, ctx, tp);
                        e.AttackTimer = Mathf.Max(0.1f, tp.attackCooldown);
                        e.State = Engage;
                        e.StateTimer = 0f;
                    }
                    break;
                }
            }
        }

        void Throw(EnemyUnit e, RunContext ctx, ThrowingParams tp)
        {
            Vector2 target = e.TargetPoint;
            Vector2 offset = target - e.Position;
            float maxRange = Mathf.Max(0.5f, tp.throwRange * MaxThrowFactor);
            if (offset.sqrMagnitude > maxRange * maxRange) target = e.Position + offset.normalized * maxRange;
            Vector2 dir = CombatMath.Direction(offset, new Vector2(e.FacingSign, 0f));

            var hazard = HazardParams.FromSpec(tp.hazard, Team.Enemy, target);
            hazard.PullsPlayer = true;
            hazard.PullsEnemies = true;   // the reference gravity well also gathers monsters
            _thrown.Throw(new ThrownParams
            {
                Team = Team.Enemy,
                From = e.Position + dir * Mathf.Min(0.25f, offset.magnitude * 0.5f),
                To = target,
                StartHeight = e.AimHeight + 0.25f,
                FlightTime = tp.flightTime,
                ArcHeight = tp.arcHeight,
                Sprite = tp.vesselSprite,
                SpinDegreesPerSecond = 300f * (dir.x >= 0f ? -1f : 1f),
                ShowMarker = true,
                MarkerRadius = hazard.Radius,
                SpawnHazard = true,
                Hazard = hazard,
            });
            if (e.Definition.attackSound != null) ctx.Get<IRunAudio>()?.Play(e.Definition.attackSound, e.Position);
        }
    }
}
