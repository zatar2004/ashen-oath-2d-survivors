using System;
using System.Collections;
using System.Globalization;
using System.IO;
using AshenOath.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.Core
{
    /// <summary>
    /// Records real gameplay for trailers, frame by frame at a fixed 30 fps (Time.captureFramerate),
    /// so footage is smooth regardless of machine speed. Launch the built game with
    ///   AshenOath.exe -trailer "C:\out" -recfrom 285 -recfor 40 [-recmenu 3] [-recseed 7]
    /// It optionally records the main menu, starts a run, fast-forwards (unrecorded) to -recfrom
    /// seconds of game time, then writes frame_00000.jpg… for -recfor seconds of game time and
    /// quits. The hero is kept alive and steered by a simple wandering bot that also picks the
    /// first level-up card, so every frame is the real game.
    ///
    /// Vertical footage for reels: add -recrt 1440x2560 [-recortho 7]. The gameplay camera then renders
    /// straight into a portrait texture at that size (no HUD or menus, no upscaling, sound muted), and
    /// paused level-up frames are skipped so the footage never freezes. The window can stay small:
    /// use a 16:9 size such as -screen-width 640 -screen-height 360 -screen-fullscreen 0.
    /// </summary>
    public sealed class TrailerRecorder : MonoBehaviour
    {
        const int Fps = 30;
        public static bool Recording { get; private set; }
        /// <summary>The recording bot is kept alive through constant hits; in portrait footage the hero stays readable instead of flashing white.</summary>
        public static bool HideHeroFlash { get; private set; }
        string _dir;
        float _from;
        float _for = 30f;
        float _menuSeconds;
        int _frame;
        float _seed;
        int _rtWidth, _rtHeight;
        float _rtOrtho = 7f;
        RenderTexture _rt;
        Texture2D _rtRead;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string dir = Arg("-trailer");
            if (string.IsNullOrEmpty(dir)) return;
            Recording = true;
            var go = new GameObject("[TrailerRecorder]");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<TrailerRecorder>();
            r._dir = dir;
            float.TryParse(Arg("-recfrom") ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture, out r._from);
            float.TryParse(Arg("-recfor") ?? "30", NumberStyles.Float, CultureInfo.InvariantCulture, out r._for);
            float.TryParse(Arg("-recmenu") ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture, out r._menuSeconds);
            float.TryParse(Arg("-recseed") ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture, out r._seed);
            float.TryParse(Arg("-recortho") ?? "7", NumberStyles.Float, CultureInfo.InvariantCulture, out r._rtOrtho);
            var size = (Arg("-recrt") ?? "").Split('x');
            if (size.Length == 2)
            {
                int.TryParse(size[0], out r._rtWidth);
                int.TryParse(size[1], out r._rtHeight);
            }
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_dir);
            var root = GameRoot.Ensure();
            root.Settings.pauseOnFocusLoss = false;
            Application.runInBackground = true;
            while (StudioIntro.IsPlaying) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);

            if (_menuSeconds > 0f)
            {
                Time.captureFramerate = Fps;
                int n = Mathf.RoundToInt(_menuSeconds * Fps);
                for (int i = 0; i < n; i++) yield return Capture();
                Time.captureFramerate = 0;
            }

            root.Scenes.StartRun(Arg("-rechero") ?? root.Save.Data.selectedHero);   // -rechero bypasses ownership for recording
            while (RunController.Active == null || RunController.Active.Context == null) yield return null;
            var run = RunController.Active;
            int cardFrames = 0;

            // Fast-forward (not recorded).
            while (run.Context != null && run.Context.Clock.Time < _from && run.Context.State == RunState.Playing)
            {
                if (!root.Pause.IsPaused) Time.timeScale = 12f;
                Drive(root, run, ref cardFrames, recording: false);
                yield return null;
            }
            Time.timeScale = 1f;
            BeginPortrait();

            // Record.
            Time.captureFramerate = Fps;
            int total = Mathf.RoundToInt(_for * Fps);
            int skipped = 0;
            for (int i = 0; i < total && run != null; i++)
            {
                if (run.Context != null && run.Context.State == RunState.Playing) Drive(root, run, ref cardFrames, recording: true);
                else root.Input.TouchMove = Vector2.zero;
                if (_rt != null && root.Pause.IsPaused && skipped < 300)
                {
                    // Level-up cards pause the game; the portrait stream has no UI, so don't record frozen frames.
                    skipped++;
                    i--;
                    yield return null;
                    continue;
                }
                skipped = 0;
                yield return Capture();
            }
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(_dir, "done.txt"), $"{_frame} frames");
            Application.Quit();
        }

        void Drive(GameRoot root, RunController run, ref int cardFrames, bool recording)
        {
            var ctx = run.Context;
            if (ctx.Player.Alive) ctx.Player.Health = ctx.PlayerStats.MaxHealth;
            // Wandering, readable movement: two slow sines plus a pull back toward the start area.
            float t = ctx.Clock.Time + _seed * 17f;
            Vector2 wander = new Vector2(Mathf.Sin(t * 0.37f) + 0.5f * Mathf.Sin(t * 0.91f + 1.3f),
                                         Mathf.Cos(t * 0.29f) + 0.5f * Mathf.Sin(t * 0.67f + 0.4f));
            Vector2 home = -ctx.Player.Position * 0.04f;
            Vector2 move = wander + home;
            root.Input.TouchMove = move.sqrMagnitude > 1f ? move.normalized * 0.85f : move * 0.85f;

            var card = FindCard();
            if (card == null) { cardFrames = 0; return; }
            cardFrames++;
            if (cardFrames < (recording && _rt == null ? 40 : 3)) return;
            cardFrames = 0;
            using (var e = NavigationSubmitEvent.GetPooled())
            {
                e.target = card;
                card.SendEvent(e);
            }
        }

        static Button FindCard()
        {
            foreach (var doc in FindObjectsByType<UIDocument>())
            {
                var card = doc.rootVisualElement?.Q<Button>(className: "lvl-card");
                if (card == null || card.panel == null) continue;
                bool shown = true;
                for (VisualElement v = card; v != null; v = v.parent)
                    if (v.resolvedStyle.display == DisplayStyle.None) { shown = false; break; }
                if (shown) return card;
            }
            return null;
        }

        void BeginPortrait()
        {
            if (_rtWidth <= 0 || _rtHeight <= 0) return;
            var rig = FindAnyObjectByType<AshenOath.World.CameraRig>();
            if (rig == null || rig.Camera == null) return;
            AudioListener.volume = 0f;
            HideHeroFlash = true;
            _rt = new RenderTexture(_rtWidth, _rtHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _rt.Create();
            _rtRead = new Texture2D(_rtWidth, _rtHeight, TextureFormat.RGB24, false, false);
            rig.Camera.targetTexture = _rt;
            rig.Camera.orthographicSize = _rtOrtho;   // spawn and ground extents stay landscape, as in normal play
        }

        IEnumerator Capture()
        {
            yield return new WaitForEndOfFrame();
            if (_rt != null)
            {
                var previous = RenderTexture.active;
                RenderTexture.active = _rt;
                _rtRead.ReadPixels(new Rect(0, 0, _rtWidth, _rtHeight), 0, 0);
                _rtRead.Apply(false);
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(_dir, $"frame_{_frame:00000}.jpg"), _rtRead.EncodeToJPG(93));
                _frame++;
                yield break;
            }
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(_dir, $"frame_{_frame:00000}.jpg"), tex.EncodeToJPG(92));
            Destroy(tex);
            _frame++;
        }
    }
}
