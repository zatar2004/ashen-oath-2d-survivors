using AshenOath.Bosses;
using AshenOath.Data;
using AshenOath.Enemies.Brains;
using AshenOath.Gameplay;
using UnityEngine;

namespace AshenOath.Projectiles
{
    /// <summary>
    /// Milestone 2 combat: registers telegraphs, projectiles, hazards, thrown objects and returning
    /// blades with every run, installs the ranged / throwing / returning enemy brains and the boss
    /// brain, the boss director (arrival, music, cleanup) and the boss HUD view.
    /// Other systems reach these services with ctx.Get&lt;ProjectileSystem&gt;() etc.
    /// </summary>
    public static class EnemyCombatInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => RunExtensions.Register(Install);

        public static void Install(RunContext ctx)
        {
            var world = ctx.WorldRoot;
            var telegraphs = new TelegraphSystem(ctx, world, ctx.Config.art);
            var projectiles = new ProjectileSystem(ctx, world);
            var hazards = new HazardSystem(ctx, world);
            var thrown = new ThrownSystem(ctx, world, projectiles, hazards);
            var returning = new ReturningSystem(ctx, world);
            ctx.Register(telegraphs);
            ctx.Register(projectiles);
            ctx.Register(hazards);
            ctx.Register(thrown);
            ctx.Register(returning);

            ctx.Enemies.RegisterBrain(EnemyFamily.Ranged, new RangedBrain(projectiles));
            ctx.Enemies.RegisterBrain(EnemyFamily.Throwing, new ThrowingBrain(thrown));
            ctx.Enemies.RegisterBrain(EnemyFamily.Returning, new ReturningBrain(returning));

            var bossBrain = new BossBrain(new BossServices
            {
                Ctx = ctx,
                Telegraphs = telegraphs,
                Projectiles = projectiles,
                Thrown = thrown,
            });
            ctx.Enemies.BossBrain = bossBrain;
            ctx.Register(new BossDirector(ctx, bossBrain));
            ctx.Register(new BossHudView(ctx));
        }
    }
}
