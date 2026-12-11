using System;
using System.Collections;
using System.Globalization;
using System.IO;
using AshenOath.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AshenOath.Core
{
    /// <summary>
    /// Verification mode for built players: launch with
    ///   AshenOath.exe -autocapture "C:\out" [-capturetimescale 4] [-capturerun 60]
    /// It starts a run from the menu, steers the hero in a wide circle, saves screenshots of the
    /// menu, early combat and later combat, writes a small report (frame times, counts), and quits.
    /// Screenshots come from the real game; nothing is staged.
    /// </summary>
    public sealed class AutoCapture : MonoBehaviour
    {
        string _dir;
        float _timeScale = 1f;
        float _runSeconds = 45f;
        bool _god;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string dir = Arg("-autocapture");
            if (string.IsNullOrEmpty(dir)) return;
            var go = new GameObject("[AutoCapture]");
            DontDestroyOnLoad(go);
            var cap = go.AddComponent<AutoCapture>();
            cap._dir = dir;
            if (float.TryParse(Arg("-capturetimescale"), NumberStyles.Float, CultureInfo.InvariantCulture, out var ts)) cap._timeScale = Mathf.Clamp(ts, 1f, 10f);
            cap._god = Array.IndexOf(Environment.GetCommandLineArgs(), "-capturegod") >= 0;
            if (float.TryParse(Arg("-capturerun"), NumberStyles.Float, CultureInfo.InvariantCulture, out var rs)) cap._runSeconds = Mathf.Max(5f, rs);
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
            var log = new System.Text.StringBuilder();
            log.AppendLine($"AutoCapture {DateTime.Now:yyyy-MM-dd HH:mm:ss}  screen {Screen.width}x{Screen.height}  {SystemInfo.graphicsDeviceName}  {SystemInfo.processorType}");
            while (StudioIntro.IsPlaying) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("01_menu", log);

            var root = GameRoot.Ensure();
            root.Settings.pauseOnFocusLoss = false;   // not saved; keeps unattended captures running
            Application.runInBackground = true;
            root.Scenes.StartRun(root.Save.Data.selectedHero);
            while (RunController.Active == null || RunController.Active.Context == null) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            var run = RunController.Active;

            float elapsed = 0f, worst = 0f, sum = 0f;
            int frames = 0;
            float nextShot = 4f;
            float cardWait = 0f;
            int shotIndex = 2;
            while (elapsed < _runSeconds && run != null && run.Context != null && run.Context.State == RunState.Playing)
            {
                if (!root.Pause.IsPaused) Time.timeScale = _timeScale;
                AutoPickCard(ref cardWait);
                // Verification only: -capturegod keeps the hero alive to reach the bosses.
                if (_god && run.Context.Player.Alive) run.Context.Player.Health = run.Context.PlayerStats.MaxHealth;
                float a = Time.unscaledTime * 0.35f;
                root.Input.TouchMove = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.9f;
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                sum += dt;
                frames++;
                if (elapsed > 2f) worst = Mathf.Max(worst, dt);
                if (elapsed >= nextShot)
                {
                    yield return Shot($"{shotIndex:00}_run_{run.Context.Clock.Time:000}s", log);
                    shotIndex++;
                    nextShot += Mathf.Max(6f, _runSeconds / 4f);
                }
                yield return null;
            }
            root.Input.TouchMove = Vector2.zero;
            if (run != null && run.Context != null)
            {
                var c = run.Context;
                log.AppendLine($"run state {c.State}, sim time {c.Clock.Time:F1}s, kills {c.Stats.Kills}, alive enemies {c.Enemies.AliveCount}, hp {c.Player.Health:F0}/{c.PlayerStats.MaxHealth:F0}, damage dealt {c.Stats.DamageDealt:F0}");
            }
            log.AppendLine($"frames {frames}, avg frame {(frames > 0 ? sum / frames * 1000f : 0f):F2} ms, worst {worst * 1000f:F1} ms");
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot($"{shotIndex:00}_end", log);
            File.WriteAllText(Path.Combine(_dir, "capture_report.txt"), log.ToString());
            Application.Quit();
        }

        /// <summary>The bot picks the first level-up / chest card after a short look (like a player would).</summary>
        static void AutoPickCard(ref float wait)
        {
            UnityEngine.UIElements.Button card = null;
            foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>())
            {
                card = doc.rootVisualElement?.Q<UnityEngine.UIElements.Button>(className: "lvl-card");
                if (card != null && card.resolvedStyle.display != UnityEngine.UIElements.DisplayStyle.None && card.panel != null
                    && IsShown(card)) break;
                card = null;
            }
            if (card == null) { wait = 0f; return; }
            wait += Time.unscaledDeltaTime;
            if (wait < 1.2f) return;
            wait = 0f;
            using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled())
            {
                e.target = card;
                card.SendEvent(e);
            }
        }

        static bool IsShown(UnityEngine.UIElements.VisualElement e)
        {
            for (var v = e; v != null; v = v.parent)
                if (v.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.None) return false;
            return true;
        }

        IEnumerator Shot(string name, System.Text.StringBuilder log)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_dir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            log.AppendLine($"shot {name} scene={SceneManager.GetActiveScene().name}");
            yield return null;
        }
    }
}
