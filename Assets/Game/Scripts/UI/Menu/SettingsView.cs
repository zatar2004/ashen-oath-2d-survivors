using System;
using System.Collections.Generic;
using AshenOath.Core;
using AshenOath.Save;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>
    /// The settings list, shared by the main-menu Settings page and <see cref="SettingsPanel"/>.
    /// Every change applies immediately through GameRoot.NotifySettingsChanged (volumes, UI scale,
    /// fullscreen, touch mode...) and is written to disk shortly after the last change and again
    /// when the view closes, so dragging a slider does not hammer the save file.
    /// </summary>
    public sealed class SettingsView
    {
        static readonly float[] UiScales = { 0.85f, 0.9f, 0.95f, 1f, 1.05f, 1.1f, 1.15f, 1.2f, 1.25f };
        const long SaveDelayMs = 800;

        readonly MenuContext _ctx;
        readonly bool _allowReset;
        readonly Action _progressReset;
        readonly List<SettingRow> _rows = new List<SettingRow>();
        IVisualElementScheduledItem _pendingSave;
        Label _status;
        bool _dirty;

        public ScrollView Scroll { get; }
        public Focusable FirstFocus => _rows.Count > 0 ? _rows[0] : null;

        GameRoot Root => _ctx.Root;
        SettingsData S => _ctx.Root.Settings;

        /// <param name="allowReset">Offer "Reset progress" (main menu only; never in the middle of a run).</param>
        public SettingsView(MenuContext ctx, bool allowReset, Action progressReset)
        {
            _ctx = ctx;
            _allowReset = allowReset;
            _progressReset = progressReset;
            Scroll = new ScrollView(ScrollViewMode.Vertical);
            Scroll.AddToClassList("menu-scroll");
            Scroll.AddToClassList("menu-settings");
            Scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            MenuContext.KeepFocusVisible(Scroll);
            Scroll.RegisterCallback<DetachFromPanelEvent>(_ => Commit());
        }

        public static bool SupportsFullscreen =>
            !Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer;

        public void Build()
        {
            Scroll.Clear();
            _rows.Clear();

            Section("settings.section.audio");
            Add(new SliderRow(_ctx, "master", _ctx.T("settings.master"), () => S.masterVolume, v => { S.masterVolume = v; Changed(); }));
            Add(new SliderRow(_ctx, "music", _ctx.T("settings.music"), () => S.musicVolume, v => { S.musicVolume = v; Changed(); }));
            Add(new SliderRow(_ctx, "sfx", _ctx.T("settings.sfx"), () => S.sfxVolume, v => { S.sfxVolume = v; Changed(); }));

            Section("settings.section.display");
            if (SupportsFullscreen)
                Add(new ToggleRow(_ctx, "fullscreen", _ctx.T("settings.fullscreen"), () => S.fullscreen, v => { S.fullscreen = v; Changed(); }));
            Add(new CycleRow(_ctx, "ui_scale", _ctx.T("settings.ui_scale"), UiScales.Length,
                             i => _ctx.F("settings.percent", Mathf.RoundToInt(UiScales[i] * 100f)),
                             () => NearestScaleIndex(S.uiScale),
                             i => { S.uiScale = UiScales[i]; Changed(); }));
            Add(new SliderRow(_ctx, "screen_shake", _ctx.T("settings.screen_shake"), () => S.screenShake, v => { S.screenShake = v; Changed(); }, 0.1f));
            Add(new ToggleRow(_ctx, "reduced_flashes", _ctx.T("settings.reduced_flashes"), () => S.reducedFlashes, v => { S.reducedFlashes = v; Changed(); }));
            Add(new ToggleRow(_ctx, "damage_numbers", _ctx.T("settings.damage_numbers"), () => S.damageNumbers, v => { S.damageNumbers = v; Changed(); }));

            Section("settings.section.language");
            var locales = Root.Localization.Locales;
            Add(new CycleRow(_ctx, "language", _ctx.T("settings.language"), locales.Count,
                             i => locales.Count > 0 ? (string.IsNullOrEmpty(locales[i].DisplayName) ? locales[i].Code : locales[i].DisplayName) : "-",
                             () => LocaleIndex(),
                             SetLanguage));

            Section("settings.section.controls");
            Add(new CycleRow(_ctx, "touch", _ctx.T("settings.touch"), 3,
                             i => _ctx.T(i == 1 ? "settings.touch.on" : i == 2 ? "settings.touch.off" : "settings.touch.auto"),
                             () => Mathf.Clamp(S.touchControls, 0, 2),
                             i => { S.touchControls = i; Changed(); }));
            Add(new ToggleRow(_ctx, "pause_focus", _ctx.T("settings.pause_focus"), () => S.pauseOnFocusLoss, v => { S.pauseOnFocusLoss = v; Changed(); }));

            if (_allowReset)
            {
                Section("settings.section.progress");
                var resetRow = MenuContext.Box("menu-setting", "menu-setting--action");
                var info = _ctx.Label(_ctx.T("settings.reset_hint"), "menu-setting-label", "menu-setting-hint");
                info.pickingMode = PickingMode.Ignore;
                resetRow.Add(info);
                var reset = _ctx.Button(_ctx.T("settings.reset"), AskReset, "setting-reset", silent: false, "menu-button--danger", "menu-button--inline");
                resetRow.Add(reset);
                Scroll.Add(resetRow);
                _status = _ctx.Label("", "menu-status");
                Scroll.Add(_status);
            }
        }

        void Section(string key)
        {
            var l = _ctx.Label(_ctx.T(key), "menu-section-title");
            l.pickingMode = PickingMode.Ignore;
            Scroll.Add(l);
        }

        void Add(SettingRow row)
        {
            _rows.Add(row);
            Scroll.Add(row);
        }

        /// <summary>Re-reads every row from the settings (after a reset or an external change).</summary>
        public void Sync()
        {
            foreach (var r in _rows) r.Sync();
            if (_status != null) _status.text = "";
        }

        static int NearestScaleIndex(float scale)
        {
            int best = 0;
            for (int i = 1; i < UiScales.Length; i++)
                if (Mathf.Abs(UiScales[i] - scale) < Mathf.Abs(UiScales[best] - scale)) best = i;
            return best;
        }

        int LocaleIndex()
        {
            var locales = Root.Localization.Locales;
            string code = string.IsNullOrEmpty(S.locale) ? Root.Localization.Locale : S.locale;
            for (int i = 0; i < locales.Count; i++) if (locales[i].Code == code) return i;
            return 0;
        }

        void SetLanguage(int index)
        {
            var locales = Root.Localization.Locales;
            if (index < 0 || index >= locales.Count) return;
            string code = locales[index].Code;
            S.locale = code;
            Commit(force: true);
            // Apply after the current event: changing the locale rebuilds the screens, including this row.
            Scroll.schedule.Execute(() => Root.Localization.SetLocale(code));
        }

        void Changed()
        {
            Root.NotifySettingsChanged(persist: false);
            _dirty = true;
            if (_pendingSave == null) _pendingSave = Scroll.schedule.Execute(() => Commit()).StartingIn(SaveDelayMs);
            else _pendingSave.ExecuteLater(SaveDelayMs);
        }

        /// <summary>Writes pending changes to disk (also called when the view closes).</summary>
        public void Commit(bool force = false)
        {
            _pendingSave?.Pause();
            if (!_dirty && !force) return;
            _dirty = false;
            Root.NotifySettingsChanged(persist: true);
        }

        void AskReset()
        {
            _ctx.Confirm.Show(_ctx.T("settings.reset_title"), _ctx.T("settings.reset_body"),
                              _ctx.T("settings.reset_yes"), _ctx.T("common.cancel"),
                              () =>
                              {
                                  Commit();
                                  Root.Save.ResetProgress();
                                  _ctx.PlayConfirm();
                                  Sync();
                                  if (_status != null) _status.text = _ctx.T("settings.reset_done");
                                  _progressReset?.Invoke();
                              },
                              destructive: true);
        }
    }
}
