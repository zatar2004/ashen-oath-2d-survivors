using System;
using System.Collections.Generic;
using AshenOath.Animation;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Enemies.Brains;
using AshenOath.Gameplay;
using AshenOath.Projectiles;
using AshenOath.Utilities;
using UnityEngine;

namespace AshenOath.Bosses
{
    public enum BossPhase { Idle, Windup, Execute, Recovery }

    /// <summary>Systems the boss attacks use (resolved once per run).</summary>
    public sealed class BossServices
    {
        public RunContext Ctx;
        public TelegraphSystem Telegraphs;
        public ProjectileSystem Projectiles;
        public ThrownSystem Thrown;
    }

    /// <summary>
    /// Per-boss runtime state (cooldowns, current attack and phase, telegraph). One per living boss,
    /// reused across bosses and fully reset on spawn; it refers to its unit through a generation
    /// handle so a recycled EnemyUnit can never be driven by a stale state.
    /// </summary>
    public sealed class BossRuntime
    {
        public PoolHandle<EnemyUnit> Handle;
        public BossDefinition Definition;
        public float[] Cooldowns = Array.Empty<float>();
        public int AttackIndex = -1;
        public BossAttack Attack;
        public BossPhase Phase;
        public float PhaseTime;
        public float PhaseDuration;
        public Vector2 Direction = Vector2.right;
        public Vector2 Origin;
        public float Travelled;
        public int Count;
        public float Timer;
        public float Angle;
        public bool Locked;
        public bool HitLanded;
        /// <summary>Walking in after spawning (full speed, no attack yet).</summary>
        public bool Arriving;
        public TelegraphHandle Telegraph;

        public EnemyUnit Unit => Handle.Target;
        public bool IsLive => Handle.IsValid && Handle.Target.Alive && Handle.Target.IsBoss;
        public float Progress => PhaseDuration > 0f ? Mathf.Clamp01(PhaseTime / PhaseDuration) : 1f;

        public void Reset(EnemyUnit unit)
        {
            Handle = new PoolHandle<EnemyUnit>(unit);
            Definition = unit.BossDefinition;
            int n = Definition != null && Definition.attacks != null ? Definition.attacks.Length : 0;
            if (Cooldowns.Length != n) Cooldowns = new float[n];
            for (int i = 0; i < n; i++) Cooldowns[i] = 0f;
            AttackIndex = -1;
            Attack = null;
            Phase = BossPhase.Idle;
            PhaseTime = 0f;
            PhaseDuration = 0f;
            Direction = Vector2.right;
            Origin = unit.Position;
            Travelled = 0f;
            Count = 0;
            Timer = 0f;
            Angle = 0f;
            Locked = false;
            HitLanded = false;
            Arriving = false;
            Telegraph = default;
        }

        public void Clear()
        {
            Handle = default;
            Definition = null;
            Attack = null;
            AttackIndex = -1;
            Telegraph = default;
        }

        public void Enter(BossPhase phase, float duration)
        {
            Phase = phase;
            PhaseTime = 0f;
            PhaseDuration = Mathf.Max(0.01f, duration);
        }
    }

    /// <summary>
    /// Brain shared by every boss (installed as EnemySystem.BossBrain). Between attacks the boss
    /// pursues at reduced speed for idleBetweenAttacks, then picks an attack by weight: attacks on
    /// cooldown are excluded and weights are reduced outside each attack's minRange..maxRange.
    /// The pick uses an exclusive upper bound with a last-valid fallback (reference defect L4/A7).
    /// Attacks run anticipation (windup, telegraphed) → execution → recovery and drive the
    /// humanoid attack animation per phase. Cooldowns start when an attack ends.
    /// </summary>
    public sealed class BossBrain : IEnemyBrain
    {
        /// <summary>Seconds the boss walks in after arriving before its first attack.</summary>
        public const float ArrivalDelay = 1.5f;
        public const float IdleSpeedScale = 0.5f;
        /// <summary>Weight multiplier right at the edge of the preferred range, falling to the floor further out.</summary>
        public const float OutOfRangeFactor = 0.5f;
        public const float OutOfRangeFloor = 0.1f;
        public const float OutOfRangeFalloff = 4f;
        /// <summary>When every attack is cooling down the boss keeps pursuing and retries after this.</summary>
        public const float RetryDelay = 0.3f;

        readonly BossServices _services;
        readonly List<BossRuntime> _runtimes = new List<BossRuntime>(2);
        readonly Dictionary<BossAttackType, BossAttackBehaviour> _behaviours = new Dictionary<BossAttackType, BossAttackBehaviour>();
        float[] _weights = new float[8];

        public BossBrain(BossServices services)
        {
            _services = services;
            _behaviours[BossAttackType.Walk] = new WalkAttack(services);
            _behaviours[BossAttackType.Charge] = new ChargeAttack(services);
            _behaviours[BossAttackType.FanVolley] = new FanVolleyAttack(services);
            _behaviours[BossAttackType.FlaskBarrage] = new FlaskBarrageAttack(services);
            _behaviours[BossAttackType.BulletHell] = new BulletHellAttack(services);
        }

        public IReadOnlyList<BossRuntime> Runtimes => _runtimes;

        public void OnSpawn(EnemyUnit e, RunContext ctx)
        {
            var rt = Find(e) ?? AcquireFree();
            CancelAttack(rt);   // a reused runtime may still hold a dead boss's telegraph
            rt.Reset(e);
            rt.Arriving = true;
            rt.Enter(BossPhase.Idle, ArrivalDelay);
            e.MoveVelocity = Vector2.zero;
            AttackPose.Clear(e);
            e.View?.SetAttackStyle(AttackStyle.Swing);
        }

        public void Tick(EnemyUnit e, float dt, RunContext ctx)
        {
            var rt = Find(e);
            if (rt == null)
            {
                OnSpawn(e, ctx);
                rt = Find(e);
                if (rt == null) return;
            }

            for (int i = 0; i < rt.Cooldowns.Length; i++)
                if (rt.Cooldowns[i] > 0f) rt.Cooldowns[i] -= dt;
            rt.PhaseTime += dt;

            if (rt.Phase == BossPhase.Idle)
            {
                BrainMotion.Pursue(e, ctx.Player.Position, rt.Arriving ? 1f : IdleSpeedScale,
                                   e.BodyRadius + ctx.Player.BodyRadius * 0.5f);
                BrainMotion.Face(e, ctx.Player.Position);
                // (no pose override here: a contact swipe triggered by EnemySystem may play)
                if (rt.PhaseTime >= rt.PhaseDuration && ctx.Player.Alive) StartNextAttack(rt, e, ctx);
                return;
            }

            if (rt.Attack == null || !_behaviours.TryGetValue(rt.Attack.type, out var behaviour))
            {
                FinishAttack(rt, e);
                return;
            }
            if (behaviour.Tick(rt, dt)) FinishAttack(rt, e);
        }

        void StartNextAttack(BossRuntime rt, EnemyUnit e, RunContext ctx)
        {
            float dist = Vector2.Distance(e.Position, ctx.Player.Position);
            int index = ChooseAttack(rt, dist, ctx.Rng);
            if (index < 0)
            {
                rt.Enter(BossPhase.Idle, RetryDelay);
                return;
            }
            rt.Arriving = false;
            rt.AttackIndex = index;
            rt.Attack = rt.Definition.attacks[index];
            rt.Locked = false;
            rt.HitLanded = false;
            rt.Count = 0;
            rt.Timer = 0f;
            rt.Travelled = 0f;
            _behaviours[rt.Attack.type].Begin(rt);
        }

        void FinishAttack(BossRuntime rt, EnemyUnit e)
        {
            if (rt.AttackIndex >= 0 && rt.AttackIndex < rt.Cooldowns.Length && rt.Attack != null)
                rt.Cooldowns[rt.AttackIndex] = Mathf.Max(0f, rt.Attack.cooldown);
            CancelAttack(rt);
            rt.AttackIndex = -1;
            rt.Attack = null;
            AttackPose.Clear(e);
            e.MoveVelocity = Vector2.zero;
            float idle = rt.Definition != null ? rt.Definition.idleBetweenAttacks : 0.4f;
            rt.Enter(BossPhase.Idle, Mathf.Max(0.01f, idle));
        }

        void CancelAttack(BossRuntime rt)
        {
            if (rt.Attack != null && _behaviours.TryGetValue(rt.Attack.type, out var behaviour)) behaviour.Cancel(rt);
            _services.Telegraphs?.Hide(rt.Telegraph);
            rt.Telegraph = default;
        }

        /// <summary>Weighted pick among attacks off cooldown; -1 when none is available.</summary>
        public int ChooseAttack(BossRuntime rt, float distance, Core.Rng rng)
        {
            var attacks = rt.Definition != null ? rt.Definition.attacks : null;
            if (attacks == null || attacks.Length == 0) return -1;
            if (_weights.Length < attacks.Length) _weights = new float[attacks.Length];
            float total = 0f;
            for (int i = 0; i < attacks.Length; i++)
            {
                float cd = i < rt.Cooldowns.Length ? rt.Cooldowns[i] : 0f;
                float w = Weight(attacks[i], cd, distance);
                _weights[i] = w;
                total += w;
            }
            if (total <= 0f) return -1;
            float roll = rng.Value * total;   // Value is in [0, 1): exclusive upper bound
            for (int i = 0; i < attacks.Length; i++)
            {
                float w = _weights[i];
                if (w <= 0f) continue;
                if (roll < w) return i;
                roll -= w;
            }
            for (int i = attacks.Length - 1; i >= 0; i--) if (_weights[i] > 0f) return i;
            return -1;
        }

        public float Weight(BossAttack attack, float cooldownRemaining, float distance)
        {
            if (attack == null || attack.weight <= 0f || cooldownRemaining > 0f) return 0f;
            if (!_behaviours.ContainsKey(attack.type)) return 0f;
            float w = attack.weight;
            float outside = 0f;
            if (distance < attack.minRange) outside = attack.minRange - distance;
            else if (distance > attack.maxRange) outside = distance - attack.maxRange;
            if (outside > 0f)
                w *= Mathf.Lerp(OutOfRangeFactor, OutOfRangeFloor, Mathf.Clamp01(outside / OutOfRangeFalloff));
            return w;
        }

        BossRuntime Find(EnemyUnit e)
        {
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var rt = _runtimes[i];
                var h = rt.Handle;
                if (h.Target == e && h.Generation == e.Generation && h.IsValid) return rt;
            }
            return null;
        }

        BossRuntime AcquireFree()
        {
            for (int i = 0; i < _runtimes.Count; i++)
                if (!_runtimes[i].IsLive) return _runtimes[i];
            var rt = new BossRuntime();
            _runtimes.Add(rt);
            return rt;
        }

        /// <summary>Stops attacks of bosses that died (telegraphs, held poses). Called every step by the director.</summary>
        public void CancelDead()
        {
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var rt = _runtimes[i];
                if (rt.Definition == null || rt.IsLive) continue;
                CancelAttack(rt);
                if (rt.Handle.IsValid) AttackPose.Clear(rt.Handle.Target);
                rt.Clear();
            }
        }

        public void CancelAll()
        {
            for (int i = 0; i < _runtimes.Count; i++)
            {
                CancelAttack(_runtimes[i]);
                _runtimes[i].Clear();
            }
        }
    }
}
