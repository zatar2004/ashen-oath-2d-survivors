using System.Collections;
using System.Collections.Generic;
using AshenOath.Abilities;
using AshenOath.Combat;
using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Player;
using AshenOath.Spawning;
using AshenOath.UI;
using AshenOath.VFX;
using AshenOath.World;
using UnityEngine;

namespace AshenOath.Gameplay
{
    /// <summary>
    /// Drives one run in the Arena scene: builds the RunContext and its systems, steps the
    /// simulation on scaled time, syncs views, and resolves the outcome exactly once.
    /// Opening the Arena scene directly works: the hero falls back to the saved selection, then
    /// to the default hero.
    ///
    /// Tie rule: if the player and the final boss die in the same simulation step, the run is a
    /// Victory (the boss kill is checked first).
    /// </summary>
    public sealed class RunController : MonoBehaviour
    {
        public static RunController Active { get; private set; }

        public const string PauseOwnerMenu = "pause-menu";
        public const string PauseOwnerFocus = "focus-loss";

        GameRoot _root;
        RunContext _ctx;
        PlayerView _playerView;
        CameraRig _cameraRig;
        RunHud _hud;
        readonly float[] _steps = new float[12];
        bool _resolved;
        bool _finalBossKilled;
        bool _leaving;

        public RunContext Context => _ctx;
        public bool IsResolved => _resolved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;

        void Awake() => Active = this;

        void Start()
        {
            _root = GameRoot.Ensure();
            Begin();
        }

        HeroDefinition ResolveHero()
        {
            var cfg = _root.Config;
            string id = _root.Scenes.ConsumePendingHero();
            if (string.IsNullOrEmpty(id)) id = _root.Save.Data.selectedHero;
            var hero = cfg.FindHero(id);
            if (hero == null || (!_root.Save.OwnsHero(hero.id) && !TrailerRecorder.Recording)) hero = cfg.defaultHero;
            if (hero == null && cfg.heroes.Length > 0) hero = cfg.heroes[0];
            return hero;
        }

        void Begin()
        {
            var cfg = _root.Config;
            var hero = ResolveHero();
            if (hero == null || cfg.stage == null)
            {
                Debug.LogError("[Run] No hero or stage configured. Run 'Ashen Oath > Rebuild Content'.");
                enabled = false;
                return;
            }

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
            }
            if (!cam.TryGetComponent(out _cameraRig)) _cameraRig = cam.gameObject.AddComponent<CameraRig>();
            _cameraRig.ShakeScale = _root.Settings.screenShake;

            var world = new GameObject("World").transform;
            _ctx = new RunContext
            {
                Config = cfg,
                Combat = cfg.combat,
                Stage = cfg.stage,
                Hero = hero,
                Rng = new Rng(Rng.SeedFromTime()),
                Clock = new SimClock(),
                WorldRoot = world,
                Camera = _cameraRig,
                Stats = new RunStats(),
            };
            _ctx.Player = new PlayerUnit
            {
                Position = Vector2.zero,
                HurtRadius = cfg.combat.playerHurtRadius,
                BodyRadius = cfg.combat.playerBodyRadius,
            };
            _ctx.PlayerStats = new PlayerStats();
            _ctx.Damage = new DamageService(_ctx);
            _ctx.Enemies = new EnemySystem(_ctx, new EnemyViewFactory(world, cfg.art));
            _ctx.Abilities = new AbilitySystem(_ctx) { PermanentContributions = PermanentContributions(cfg) };
            _ctx.PlayerController = new PlayerController(_ctx);

            _ctx.Register(_ctx.PlayerController);
            _ctx.Register(_ctx.Enemies);
            _ctx.Register(_ctx.Abilities);
            _ctx.Register(new VfxService(_ctx, world, cfg.art));
            _ctx.Register(new HitFeedback(_ctx, _root.Audio, _root.Settings));
            _ctx.Register(new RunAudioAdapter(_root.Audio));
            var placer = new SpawnPlacer(_cameraRig, _ctx.Rng, cfg.stage.spawnBuffer, () => _ctx.Player.Position);
            _ctx.Register(new WaveDirector(_ctx, placer));
            RunExtensions.Install(_ctx);

            _ctx.Abilities.RecalculateStats();
            _ctx.Player.Health = _ctx.PlayerStats.MaxHealth;
            if (hero.startingAbilities != null)
                foreach (var def in hero.startingAbilities) if (def != null) _ctx.Abilities.AcquireOrUpgrade(def);

            var groundGo = new GameObject("Ground");
            groundGo.transform.SetParent(world, false);
            var ground = groundGo.AddComponent<GroundView>();
            ground.Build(cfg.art.groundTiles.Length > 0 ? cfg.art.groundTiles[0] : null, cfg.art.spriteMaterial, _cameraRig);

            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(world, false);
            _playerView = playerGo.AddComponent<PlayerView>();
            _playerView.Build(hero, cfg.art, _ctx.PlayerStats.MoveSpeed);
            _playerView.Bind(_ctx.Player);
            _cameraRig.Snap(_ctx.Player.Position + new Vector2(0f, 0.6f));
            _root.Audio.SetPanReference(() => _ctx != null ? _ctx.Player.Position.x : 0f);

            _hud = gameObject.AddComponent<RunHud>();
            _hud.Initialize(this, _root);

            _ctx.PlayerDied += OnPlayerDied;
            _ctx.BossKilled += OnBossKilled;
            _root.Input.PausePressed += OnPausePressed;
            _root.Input.GamepadDisconnected += OnGamepadDisconnected;
            Application.focusChanged += OnFocusChanged;

            _root.Save.NoteRunStarted();
            _root.Audio.Play(cfg.audio.runStart);
            _root.Audio.PlayMusic(cfg.stage.music != null ? cfg.stage.music : cfg.audio.arenaMusic);
            _ctx.State = RunState.Playing;
        }

        IReadOnlyList<PlayerStats.Contribution> PermanentContributions(GameConfig cfg)
        {
            var list = new List<PlayerStats.Contribution>();
            foreach (var up in cfg.permanentUpgrades)
            {
                if (up == null) continue;
                int rank = _root.Save.Data.RankOf(up.id);
                if (rank <= 0) continue;
                list.Add(new PlayerStats.Contribution { stat = up.stat, mode = up.mode, value = up.ValueAtRank(rank) });
            }
            return list;
        }

        void Update()
        {
            if (_ctx == null) return;
            _ctx.PlayerController.MoveInput = _root.Input.Move;
            if (_ctx.State != RunState.Playing || _root.Pause.IsPaused) return;

            int n = _ctx.Clock.BuildSteps(Time.deltaTime, Time.unscaledDeltaTime, _steps);
            for (int i = 0; i < n; i++)
            {
                _ctx.Clock.Advance(_steps[i]);
                _ctx.Stats.SurvivalTime = _ctx.Clock.Time;
                _ctx.Tick(_steps[i]);
                ResolveEndOfStep();
                if (_ctx.State != RunState.Playing) break;
            }
        }

        void LateUpdate()
        {
            if (_ctx == null) return;
            float dt = Time.deltaTime;
            _playerView.Sync(dt);
            _ctx.SyncViews(dt);
            _cameraRig.Follow(_ctx.Player.Position + new Vector2(0f, 0.6f), _ctx.Player.Velocity);
        }

        void OnBossKilled(BossDefinition def, EnemyUnit unit)
        {
            if (def != null && def == _ctx.Stage.finalBoss) _finalBossKilled = true;
        }

        void OnPlayerDied()
        {
            _root.Audio.Play(_ctx.Config.audio.playerDeath);
        }

        void ResolveEndOfStep()
        {
            if (_resolved) return;
            if (_finalBossKilled) Resolve(RunOutcome.Victory);
            else if (!_ctx.Player.Alive) Resolve(RunOutcome.Defeat);
        }

        /// <summary>Ends the run once; the payout is idempotent per run id in the save as well.</summary>
        void Resolve(RunOutcome outcome)
        {
            if (_resolved) return;
            _resolved = true;
            _ctx.Outcome = outcome;
            _ctx.State = outcome == RunOutcome.Victory ? RunState.Victory : RunState.Defeat;
            bool victory = outcome == RunOutcome.Victory;
            _root.Save.ApplyRunResult(_ctx.RunId, _ctx.Stats.CoinsCollected, victory, _ctx.Stats.Kills,
                                      _ctx.Stats.SurvivalTime, completed: true);
            _root.Audio.PlayMusic(null, 1.5f);
            _root.Audio.Play(victory ? _ctx.Config.audio.victory : _ctx.Config.audio.defeat);
            StartCoroutine(ShowResultsAfter(victory ? 1.8f : 1.6f));
        }

        IEnumerator ShowResultsAfter(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                // keep animating the death / victory presentation
                yield return null;
            }
            _hud.ShowResults(_ctx);
        }

        /// <summary>
        /// Abandoning a run (restart or menu from pause) keeps the coins collected so far, once:
        /// the payout uses the same run id as a normal result, so it can never be claimed twice.
        /// </summary>
        void PayOutAbandoned()
        {
            if (_resolved) return;
            _resolved = true;
            _ctx.Outcome = RunOutcome.Abandoned;
            _ctx.State = RunState.Ended;
            _root.Save.ApplyRunResult(_ctx.RunId, _ctx.Stats.CoinsCollected, false, _ctx.Stats.Kills,
                                      _ctx.Stats.SurvivalTime, completed: false);
        }

        public void Restart()
        {
            if (_leaving) return;
            _leaving = true;
            PayOutAbandoned();
            _root.Scenes.RestartRun();
        }

        public void ReturnToMenu()
        {
            if (_leaving) return;
            _leaving = true;
            PayOutAbandoned();
            _root.Scenes.ToMenu();
        }

        void OnPausePressed()
        {
            if (_ctx == null || _ctx.State != RunState.Playing) return;
            _hud.TogglePauseMenu();
        }

        void OnGamepadDisconnected()
        {
            if (_ctx != null && _ctx.State == RunState.Playing) _hud.OpenPauseMenu();
        }

        void OnFocusChanged(bool focused)
        {
            if (_ctx == null || _ctx.State != RunState.Playing) return;
            if (!focused && _root.Settings.pauseOnFocusLoss) _hud.OpenPauseMenu();
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            Application.focusChanged -= OnFocusChanged;
            if (_root != null)
            {
                _root.Input.PausePressed -= OnPausePressed;
                _root.Input.GamepadDisconnected -= OnGamepadDisconnected;
                _root.Pause.ReleaseAll();
            }
            _ctx?.Dispose();
            _ctx = null;
        }
    }

    /// <summary>
    /// Hook for systems added by later milestones (pickups, chests, level-ups, bosses...). Each
    /// installer registers its systems with the context; RunController calls them all at start.
    /// </summary>
    public static class RunExtensions
    {
        static readonly List<System.Action<RunContext>> Installers = new List<System.Action<RunContext>>();

        public static void Register(System.Action<RunContext> installer)
        {
            if (!Installers.Contains(installer)) Installers.Add(installer);
        }

        public static void Install(RunContext ctx)
        {
            foreach (var installer in Installers) installer(ctx);
        }
    }

    sealed class RunAudioAdapter : IRunAudio
    {
        readonly Audio.AudioService _audio;
        public RunAudioAdapter(Audio.AudioService audio) { _audio = audio; }
        public void Play(AudioCue cue, Vector2 worldPosition) => _audio.Play(cue, worldPosition);
    }
}
