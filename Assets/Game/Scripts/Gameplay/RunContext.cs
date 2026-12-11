using System;
using System.Collections.Generic;
using AshenOath.Abilities;
using AshenOath.Combat;
using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Player;
using AshenOath.World;
using UnityEngine;

namespace AshenOath.Gameplay
{
    /// <summary>Simulation systems are ticked by the run controller in ascending Order.</summary>
    public interface IRunSystem
    {
        int Order { get; }
        void Tick(float dt);
    }

    /// <summary>Optional: systems that own scene objects sync them once per rendered frame.</summary>
    public interface IRunView
    {
        void SyncViews(float frameDelta);
    }

    /// <summary>Optional: systems that must release objects or subscriptions when the run ends.</summary>
    public interface IRunDisposable
    {
        void DisposeRun();
    }

    public static class SystemOrder
    {
        public const int Player = 100;
        public const int Waves = 200;
        public const int Bosses = 250;
        public const int Enemies = 300;
        public const int Abilities = 400;
        public const int Projectiles = 500;
        public const int Hazards = 550;
        public const int StatusEffects = 600;
        public const int Pickups = 700;
        public const int Chests = 750;
        public const int Inventory = 800;
        public const int Levels = 900;
        public const int Vfx = 1000;
    }

    public enum RunState { Initializing, Playing, Victory, Defeat, Ended }

    public enum RunOutcome { None, Victory, Defeat, Abandoned }

    /// <summary>
    /// Everything one run owns. Built by RunController; systems reach each other only through
    /// this object, which keeps scene-order fragility out of gameplay code.
    /// </summary>
    public sealed class RunContext
    {
        public GameConfig Config;
        public CombatSettings Combat;
        public StageDefinition Stage;
        public HeroDefinition Hero;
        public Rng Rng;
        public SimClock Clock;
        public Transform WorldRoot;
        public CameraRig Camera;
        public RunStats Stats;

        public PlayerUnit Player;
        public PlayerStats PlayerStats;
        public PlayerController PlayerController;
        public DamageService Damage;
        public EnemySystem Enemies;
        public AbilitySystem Abilities;

        /// <summary>Other systems by type (projectiles, pickups, chests, waves, bosses, levels, inventory...).</summary>
        readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();
        readonly List<IRunSystem> _systems = new List<IRunSystem>();
        readonly List<IRunView> _views = new List<IRunView>();
        readonly List<IRunDisposable> _disposables = new List<IRunDisposable>();
        bool _sorted;

        public RunState State = RunState.Initializing;
        public RunOutcome Outcome = RunOutcome.None;
        public string RunId = Guid.NewGuid().ToString("N");

        /// <summary>Raised for every hit that removed health (applied damage, never overkill).</summary>
        public event Action<DamageResult> DamageDealt;
        public event Action<EnemyUnit> EnemyKilled;
        public event Action<float> PlayerDamaged;
        public event Action PlayerDied;
        public event Action<BossDefinition, EnemyUnit> BossSpawned;
        public event Action<BossDefinition, EnemyUnit> BossKilled;

        public void RaiseDamageDealt(in DamageResult r) => DamageDealt?.Invoke(r);
        public void RaiseEnemyKilled(EnemyUnit e) => EnemyKilled?.Invoke(e);
        public void RaisePlayerDamaged(float amount) => PlayerDamaged?.Invoke(amount);
        public void RaisePlayerDied() => PlayerDied?.Invoke();
        public void RaiseBossSpawned(BossDefinition d, EnemyUnit e) => BossSpawned?.Invoke(d, e);
        public void RaiseBossKilled(BossDefinition d, EnemyUnit e) => BossKilled?.Invoke(d, e);

        public bool IsSimulating => State == RunState.Playing;

        public void Register(object system)
        {
            _services[system.GetType()] = system;
            // Also findable by the interfaces it implements (first registration wins), so hot paths
            // such as Get<IHitFeedback>() are a single dictionary lookup.
            foreach (var itf in system.GetType().GetInterfaces())
                if (!_services.ContainsKey(itf)) _services[itf] = system;
            if (system is IRunSystem s) { _systems.Add(s); _sorted = false; }
            if (system is IRunView v) _views.Add(v);
            if (system is IRunDisposable d) _disposables.Add(d);
        }

        public T Get<T>() where T : class
        {
            return _services.TryGetValue(typeof(T), out var s) ? (T)s : null;
        }

        public void Tick(float dt)
        {
            if (!_sorted)
            {
                _systems.Sort((a, b) => a.Order.CompareTo(b.Order));
                _sorted = true;
            }
            for (int i = 0; i < _systems.Count; i++)
            {
                _systems[i].Tick(dt);
                if (State != RunState.Playing) break;
            }
        }

        public void SyncViews(float frameDelta)
        {
            for (int i = 0; i < _views.Count; i++) _views[i].SyncViews(frameDelta);
        }

        public void Dispose()
        {
            for (int i = _disposables.Count - 1; i >= 0; i--)
            {
                try { _disposables[i].DisposeRun(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            _disposables.Clear();
            _systems.Clear();
            _views.Clear();
            _services.Clear();
            DamageDealt = null;
            EnemyKilled = null;
            PlayerDamaged = null;
            PlayerDied = null;
            BossSpawned = null;
            BossKilled = null;
        }
    }
}
