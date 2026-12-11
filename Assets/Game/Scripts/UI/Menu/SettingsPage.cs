using System;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>Main-menu Settings page: the shared <see cref="SettingsView"/> plus "Reset progress".</summary>
    public sealed class SettingsPage : MenuPage
    {
        public const string PageId = "settings";
        public override string Id => PageId;

        readonly SettingsView _view;
        Label _coins;
        Button _back;

        public SettingsPage(MenuContext ctx, Action progressReset) : base(ctx)
        {
            Root.AddToClassList("menu-page--settings");
            _view = new SettingsView(ctx, allowReset: true, progressReset: () =>
            {
                Refresh();
                progressReset?.Invoke();
            });
        }

        public override Focusable DefaultFocus => _view.FirstFocus ?? _back;

        protected override void Build()
        {
            Root.Add(Header(Ctx.T("settings.title"), out _coins));
            var frame = MenuContext.Box("menu-frame", "menu-settings-frame");
            _view.Build();
            frame.Add(_view.Scroll);
            Root.Add(frame);
            var footer = MenuContext.Box("menu-footer");
            _back = BackButton();
            footer.Add(_back);
            Root.Add(footer);
        }

        public override void OnShown() => _view.Sync();

        public override void Refresh() => Ctx.SetCoins(_coins);

        public override void OnHidden() => _view.Commit();
    }
}
