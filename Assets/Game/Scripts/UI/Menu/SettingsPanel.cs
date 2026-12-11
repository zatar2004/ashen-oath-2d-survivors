using System;
using System.Runtime.CompilerServices;
using AshenOath.Core;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>
    /// Settings as a modal overlay that any screen can open, e.g. a future "Settings" entry in the
    /// run's pause menu: <c>SettingsPanel.Open(hud.Screen)</c>. It holds its own pause token (so it
    /// never resumes the run when it closes while another overlay still pauses it), traps focus,
    /// closes on Cancel, saves on close and relabels itself on language changes. "Reset progress"
    /// is deliberately not offered here (main menu only).
    /// </summary>
    public sealed class SettingsPanel
    {
        static readonly ConditionalWeakTable<VisualElement, MenuContext> Contexts = new ConditionalWeakTable<VisualElement, MenuContext>();

        readonly MenuContext _ctx;
        readonly Overlay _overlay;
        readonly SettingsView _view;
        readonly Label _title;
        readonly Button _close;
        readonly Action _closed;
        Focusable _returnFocus;

        public bool IsOpen => _overlay.IsOpen;

        /// <summary>Opens the settings overlay on a UiFactory screen element. Returns null without a GameRoot.</summary>
        public static SettingsPanel Open(VisualElement screen, Action closed = null, bool pauseGame = true)
        {
            var root = GameRoot.Instance;
            if (screen == null || root == null) return null;
            var ctx = Contexts.GetValue(screen, s => new MenuContext(root, s, dialogsPause: pauseGame));
            var panel = new SettingsPanel(ctx, closed, pauseGame);
            panel.Show();
            return panel;
        }

        SettingsPanel(MenuContext ctx, Action closed, bool pauseGame)
        {
            _ctx = ctx;
            _closed = closed;
            _overlay = new Overlay(ctx.Screen, ctx.Root, this) { PausesGame = pauseGame };
            _overlay.Panel.AddToClassList("menu-settings-panel");
            _title = ctx.Label("", "ao-title");
            _overlay.Panel.Add(_title);
            _view = new SettingsView(ctx, allowReset: false, progressReset: null);
            _overlay.Panel.Add(_view.Scroll);
            _close = ctx.Button("", () => { ctx.PlayBack(); Close(); }, "settings-close", silent: true, "menu-button--back");
            _overlay.Panel.Add(_close);
            _overlay.OnCancel = Close; // Overlay plays the back sound for Cancel
        }

        void Relabel()
        {
            _title.text = _ctx.T("settings.title");
            _close.text = _ctx.T("settings.close");
            string focused = (_ctx.Screen.focusController?.focusedElement as VisualElement)?.name;
            _view.Build();
            if (IsOpen)
            {
                var target = !string.IsNullOrEmpty(focused) ? _overlay.Panel.Q(focused) : null;
                MenuNavigator.FocusSoon(target != null && target.focusable ? target : _view.FirstFocus);
            }
        }

        void Show()
        {
            _returnFocus = _ctx.Screen.focusController?.focusedElement;
            Relabel();
            _ctx.Root.Localization.Changed += Relabel;
            _overlay.DefaultFocus = _view.FirstFocus;
            _overlay.Open();
            FocusTrap.Push(_overlay.Panel, () => _view.FirstFocus);
            MenuNavigator.FocusSoon(_view.FirstFocus);
        }

        public void Close()
        {
            if (!_overlay.IsOpen) return;
            if (_ctx.Confirm.IsOpen) _ctx.Confirm.Close(false);
            _view.Commit();
            _ctx.Root.Localization.Changed -= Relabel;
            FocusTrap.Pop(_overlay.Panel);
            _overlay.Close();
            _overlay.Panel.parent?.RemoveFromHierarchy();
            if (_returnFocus is VisualElement ve && ve.panel != null && ve.enabledInHierarchy) ve.Focus();
            _closed?.Invoke();
        }
    }
}
