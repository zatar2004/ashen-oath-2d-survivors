using System;
using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Player;

namespace AshenOath.Abilities
{
    /// <summary>
    /// Owns the hero's abilities for a run: acquisition, level-ups, ticking and the passive
    /// contributions that feed PlayerStats. There is no limit on the number of weapons.
    /// </summary>
    public sealed class AbilitySystem : IRunSystem, IRunDisposable
    {
        readonly RunContext _ctx;
        readonly List<AbilityInstance> _owned = new List<AbilityInstance>();
        readonly List<PlayerStats.Contribution> _passiveScratch = new List<PlayerStats.Contribution>();

        public int Order => SystemOrder.Abilities;
        public IReadOnlyList<AbilityInstance> Owned => _owned;

        /// <summary>Raised after an ability is gained or levelled (definition, new level).</summary>
        public event Action<AbilityDefinition, int> Changed;
        /// <summary>Permanent-upgrade contributions; set once at run start.</summary>
        public IReadOnlyList<PlayerStats.Contribution> PermanentContributions = Array.Empty<PlayerStats.Contribution>();

        public AbilitySystem(RunContext ctx) { _ctx = ctx; }

        public AbilityInstance Find(AbilityDefinition def)
        {
            for (int i = 0; i < _owned.Count; i++) if (_owned[i].Definition == def) return _owned[i];
            return null;
        }

        public int LevelOf(AbilityDefinition def) => Find(def)?.Level ?? 0;

        public bool CanUpgrade(AbilityDefinition def)
        {
            var inst = Find(def);
            return inst == null || inst.Level < def.maxLevel;
        }

        /// <summary>Acquires the ability at level 1, or raises its level by one. Returns the new level.</summary>
        public int AcquireOrUpgrade(AbilityDefinition def)
        {
            if (def == null) return 0;
            var inst = Find(def);
            if (inst == null)
            {
                inst = def.CreateInstance();
                inst.Bind(def, _ctx, 1);
                _owned.Add(inst);
            }
            else if (inst.Level < def.maxLevel)
            {
                inst.SetLevel(inst.Level + 1);
            }
            else
            {
                return inst.Level;
            }
            if (def is PassiveDefinition) RecalculateStats();
            Changed?.Invoke(def, inst.Level);
            return inst.Level;
        }

        public void RecalculateStats()
        {
            _passiveScratch.Clear();
            foreach (var inst in _owned)
            {
                if (inst is PassiveInstance p)
                    _passiveScratch.Add(new PlayerStats.Contribution { stat = p.Passive.stat, mode = p.Passive.mode, value = p.CurrentValue });
            }
            float oldMax = _ctx.PlayerStats.MaxHealth;
            _ctx.PlayerStats.Recalculate(_ctx.Hero, _ctx.Combat, PermanentContributions, _passiveScratch);
            float gained = _ctx.PlayerStats.MaxHealth - oldMax;
            if (_ctx.Player != null)
            {
                if (gained > 0f && _ctx.Player.Alive) _ctx.Player.Health += gained;
                if (_ctx.Player.Health > _ctx.PlayerStats.MaxHealth) _ctx.Player.Health = _ctx.PlayerStats.MaxHealth;
            }
        }

        public void Tick(float dt)
        {
            if (!_ctx.Player.Alive) return;
            for (int i = 0; i < _owned.Count; i++) _owned[i].Tick(dt);
        }

        public void DisposeRun()
        {
            foreach (var inst in _owned)
            {
                try { inst.OnRemoved(); }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
            _owned.Clear();
            Changed = null;
        }
    }
}
