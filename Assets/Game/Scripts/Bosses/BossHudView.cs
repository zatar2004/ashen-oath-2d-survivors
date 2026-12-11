using System.Collections.Generic;
using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.UI;
using AshenOath.Utilities;

namespace AshenOath.Bosses
{
    /// <summary>
    /// Shows the boss name and health bar in the run HUD while a boss is alive (the most recently
    /// arrived one if several are), and hides it when no boss remains. Updated once per frame.
    /// </summary>
    public sealed class BossHudView : IRunView, IRunDisposable
    {
        struct Tracked
        {
            public PoolHandle<EnemyUnit> Unit;
            public BossDefinition Definition;
        }

        readonly RunContext _ctx;
        readonly List<Tracked> _bosses = new List<Tracked>(2);
        RunHud _hud;
        bool _shown;

        public BossHudView(RunContext ctx)
        {
            _ctx = ctx;
            _ctx.BossSpawned += OnBossSpawned;
        }

        void OnBossSpawned(BossDefinition def, EnemyUnit unit)
        {
            if (def != null && unit != null) _bosses.Add(new Tracked { Unit = new PoolHandle<EnemyUnit>(unit), Definition = def });
        }

        RunHud Hud
        {
            get
            {
                if (_hud == null)
                {
                    var controller = RunController.Active;
                    _hud = controller != null ? controller.GetComponent<RunHud>() : null;
                }
                return _hud;
            }
        }

        public void SyncViews(float frameDelta)
        {
            for (int i = _bosses.Count - 1; i >= 0; i--)
            {
                var b = _bosses[i];
                if (!b.Unit.IsValid || !b.Unit.Target.Alive || b.Unit.Target.BossDefinition != b.Definition)
                    _bosses.RemoveAt(i);
            }

            if (_bosses.Count == 0)
            {
                if (_shown)
                {
                    var h = Hud;
                    if (h != null) h.HideBoss();
                    _shown = false;
                }
                return;
            }

            var hud = Hud;
            if (hud == null) return;
            var current = _bosses[_bosses.Count - 1];
            hud.ShowBoss(LocalizedName(current.Definition), current.Unit.Target.HealthFraction);
            _shown = true;
        }

        static string LocalizedName(BossDefinition def)
        {
            var loc = GameRoot.Instance != null ? GameRoot.Instance.Localization : null;
            if (loc != null && !string.IsNullOrEmpty(def.nameKey)) return loc.Get(def.nameKey);
            return string.IsNullOrEmpty(def.id) ? def.name : def.id;
        }

        public void DisposeRun()
        {
            _ctx.BossSpawned -= OnBossSpawned;
            _bosses.Clear();
            _hud = null;
        }
    }
}
