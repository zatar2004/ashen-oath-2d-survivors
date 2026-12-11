using System;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>
    /// In-game yes/no confirmation built on <see cref="Overlay"/> (full-screen backdrop, Cancel
    /// support, optional pause token). Focus is trapped inside while open and returned to the
    /// element that opened it afterwards. Texts are passed on every Show, so they always reflect
    /// the current language and live values (prices, coin totals).
    /// </summary>
    public sealed class ConfirmDialog
    {
        readonly MenuContext _ctx;
        Overlay _overlay;
        Label _title, _body;
        Button _yes, _no;
        Action _onYes, _onNo;
        Focusable _returnFocus;

        public ConfirmDialog(MenuContext ctx) { _ctx = ctx; }

        public bool IsOpen => _overlay != null && _overlay.IsOpen;

        void Ensure()
        {
            if (_overlay != null) return;
            _overlay = new Overlay(_ctx.Screen, _ctx.Root, this) { PausesGame = _ctx.DialogsPause };
            var panel = _overlay.Panel;
            panel.AddToClassList("menu-dialog");
            _title = _ctx.Label("", "ao-title", "menu-dialog-title");
            _body = _ctx.Label("", "menu-dialog-body");
            panel.Add(_title);
            panel.Add(_body);
            var row = MenuContext.Box("menu-dialog-buttons");
            _no = _ctx.Button("", () => { _ctx.PlayBack(); Close(false); }, "dialog-no", silent: true, "menu-dialog-button");
            _yes = _ctx.Button("", () => Close(true), "dialog-yes", silent: true, "menu-dialog-button", "menu-button--primary");
            row.Add(_no);
            row.Add(_yes);
            panel.Add(row);
            _overlay.OnCancel = () => Close(false);
        }

        /// <summary>The confirm callback plays its own result sound (purchase, denied...).</summary>
        /// <param name="destructive">Focus starts on the cancel button, so a stray Submit cannot confirm.</param>
        public void Show(string title, string body, string confirmText, string cancelText, Action onConfirm,
                         Action onCancel = null, bool destructive = false)
        {
            Ensure();
            if (_overlay.IsOpen) Close(false);
            _title.text = title;
            _body.text = body;
            _yes.text = confirmText;
            _no.text = cancelText;
            _yes.EnableInClassList("menu-button--danger", destructive);
            _onYes = onConfirm;
            _onNo = onCancel;
            _returnFocus = _ctx.Screen.focusController?.focusedElement;
            _overlay.DefaultFocus = destructive ? _no : _yes;
            _overlay.Open();
            FocusTrap.Push(_overlay.Panel, () => _overlay.DefaultFocus);
            MenuNavigator.FocusSoon(_overlay.DefaultFocus);
        }

        public void Close(bool confirmed)
        {
            if (_overlay == null || !_overlay.IsOpen) return;
            FocusTrap.Pop(_overlay.Panel);
            _overlay.Close();
            var callback = confirmed ? _onYes : _onNo;
            _onYes = null;
            _onNo = null;
            if (_returnFocus is VisualElement ve && ve.panel != null && ve.enabledInHierarchy && ve.focusable) ve.Focus();
            _returnFocus = null;
            callback?.Invoke();
        }

        /// <summary>Removes the dialog's elements (used when its screen is torn down).</summary>
        public void Dispose()
        {
            if (_overlay == null) return;
            if (_overlay.IsOpen) { FocusTrap.Pop(_overlay.Panel); _overlay.Close(); }
            _overlay.Panel.parent?.RemoveFromHierarchy();
            _overlay = null;
        }
    }
}
