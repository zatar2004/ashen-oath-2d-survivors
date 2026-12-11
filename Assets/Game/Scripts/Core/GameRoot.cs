using System;
using AshenOath.Audio;
using AshenOath.Data;
using AshenOath.Input;
using AshenOath.Localization;
using AshenOath.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace AshenOath.Core
{
    /// <summary>
    /// Persistent services shared by every scene (config, save, settings, localization, audio,
    /// input, pause, scene flow). Created automatically before the first scene loads, so the menu
    /// and the arena can each be opened directly in the Editor.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance { get; private set; }

        public GameConfig Config { get; private set; }
        public SaveService Save { get; private set; }
        public LocalizationService Localization { get; private set; }
        public AudioService Audio { get; private set; }
        public InputService Input { get; private set; }
        public PauseService Pause { get; private set; }
        public SceneFlow Scenes { get; private set; }

        public SettingsData Settings => Save.Data.settings;
        public event Action SettingsChanged;

        // Enter Play Mode without domain reload keeps statics alive between sessions: reset them.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoCreate() => Ensure();

        public static GameRoot Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("[GameRoot]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameRoot>();
            Instance.Initialize();
            return Instance;
        }

        void Initialize()
        {
            Config = Resources.Load<GameConfig>(GameConfig.ResourcePath);
            if (Config == null)
            {
                Debug.LogError("[GameRoot] Resources/GameConfig is missing. Run 'Ashen Oath > Rebuild Content'.");
                Config = ScriptableObject.CreateInstance<GameConfig>();
            }
            Pause = new PauseService();
            Save = new SaveService(Application.persistentDataPath, Config);
            Save.Load();
            if (Save.RecoveredFromDamage) Debug.LogWarning($"[GameRoot] Save file was damaged and has been recovered ({Save.LastError}).");
            Localization = new LocalizationService();
            Localization.Initialize(Config.localization, Settings.locale);
            if (string.IsNullOrEmpty(Settings.locale))
            {
                Settings.locale = Localization.Locale;
                Save.Write();
            }
            Audio = gameObject.AddComponent<AudioService>();
            Audio.Initialize(Settings);
            Input = new InputService();
            Input.Initialize(Config.input);
            Scenes = new SceneFlow(this);
            CreateEventSystem();
            ApplyDisplaySettings();
            Application.focusChanged += OnFocusChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void CreateEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.transform.SetParent(transform, false);
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        void Update() => Input?.Update();

        void OnFocusChanged(bool focused)
        {
            if (!focused) Input?.ResetAll();
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Input?.ResetAll();

        public void NotifySettingsChanged(bool persist = true)
        {
            Audio.SetSettings(Settings);
            ApplyDisplaySettings();
            if (persist) Save.Write();
            SettingsChanged?.Invoke();
        }

        void ApplyDisplaySettings()
        {
            if (Application.isMobilePlatform || Application.isEditor) return;
            var mode = Settings.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.fullScreenMode != mode) Screen.fullScreenMode = mode;
        }

        void OnDestroy()
        {
            Application.focusChanged -= OnFocusChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Input?.Dispose();
            if (Instance == this) Instance = null;
        }
    }

    /// <summary>Scene transitions; the selected hero travels in the save and as a pending id.</summary>
    public sealed class SceneFlow
    {
        readonly GameRoot _root;

        /// <summary>Hero chosen for the next run; empty means "use the saved selection".</summary>
        public string PendingHeroId { get; private set; } = "";

        public SceneFlow(GameRoot root) { _root = root; }

        public void StartRun(string heroId)
        {
            PendingHeroId = heroId ?? "";
            Load(_root.Config.arenaScene);
        }

        public void RestartRun() => Load(_root.Config.arenaScene);

        public void ToMenu() => Load(_root.Config.menuScene);

        public string ConsumePendingHero()
        {
            string id = PendingHeroId;
            PendingHeroId = "";
            return id;
        }

        void Load(string sceneName)
        {
            _root.Pause.ReleaseAll();
            _root.Audio.StopAllSfx();
            SceneManager.LoadScene(sceneName);
        }
    }
}
