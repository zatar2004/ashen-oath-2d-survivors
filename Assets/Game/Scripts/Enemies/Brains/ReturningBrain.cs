using AshenOath.Abilities;
using AshenOath.Animation;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Enemies.Brains
{
    /// <summary>
    /// Returning family (Crescent Reaver): closes in at full speed until preferredRange, then keeps
    /// pressing in at half speed (reference behaviour); when its cooldown is ready inside range it
    /// winds up and throws a returning blade that flies outwardDistance and back in exactly
    /// ReturningParams.flightTime. Contact damage still applies through EnemySystem (the
    /// reference's dead melee timer, defect 3, does not exist here). All per-life state is reset on spawn.
    ///
    /// EnemyUnit fields: State (Approach / Windup), StateTimer (elapsed windup), AttackTimer
    /// (cooldown), LockedDirection (throw direction).
    /// </summary>
    public sealed class ReturningBrain : IEnemyBrain
    {
        public const int Approach = 0;
        public const int Windup = 1;

        public const float FirstThrowDelay = 0.8f;
        public const float InRangeSpeed = 0.5f;
        public const float AimLockFraction = 0.75f;
        public const float RehitInterval = 0.2f;

        readonly ReturningSystem _blades;

        public ReturningBrain(ReturningSystem blades) { _blades = blades; }

        public void OnSpawn(EnemyUnit e, RunContext ctx)
        {
            e.State = Approach;
            e.StateTimer = 0f;
            e.AttackTimer = FirstThrowDelay;
            e.Counter = 0;
            e.LockedDirection = Vector2.zero;
            e.TargetPoint = Vector2.zero;
            e.MoveVelocity = Vector2.zero;
            AttackPose.Clear(e);
            e.View?.SetAttackStyle(AttackStyle.Throw);
        }

        public void Tick(EnemyUnit e, float dt, RunContext ctx)
        {
            var rp = e.Definition.returning;
            var player = ctx.Player;
            Vector2 to = player.Position - e.Position;
            float dist = to.magnitude;
            Vector2 dir = CombatMath.Direction(to, new Vector2(e.FacingSign, 0f));

            if (e.State == Approach)
            {
                if (e.AttackTimer > 0f) e.AttackTimer -= dt;
                bool inRange = dist <= rp.preferredRange;
                float stop = e.BodyRadius + player.BodyRadius * 0.5f;
                if (dist <= stop) e.MoveVelocity = Vector2.zero;
                else BrainMotion.Move(e, dir, inRange ? InRangeSpeed : 1f);

                if (inRange && e.AttackTimer <= 0f && player.Alive)
                {
                    e.State = Windup;
                    e.StateTimer = 0f;
                    e.LockedDirection = dir;
                    e.MoveVelocity = Vector2.zero;
                    // anticipation spans the windup; the contact frame lands on the release
                    e.TriggerAttackAnimation(Mathf.Max(0.05f, rp.windup) / AttackPose.Contact);
                }
                return;
            }

            // Windup
            e.MoveVelocity = Vector2.zero;
            e.StateTimer += dt;
            float windup = Mathf.Max(0.05f, rp.windup);
            float p = Mathf.Clamp01(e.StateTimer / windup);
            if (p < AimLockFraction) e.LockedDirection = dir;
            BrainMotion.FaceDirection(e, e.LockedDirection);
            if (e.StateTimer >= windup)
            {
                Throw(e, ctx, rp);
                e.AttackTimer = Mathf.Max(0.1f, rp.attackCooldown);
                e.State = Approach;
                e.StateTimer = 0f;
            }
        }

        void Throw(EnemyUnit e, RunContext ctx, ReturningParams rp)
        {
            Vector2 dir = CombatMath.Direction(e.LockedDirection, new Vector2(e.FacingSign, 0f));
            _blades.Throw(new ReturningBladeParams
            {
                Team = Team.Enemy,
                Thrower = e,
                Origin = e.Position + dir * (e.BodyRadius * 0.8f),
                Direction = dir,
                OutwardDistance = rp.outwardDistance,
                FlightTime = rp.flightTime,
                Damage = rp.damage,
                Radius = rp.radius,
                RehitInterval = RehitInterval,
                SpinDegreesPerSecond = rp.spinDegreesPerSecond * (dir.x >= 0f ? -1f : 1f),
                Sprite = rp.sprite,
                Height = e.AimHeight,
            });
            if (e.Definition.attackSound != null) ctx.Get<IRunAudio>()?.Play(e.Definition.attackSound, e.Position);
        }
    }
}
