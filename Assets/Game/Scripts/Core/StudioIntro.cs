using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace AshenOath.Core
{
    /// <summary>
    /// Plays the Snuggy Lap studio intro (StreamingAssets/snuggy-lap-intro.mp4, with its own sound)
    /// once when the game starts, full screen above the menu UI. Any key, click, touch or gamepad
    /// button after a short moment skips it. Menu music waits until it ends.
    /// </summary>
    public sealed class StudioIntro : MonoBehaviour
    {
        public const string FileName = "snuggy-lap-intro.mp4";
        public const string GameLogoFile = "ashen-oath-intro.mp4";
        const float SkipAfter = 0.6f;
        const float FadeOut = 0.35f;

        static bool _played;
        public static bool IsPlaying { get; private set; }

        VideoPlayer _player;
        RenderTexture _texture;
        UIDocument _doc;
        VisualElement _screen;
        float _age;
        float _fade = -1f;
        bool _started;
        string _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _played = false;
            IsPlaying = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_played) return;
            _played = true;
            var root = GameRoot.Ensure();
            if (root.Config == null || SceneManager.GetActiveScene().name != root.Config.menuScene) return;
            string path = Path.Combine(Application.streamingAssetsPath, FileName);
            if (!Application.isMobilePlatform && !File.Exists(path)) return;
            var go = new GameObject("[StudioIntro]");
            var intro = go.AddComponent<StudioIntro>();
            string logo = Path.Combine(Application.streamingAssetsPath, GameLogoFile);
            intro._next = Application.isMobilePlatform || File.Exists(logo) ? logo : null;
            intro.Begin(path, root);
        }

        void Begin(string path, GameRoot root)
        {
            IsPlaying = true;
            _texture = new RenderTexture(1920, 1080, 0) { name = "StudioIntro" };
            _player = gameObject.AddComponent<VideoPlayer>();
            _player.playOnAwake = false;
            _player.source = VideoSource.Url;
            _player.url = path;
            _player.isLooping = false;
            _player.renderMode = VideoRenderMode.RenderTexture;
            _player.targetTexture = _texture;
            _player.audioOutputMode = VideoAudioOutputMode.Direct;
            _player.SetDirectAudioVolume(0, Mathf.Clamp01(root.Settings.masterVolume));
            _player.loopPointReached += _ => { if (_next != null) PlayNext(); else StartFade(); };
            _player.errorReceived += (_, msg) => { Debug.LogWarning("[StudioIntro] " + msg); Finish(); };
            _player.prepareCompleted += p => { p.Play(); _started = true; };
            _player.Prepare();

            _doc = gameObject.AddComponent<UIDocument>();
            var settings = root.Config.ui.panelSettings != null ? Instantiate(root.Config.ui.panelSettings) : ScriptableObject.CreateInstance<PanelSettings>();
            settings.sortingOrder = 1000;   // panels sort by their settings: without this the menu panel draws over the video
            _doc.panelSettings = settings;
            _doc.sortingOrder = 1000;
            _screen = new VisualElement();
            _screen.style.position = Position.Absolute;
            _screen.style.left = 0; _screen.style.top = 0; _screen.style.right = 0; _screen.style.bottom = 0;
            _screen.style.backgroundColor = Color.white;
            _screen.style.backgroundImage = Background.FromRenderTexture(_texture);
            _screen.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            _doc.rootVisualElement.Add(_screen);
        }

        void Update()
        {
            var root = GameRoot.Instance;
            if (root != null && IsPlaying) root.Audio.PlayMusic(null, 0f);   // keep the menu music silent underneath
            _age += Time.unscaledDeltaTime;
            if (_fade < 0f && _age > SkipAfter && AnyInput()) StartFade();
            if (_fade < 0f && !_started && _age > 8f) StartFade();          // video never started
            if (_fade >= 0f)
            {
                _fade += Time.unscaledDeltaTime;
                float a = 1f - Mathf.Clamp01(_fade / FadeOut);
                _screen.style.opacity = a;
                if (_player != null) _player.SetDirectAudioVolume(0, a * (root != null ? root.Settings.masterVolume : 1f));
                if (_fade >= FadeOut) Finish();
            }
        }

        static bool AnyInput()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame);
        }

        /// <summary>Studio intro finished: play the game logo intro in the same player.</summary>
        void PlayNext()
        {
            string url = _next;
            _next = null;
            _started = false;
            _age = SkipAfter;   // a skip during the logo ends the whole sequence
            _player.Stop();
            _player.url = url;
            _player.Prepare();
        }

        void StartFade()
        {
            if (_fade < 0f) _fade = 0f;
        }

        void Finish()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            var root = GameRoot.Instance;
            if (root != null)
            {
                root.Input.ResetAll();
                root.Audio.PlayMusic(root.Config.audio.menuMusic);
            }
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            IsPlaying = false;
            if (_texture != null) { _texture.Release(); Destroy(_texture); }
        }
    }
}
