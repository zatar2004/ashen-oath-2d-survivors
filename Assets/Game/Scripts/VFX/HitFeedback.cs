using AshenOath.Animation;
using AshenOath.Audio;
using AshenOath.Combat;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Save;
using UnityEngine;

namespace AshenOath.VFX
{
    /// <summary>
    /// Presentation of hits: impact shards, damage numbers, sounds (rate-limited by the audio
    /// cues), screen shake and short hit-stop. Respects the accessibility settings, re-read every
    /// tick so changes made in the pause menu apply immediately:
    ///   screenShake    scales every camera shake (0 = none),
    ///   reducedFlashes no white hit silhouettes (a short tint instead), fewer and duller shards,
    ///   damageNumbers  hides all floating numbers.
    /// </summary>
    public sealed class HitFeedback : IHitFeedback, IRunSystem, IRunView, IRunDisposable
    {
        static readonly Color PlayerHitColor = new Color(0.94f, 0.9f, 0.8f);
        static readonly Color CritColor = new Color(0.96f, 0.84f, 0.49f);
        static readonly Color ReducedHitColor = new Color(0.74f, 0.68f, 0.58f);
        static readonly Color ReducedKillColor = new Color(0.8f, 0.68f, 0.42f);
        /// <summary>Above this share of the VFX budget, ordinary hits stop spawning shards.</summary>
        const float BusyVfxShare = 0.7f;

        readonly RunContext _ctx;
        readonly AudioService _audio;
        readonly SettingsData _settings;
        DamageNumbers _numbers;

        public int Order => SystemOrder.Vfx + 1;

        public HitFeedback(RunContext ctx, AudioService audio, SettingsData settings)
        {
            _ctx = ctx;
            _audio = audio;
            _settings = settings;
            _numbers = new DamageNumbers(ctx.WorldRoot, ctx.Combat.maxDamageNumbers);
            ApplySettings();
        }

        void ApplySettings()
        {
            RigView.ReducedFlashes = _settings.reducedFlashes;
            if (_ctx.Camera != null) _ctx.Camera.ShakeScale = Mathf.Clamp01(_settings.screenShake);
            if (!_settings.damageNumbers && _numbers.ActiveCount > 0) _numbers.Clear();
        }

        void Shake(float amount)
        {
            if (_ctx.Camera == null || _settings.screenShake <= 0f) return;
            _ctx.Camera.ShakeScale = Mathf.Clamp01(_settings.screenShake);
            _ctx.Camera.AddShake(amount);
        }

        public void OnEnemyHit(EnemyUnit target, float amount, bool killed, bool showNumber)
        {
            var vfx = _ctx.Get<VfxService>();
            Vector2 at = target.Position + new Vector2(0f, target.AimHeight);
            if (vfx != null)
            {
                bool busy = vfx.ActiveCount > VfxService.Budget * BusyVfxShare;
                if (_settings.reducedFlashes)
                {
                    // Fewer, smaller, duller shards; ordinary hits skip them entirely when busy.
                    if (killed) vfx.Burst(at, ReducedKillColor, 3, 3.5f, 0.18f, 0.28f);
                    else if (!busy) vfx.Burst(at, ReducedHitColor, 1, 2.5f, 0.16f, 0.26f);
                }
                else if (killed) vfx.Burst(at, CritColor, busy ? 4 : 6, 5f, 0.22f);
                else if (!busy) vfx.Burst(at, PlayerHitColor, 3, 3.5f, 0.22f);
            }
            if (showNumber && _settings.damageNumbers) _numbers.Show(at, amount, killed, false, target);
            var cues = _ctx.Config.audio;
            if (killed && target.IsBoss && target.BossDefinition.deathSound != null) _audio.Play(target.BossDefinition.deathSound, target.Position);
            else if (killed) _audio.Play(target.Definition != null && target.Definition.deathSound != null ? target.Definition.deathSound : cues.enemyDeath, target.Position);
            else _audio.Play(cues.enemyHit, target.Position);
            if (target.IsBoss) _ctx.Clock.HitStop(_ctx.Combat.bossHitStopSeconds, 0.25f);
        }

        public void OnPlayerHit(float amount, Vector2 sourcePosition)
        {
            _audio.Play(_ctx.Config.audio.playerHurt, _ctx.Player.Position);
            Shake(_settings.reducedFlashes ? 0.3f : 0.45f);
            _ctx.Clock.HitStop(_ctx.Combat.playerHitStopSeconds, 0.15f);
            if (_settings.damageNumbers) _numbers.Show(_ctx.Player.AimPoint + new Vector2(0f, 0.5f), amount, false, true, _ctx.Player);
        }

        public void OnPlayerHealed(float amount)
        {
            if (amount >= 1f && _settings.damageNumbers) _numbers.ShowHeal(_ctx.Player.AimPoint + new Vector2(0f, 0.6f), amount);
        }

        public void Tick(float dt)
        {
            ApplySettings();
            _numbers.Tick(dt);
        }

        public void SyncViews(float frameDelta) => _numbers.Sync();

        public void DisposeRun()
        {
            _numbers.Destroy();
            RigView.ReducedFlashes = false;
        }
    }
}
