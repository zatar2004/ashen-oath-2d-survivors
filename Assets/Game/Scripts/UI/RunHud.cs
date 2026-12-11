using AshenOath.Core;
using AshenOath.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI
{
    /// <summary>
    /// In-run interface built with UI Toolkit: health and experience bars, timer, kills, coins,
    /// pause menu and results. Overlays own a pause token each, so closing one never resumes the
    /// game while another still needs it frozen.
    /// </summary>
    public sealed class RunHud : MonoBehaviour
    {
        RunController _run;
        GameRoot _root;
        UIDocument _doc;
        VisualElement _screen;
        VisualElement _hpFill, _xpFill;
        Label _hpText, _timer, _kills, _coins, _level;
        Overlay _pause;
        Overlay _results;
        VisualElement _bossBar, _bossFill;
        Label _bossName;

        public VisualElement Screen => _screen;
        public UIDocument Document => _doc;

        public void Initialize(RunController run, GameRoot root)
        {
            _run = run;
            _root = root;
            _doc = UiFactory.CreateDocument(gameObject, root.Config, sortingOrder: 10);
            _screen = UiFactory.Screen(_doc, root);
            BuildHud();
            _pause = new Overlay(_screen, root, RunController.PauseOwnerMenu);
            BuildPause();
            _results = new Overlay(_screen, root, "results");
            _root.Localization.Changed += Relabel;
        }

        string T(string key) => _root.Localization.Get(key);

        void BuildHud()
        {
            var top = new VisualElement();
            top.AddToClassList("hud-top");
            _screen.Add(top);

            var xp = UiFactory.Bar("hud-xp", out _xpFill);
            top.Add(xp);
            _level = new Label();
            _level.AddToClassList("hud-level");
            xp.Add(_level);

            var row = new VisualElement();
            row.AddToClassList("hud-row");
            top.Add(row);

            // Left column: health bar with the run's coin purse right under it (top-left corner).
            var left = new VisualElement();
            left.AddToClassList("hud-left");
            row.Add(left);
            var hp = UiFactory.Bar("hud-hp", out _hpFill);
            _hpText = new Label();
            _hpText.AddToClassList("hud-bar-text");
            hp.Add(_hpText);
            left.Add(hp);
            var purse = new VisualElement();
            purse.AddToClassList("hud-coins");
            var coinIcon = new VisualElement();
            coinIcon.AddToClassList("hud-coin-icon");
            var coinSprites = _root.Config.art.coinSprites;
            if (coinSprites != null && coinSprites.Length > 0 && coinSprites[0] != null)
                coinIcon.style.backgroundImage = new StyleBackground(coinSprites[0]);
            _coins = new Label();
            _coins.AddToClassList("hud-coin-text");
            purse.Add(coinIcon);
            purse.Add(_coins);
            left.Add(purse);

            _timer = new Label();
            _timer.AddToClassList("hud-timer");
            row.Add(_timer);

            var counters = new VisualElement();
            counters.AddToClassList("hud-counters");
            _kills = new Label();
            _kills.AddToClassList("hud-counter");
            counters.Add(_kills);
            row.Add(counters);

            var pauseButton = new Button(TogglePauseMenu) { text = "II" };
            pauseButton.AddToClassList("hud-pause-button");
            pauseButton.focusable = false;
            row.Add(pauseButton);

            _bossBar = new VisualElement();
            _bossBar.AddToClassList("hud-boss");
            _bossName = new Label();
            _bossName.AddToClassList("hud-boss-name");
            var bossBar = UiFactory.Bar("hud-boss-bar", out _bossFill);
            _bossBar.Add(_bossName);
            _bossBar.Add(bossBar);
            _bossBar.style.display = DisplayStyle.None;
            _screen.Add(_bossBar);
        }

        void BuildPause()
        {
            _pause.Panel.Clear();
            _pause.Title(T("pause.title"));
            var resume = _pause.AddButton(T("pause.resume"), () => _pause.Close());
            _pause.AddButton(T("pause.settings"), OpenSettings);
            _pause.AddButton(T("pause.restart"), () => _run.Restart());
            _pause.AddButton(T("pause.menu"), () => _run.ReturnToMenu());
            _pause.DefaultFocus = resume;
            _pause.OnCancel = () => _pause.Close();
        }

        void Relabel()
        {
            bool open = _pause.IsOpen;
            BuildPause();
            if (open) _pause.Open();
        }

        bool _settingsOpen;

        void OpenSettings()
        {
            if (_settingsOpen) return;
            _settingsOpen = true;
            // The panel holds its own pause token and handles Cancel; the pause menu stays open beneath it.
            Menu.SettingsPanel.Open(_screen, () => { _settingsOpen = false; _pause.DefaultFocus?.Focus(); });
        }

        public void TogglePauseMenu()
        {
            if (_run.IsResolved || _settingsOpen) return;
            if (_pause.IsOpen) _pause.Close();
            else if (!Overlay.AnyOpenExcept(_pause)) _pause.Open();
        }

        public void OpenPauseMenu()
        {
            if (_run.IsResolved || _pause.IsOpen) return;
            _pause.Open();
        }

        public void ShowBoss(string name, float fraction)
        {
            _bossBar.style.display = DisplayStyle.Flex;
            _bossName.text = name;
            _bossFill.style.width = Length.Percent(Mathf.Clamp01(fraction) * 100f);
        }

        public void HideBoss() => _bossBar.style.display = DisplayStyle.None;

        public void ShowResults(RunContext ctx)
        {
            _pause.Close();
            _results.Panel.Clear();
            bool victory = ctx.Outcome == RunOutcome.Victory;
            _results.Title(T(victory ? "results.victory" : "results.defeat"));
            _results.Panel.AddToClassList(victory ? "results-victory" : "results-defeat");
            var heroName = T(ctx.Hero.nameKey);
            _results.Line(T("results.hero"), heroName);
            _results.Line(T("results.time"), FormatTime(ctx.Stats.SurvivalTime));
            _results.Line(T("results.kills"), ctx.Stats.Kills.ToString());
            _results.Line(T("results.damage_dealt"), Mathf.RoundToInt(ctx.Stats.DamageDealt).ToString());
            _results.Line(T("results.damage_taken"), Mathf.RoundToInt(ctx.Stats.DamageTaken).ToString());
            _results.Line(T("results.coins"), ctx.Stats.CoinsCollected.ToString());
            _results.Line(T("results.level"), ctx.Stats.Level.ToString());
            var abilities = new System.Text.StringBuilder();
            foreach (var a in ctx.Abilities.Owned)
            {
                if (abilities.Length > 0) abilities.Append(", ");
                abilities.Append(T(a.Definition.nameKey)).Append(' ').Append(a.Level);
            }
            _results.Line(T("results.abilities"), abilities.ToString(), wide: true);
            var again = _results.AddButton(T("results.restart"), () => _run.Restart());
            _results.AddButton(T("results.menu"), () => _run.ReturnToMenu());
            _results.DefaultFocus = again;
            _results.OnCancel = null;
            _results.Open();
        }

        public static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }

        void Update()
        {
            var ctx = _run.Context;
            if (ctx == null || _screen == null) return;
            var p = ctx.Player;
            float max = Mathf.Max(1f, ctx.PlayerStats.MaxHealth);
            _hpFill.style.width = Length.Percent(Mathf.Clamp01(p.Health / max) * 100f);
            _hpText.text = $"{Mathf.CeilToInt(p.Health)} / {Mathf.CeilToInt(max)}";
            _timer.text = FormatTime(ctx.Clock.Time);
            _kills.text = $"{T("hud.kills")} {ctx.Stats.Kills}";
            _coins.text = ctx.Stats.CoinsCollected.ToString();
            var levels = ctx.Get<ILevelProgress>();
            if (levels != null)
            {
                _xpFill.style.width = Length.Percent(Mathf.Clamp01(levels.Progress) * 100f);
                _level.text = _root.Localization.Format("hud.level", levels.Level);
            }
            else
            {
                _xpFill.style.width = Length.Percent(0f);
                _level.text = _root.Localization.Format("hud.level", 1);
            }
        }

        void OnDestroy()
        {
            if (_root != null) _root.Localization.Changed -= Relabel;
            _pause?.Close();
            _results?.Close();
        }
    }

    /// <summary>Exposed by the level system so the HUD can draw the experience bar.</summary>
    public interface ILevelProgress
    {
        int Level { get; }
        float Progress { get; }
    }
}
