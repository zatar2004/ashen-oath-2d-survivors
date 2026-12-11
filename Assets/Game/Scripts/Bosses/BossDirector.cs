using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;

namespace AshenOath.Bosses
{
    /// <summary>
    /// Boss presentation and housekeeping: arrival sound and camera shake for every boss, the boss
    /// music for the final boss, and cleanup of attacks whose boss died (telegraphs, held poses).
    /// </summary>
    public sealed class BossDirector : IRunSystem, IRunDisposable
    {
        readonly RunContext _ctx;
        readonly BossBrain _brain;

        public int Order => SystemOrder.Bosses;
        public BossBrain Brain => _brain;

        public BossDirector(RunContext ctx, BossBrain brain)
        {
            _ctx = ctx;
            _brain = brain;
            _ctx.BossSpawned += OnBossSpawned;
        }

        void OnBossSpawned(BossDefinition def, EnemyUnit unit)
        {
            if (def == null) return;
            var root = GameRoot.Instance;
            var arrival = def.arrivalSound != null ? def.arrivalSound : _ctx.Config.audio.bossArrival;
            if (root != null && arrival != null) root.Audio.Play(arrival);   // global event: not positional
            if (_ctx.Camera != null) _ctx.Camera.AddShake(0.35f);

            if (def == _ctx.Stage.finalBoss && root != null)
            {
                var music = _ctx.Stage.bossMusic != null ? _ctx.Stage.bossMusic : _ctx.Config.audio.bossMusic;
                if (music != null) root.Audio.PlayMusic(music);
            }
        }

        public void Tick(float dt) => _brain.CancelDead();

        public void DisposeRun()
        {
            _ctx.BossSpawned -= OnBossSpawned;
            _brain.CancelAll();
        }
    }
}
