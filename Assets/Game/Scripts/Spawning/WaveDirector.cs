using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using UnityEngine;

namespace AshenOath.Spawning
{
    /// <summary>
    /// Regular-enemy generation from the stage's interpolated keyframes, plus the one-time
    /// miniboss and final-boss arrivals. Spawning accumulates a fractional budget on simulation
    /// time, so it is independent of frame rate; a frame stall carries the backlog over a few
    /// frames (capped per frame) instead of dropping or bursting enemies.
    /// </summary>
    public sealed class WaveDirector : IRunSystem
    {
        /// <summary>Backlog is limited to this many seconds of spawning (prevents runaway after long stalls).</summary>
        public const float MaxBacklogSeconds = 2f;

        readonly RunContext _ctx;
        readonly StageDefinition _stage;
        readonly SpawnPlacer _placer;
        float _budget;

        public int Order => SystemOrder.Waves;
        public bool MinibossSpawned { get; private set; }
        public bool FinalBossSpawned { get; private set; }
        public bool RegularSpawningStopped { get; private set; }
        public EnemyUnit FinalBoss { get; private set; }
        public int RegularSpawned { get; private set; }

        public WaveDirector(RunContext ctx, SpawnPlacer placer)
        {
            _ctx = ctx;
            _stage = ctx.Stage;
            _placer = placer;
            ctx.Enemies.RelocationPoint = () => _placer.PointOutsideView(_ctx.Player.Velocity, 1f);
        }

        public void Tick(float dt)
        {
            float t = _ctx.Clock.Time;

            if (!MinibossSpawned && _stage.miniboss != null && t >= _stage.minibossTime)
            {
                MinibossSpawned = true;
                SpawnBoss(_stage.miniboss);
            }

            if (!FinalBossSpawned && t >= _stage.duration)
            {
                FinalBossSpawned = true;
                RegularSpawningStopped = true;
                _budget = 0f;
                if (_stage.finalBoss != null) FinalBoss = SpawnBoss(_stage.finalBoss);
            }

            if (RegularSpawningStopped || _stage.enemyTypes.Length == 0) return;

            float rate = Mathf.Max(0f, EvaluateRate(_stage.spawnRate, t));
            _budget = Mathf.Min(_budget + rate * dt, Mathf.Max(1f, rate * MaxBacklogSeconds));
            int cap = Mathf.Max(1, _stage.maxSpawnsPerFrame);
            int room = _ctx.Combat.maxAliveEnemies - _ctx.Enemies.AliveCount;
            while (_budget >= 1f && cap > 0 && room > 0)
            {
                _budget -= 1f;
                cap--;
                room--;
                SpawnRegular(t);
            }
        }

        void SpawnRegular(float t)
        {
            int index = PickEnemyIndex(_stage.probabilities, t, _stage.enemyTypes.Length, _ctx.Rng);
            var def = _stage.enemyTypes[index];
            if (def == null) return;
            var keys = def.family == EnemyFamily.Melee ? _stage.meleeHealth : _stage.specialistHealth;
            float hp = ScaledHealth(def.maxHealth, keys, t);
            Vector2 pos = _placer.PointOutsideView(_ctx.Player.Velocity, _stage.movementDirectionBias);
            _ctx.Enemies.Spawn(def, pos, hp);
            RegularSpawned++;
        }

        EnemyUnit SpawnBoss(BossDefinition boss)
        {
            Vector2 pos = _placer.PointOutsideView(_ctx.Player.Velocity, 0.6f, extraBuffer: 1.5f);
            return _ctx.Enemies.SpawnBoss(boss, pos, boss.maxHealth);
        }

        // ---------------------------------------------------------------------------------------
        // Pure helpers (unit-tested)

        /// <summary>Piecewise-linear interpolation; clamps outside the key range.</summary>
        public static float EvaluateRate(IReadOnlyList<RateKey> keys, float t)
        {
            if (keys == null || keys.Count == 0) return 0f;
            if (t <= keys[0].time) return keys[0].perSecond;
            for (int i = 1; i < keys.Count; i++)
            {
                if (t <= keys[i].time)
                {
                    var a = keys[i - 1];
                    var b = keys[i];
                    float span = b.time - a.time;
                    float k = span <= 0f ? 1f : (t - a.time) / span;
                    return Mathf.Lerp(a.perSecond, b.perSecond, k);
                }
            }
            return keys[keys.Count - 1].perSecond;
        }

        /// <summary>Interpolated, validated weights at time t (negative weights are clamped to 0).</summary>
        public static void EvaluateWeights(IReadOnlyList<ProbabilityKey> keys, float t, int count, float[] result)
        {
            for (int i = 0; i < count; i++) result[i] = 0f;
            if (keys == null || keys.Count == 0) { if (count > 0) result[0] = 1f; return; }
            int hi = 0;
            while (hi < keys.Count && keys[hi].time < t) hi++;
            if (hi == 0) { Copy(keys[0], count, result); }
            else if (hi >= keys.Count) { Copy(keys[keys.Count - 1], count, result); }
            else
            {
                var a = keys[hi - 1];
                var b = keys[hi];
                float span = b.time - a.time;
                float k = span <= 0f ? 1f : Mathf.Clamp01((t - a.time) / span);
                for (int i = 0; i < count; i++)
                    result[i] = Mathf.Max(0f, Mathf.Lerp(Weight(a, i), Weight(b, i), k));
            }
            float total = 0f;
            for (int i = 0; i < count; i++) total += result[i];
            if (total <= 0f && count > 0) result[0] = 1f;
        }

        static float Weight(ProbabilityKey key, int i) => key.weights != null && i < key.weights.Length ? key.weights[i] : 0f;

        static void Copy(ProbabilityKey key, int count, float[] result)
        {
            for (int i = 0; i < count; i++) result[i] = Mathf.Max(0f, Weight(key, i));
        }

        static float[] _weightScratch = new float[8];

        public static int PickEnemyIndex(IReadOnlyList<ProbabilityKey> keys, float t, int count, Core.Rng rng)
        {
            if (_weightScratch.Length < count) _weightScratch = new float[count];
            EvaluateWeights(keys, t, count, _weightScratch);
            float total = 0f;
            for (int i = 0; i < count; i++) total += _weightScratch[i];
            float roll = rng.Value * total;
            for (int i = 0; i < count; i++)
            {
                if (roll < _weightScratch[i]) return i;
                roll -= _weightScratch[i];
            }
            for (int i = count - 1; i >= 0; i--) if (_weightScratch[i] > 0f) return i;
            return 0;
        }

        /// <summary>(base + additive(t)) × multiplier(t), interpolated between health keys.</summary>
        public static float ScaledHealth(float baseHealth, IReadOnlyList<HealthKey> keys, float t)
        {
            if (keys == null || keys.Count == 0) return baseHealth;
            HealthKey a = keys[0], b = keys[0];
            float k = 0f;
            if (t > keys[0].time)
            {
                a = b = keys[keys.Count - 1];
                for (int i = 1; i < keys.Count; i++)
                {
                    if (t <= keys[i].time)
                    {
                        a = keys[i - 1];
                        b = keys[i];
                        float span = b.time - a.time;
                        k = span <= 0f ? 1f : (t - a.time) / span;
                        break;
                    }
                }
            }
            float add = Mathf.Lerp(a.additive, b.additive, k);
            float mul = Mathf.Lerp(a.multiplier <= 0f ? 1f : a.multiplier, b.multiplier <= 0f ? 1f : b.multiplier, k);
            return Mathf.Max(1f, (baseHealth + add) * mul);
        }
    }
}
