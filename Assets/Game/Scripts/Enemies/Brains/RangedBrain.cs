using AshenOath.Abilities;
using AshenOath.Animation;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Enemies.Brains
{
    /// <summary>
    /// Ranged family (Blackwood Crossbowman): approach until the player is within attackRange, then
    /// hold around holdDistance (backing off if crowded), wind up, fire one bolt, cool down; if the
    /// player stays out of range briefly it goes back to approaching. Every per-life field is reset
    /// on spawn (reference defect 6: recycled shooters kept their old state and fired off-screen).
    ///
    /// EnemyUnit fields: State (Approach / Engage / Windup), StateTimer (out-of-range time in Engage,
    /// elapsed windup in Windup), AttackTimer (cooldown), LockedDirection (aim).
    /// </summary>
    public sealed class RangedBrain : IEnemyBrain
    {
        public const int Approach = 0;
        public const int Engage = 1;
        public const int Windup = 2;

        /// <summary>Minimum settle time after first reaching range before the first windup.</summary>
        public const float SettleDelay = 0.35f;
        /// <summary>Seconds the player may stay beyond range (with hysteresis) before the shooter re-approaches.</summary>
        public const float LeaveRangeGrace = 0.6f;
        public const float RangeHysteresis = 1.15f;
        /// <summary>The aim tracks the player for this fraction of the windup, then locks (the shot is dodgeable).</summary>
        public const float AimLockFraction = 0.7f;

        readonly ProjectileSystem _projectiles;

        public RangedBrain(ProjectileSystem projectiles) { _projectiles = projectiles; }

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
            e.View?.SetAttackStyle(AttackStyle.Shoot);
        }

        public void Tick(EnemyUnit e, float dt, RunContext ctx)
        {
            var rp = e.Definition.ranged;
            var player = ctx.Player;
            Vector2 to = player.Position - e.Position;
            float dist = to.magnitude;
            Vector2 dir = CombatMath.Direction(to, new Vector2(e.FacingSign, 0f));
            if (e.State != Windup && e.AttackTimer > 0f) e.AttackTimer -= dt;

            switch (e.State)
            {
                case Approach:
                    BrainMotion.Move(e, dir, 1f);
                    if (dist <= rp.attackRange)
                    {
                        e.State = Engage;
                        e.StateTimer = 0f;
                        e.AttackTimer = Mathf.Max(e.AttackTimer, SettleDelay);
                    }
                    break;

                case Engage:
                    KeepDistance(e, dir, dist, rp.holdDistance, rp.attackRange);
                    BrainMotion.Face(e, player.Position);
                    if (dist > rp.attackRange * RangeHysteresis)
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
                        e.LockedDirection = dir;
                        e.MoveVelocity = Vector2.zero;
                        // anticipation spans the windup; the contact frame lands on the release
                        e.TriggerAttackAnimation(Mathf.Max(0.05f, rp.windup) / AttackPose.Contact);
                    }
                    break;

                default: // Windup
                {
                    e.MoveVelocity = Vector2.zero;
                    e.StateTimer += dt;
                    float windup = Mathf.Max(0.05f, rp.windup);
                    float p = Mathf.Clamp01(e.StateTimer / windup);
                    if (p < AimLockFraction) e.LockedDirection = dir;
                    BrainMotion.FaceDirection(e, e.LockedDirection);
                    if (e.StateTimer >= windup)
                    {
                        Fire(e, ctx, rp, dist);
                        e.AttackTimer = Mathf.Max(0.1f, rp.attackCooldown);
                        e.State = Engage;
                        e.StateTimer = 0f;
                    }
                    break;
                }
            }
        }

        static void KeepDistance(EnemyUnit e, Vector2 dir, float dist, float hold, float range)
        {
            const float band = 0.6f;
            if (dist > Mathf.Min(hold + band, range)) BrainMotion.Move(e, dir, 0.7f);
            else if (dist < hold * 0.55f) BrainMotion.Move(e, -dir, 0.5f);
            else e.MoveVelocity = Vector2.zero;
        }

        void Fire(EnemyUnit e, RunContext ctx, RangedParams rp, float dist)
        {
            Vector2 dir = CombatMath.Direction(e.LockedDirection, new Vector2(e.FacingSign, 0f));
            // the muzzle sits in front of the body but never beyond a very close player
            float muzzle = Mathf.Min(e.BodyRadius + 0.15f, dist * 0.5f);
            var prm = ProjectileParams.FromSpec(rp.projectile, Team.Enemy, e.Position + dir * muzzle, dir);
            prm.StartHeight = e.AimHeight;
            prm.EndHeight = ctx.Player.AimHeight;
            _projectiles.Spawn(prm);
            if (e.Definition.attackSound != null) ctx.Get<IRunAudio>()?.Play(e.Definition.attackSound, e.Position);
        }
    }
}
