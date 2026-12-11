using AshenOath.Enemies.Brains;

namespace AshenOath.Bosses
{
    /// <summary>Walk: pursue the player at full speed for <c>duration</c> seconds (no telegraph; contact damage applies).</summary>
    public sealed class WalkAttack : BossAttackBehaviour
    {
        public WalkAttack(BossServices services) : base(services) { }

        public override void Begin(BossRuntime rt)
        {
            rt.Enter(BossPhase.Execute, rt.Attack.duration);
        }

        public override bool Tick(BossRuntime rt, float dt)
        {
            var e = rt.Unit;
            var player = Ctx.Player;
            BrainMotion.Pursue(e, player.Position, 1f, e.BodyRadius + player.BodyRadius * 0.5f);
            BrainMotion.Face(e, player.Position);
            return rt.PhaseTime >= rt.PhaseDuration;
        }
    }
}
