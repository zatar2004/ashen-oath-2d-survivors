using AshenOath.Abilities;
using AshenOath.Enemies;
using AshenOath.Enemies.Brains;
using AshenOath.Gameplay;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Bosses
{
    /// <summary>
    /// One boss attack type. Stateless: everything lives in the BossRuntime, so one behaviour
    /// instance serves every boss. BossBrain advances rt.PhaseTime before calling Tick.
    /// </summary>
    public abstract class BossAttackBehaviour
    {
        protected readonly BossServices S;
        protected RunContext Ctx => S.Ctx;

        protected BossAttackBehaviour(BossServices services) { S = services; }

        /// <summary>Called once when the attack is chosen; must enter the first phase.</summary>
        public abstract void Begin(BossRuntime rt);

        /// <returns>True when the attack, including its recovery, has finished.</returns>
        public abstract bool Tick(BossRuntime rt, float dt);

        /// <summary>Called when the attack ends or is interrupted (boss death, run end).</summary>
        public virtual void Cancel(BossRuntime rt)
        {
            S.Telegraphs?.Hide(rt.Telegraph);
            rt.Telegraph = default;
        }

        // Shared helpers -----------------------------------------------------------------------

        protected Vector2 DirectionToPlayer(EnemyUnit e, Vector2 fallback)
            => CombatMath.Direction(Ctx.Player.Position - e.Position, fallback);

        protected void PlayAttackSound(BossRuntime rt)
        {
            var cue = rt.Definition != null ? rt.Definition.attackSound : null;
            if (cue != null) Ctx.Get<IRunAudio>()?.Play(cue, rt.Unit.Position);
        }

        /// <summary>Anticipation pose while standing still, facing <paramref name="direction"/>.</summary>
        protected static void Anticipate(EnemyUnit e, Vector2 direction, float progress01)
        {
            e.MoveVelocity = Vector2.zero;
            BrainMotion.FaceDirection(e, direction);
            AttackPose.Hold(e, AttackPose.Anticipation * Mathf.Clamp01(progress01));
        }

        /// <summary>
        /// Recovery phase: stand and play the rest of the pose from <paramref name="from01"/> (where the
        /// execution left it) to the end; true when it is over.
        /// </summary>
        protected static bool TickRecovery(BossRuntime rt, float from01)
        {
            var e = rt.Unit;
            e.MoveVelocity = Vector2.zero;
            AttackPose.Hold(e, Mathf.Lerp(from01, 0.999f, rt.Progress));
            return rt.PhaseTime >= rt.PhaseDuration;
        }

        /// <summary>Enemy projectile launched from the boss toward a ground direction.</summary>
        protected ProjectileParams BossProjectile(EnemyUnit e, Data.ProjectileSpec spec, Vector2 direction)
        {
            var prm = ProjectileParams.FromSpec(spec, Team.Enemy, e.Position + direction * (e.BodyRadius * 0.7f), direction);
            prm.StartHeight = e.AimHeight;
            prm.EndHeight = Ctx.Player.AimHeight;
            return prm;
        }
    }
}
