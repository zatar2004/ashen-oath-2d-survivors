using AshenOath.Gameplay;
using AshenOath.Inventory;
using AshenOath.Loot;
using AshenOath.UI.LevelUp;
using AshenOath.UI.RunExtras;
using UnityEngine;

namespace AshenOath.Progression
{
    /// <summary>
    /// Adds the loot and progression systems (Milestone 2) to every run through RunExtensions.
    /// Systems find each other lazily with ctx.Get&lt;T&gt;(), so registration order only decides the
    /// order of views and disposal.
    /// </summary>
    static class ProgressionInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => RunExtensions.Register(Install);

        static void Install(RunContext ctx)
        {
            ctx.Register(new InventorySystem(ctx));
            ctx.Register(new LevelSystem(ctx));
            ctx.Register(new PickupSystem(ctx));
            ctx.Register(new ChestSystem(ctx));
            ctx.Register(new LevelUpPanel(ctx));
            ctx.Register(new RunExtrasHud(ctx));
        }
    }
}
