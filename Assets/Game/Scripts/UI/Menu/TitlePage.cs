using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>Title screen: game title, Play / Heroes / Upgrades / Settings / Credits / Quit, coins and current hero.</summary>
    public sealed class TitlePage : MenuPage
    {
        public const string PageId = "title";
        public override string Id => PageId;

        readonly Action<string> _openPage;
        readonly Action _play;
        Button _playButton, _quitButton;
        Label _coins, _hero;

        public TitlePage(MenuContext ctx, Action<string> openPage, Action play) : base(ctx)
        {
            _openPage = openPage;
            _play = play;
            Root.AddToClassList("menu-page--title");
        }

        public static bool ShowQuit =>
            !Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer;

        public override Focusable DefaultFocus => _playButton;

        protected override void Build()
        {
            var column = MenuContext.Box("menu-title-column");
            Root.Add(column);
            var logo = Resources.Load<Texture2D>("UI/logo");
            if (logo != null)
            {
                var image = MenuContext.Box("menu-logo");
                image.style.backgroundImage = new StyleBackground(logo);
                column.Add(image);
            }
            else
            {
                column.Add(Ctx.Label(Ctx.T("game.title"), "menu-title"));
                column.Add(Ctx.Label(Ctx.T("game.subtitle"), "menu-subtitle"));
                column.Add(MenuContext.Box("menu-title-rule"));
            }

            var buttons = MenuContext.Box("menu-buttons");
            column.Add(buttons);
            _playButton = Ctx.Button(Ctx.T("menu.play"), _play, "title-play", silent: false, "menu-button--primary");
            buttons.Add(_playButton);
            buttons.Add(Ctx.Button(Ctx.T("menu.heroes"), () => _openPage(HeroHallPage.PageId), "title-heroes"));
            buttons.Add(Ctx.Button(Ctx.T("menu.upgrades"), () => _openPage(UpgradesPage.PageId), "title-upgrades"));
            buttons.Add(Ctx.Button(Ctx.T("menu.settings"), () => _openPage(SettingsPage.PageId), "title-settings"));
            buttons.Add(Ctx.Button(Ctx.T("menu.credits"), () => _openPage(CreditsPage.PageId), "title-credits"));
            _quitButton = null;
            if (ShowQuit)
            {
                _quitButton = Ctx.Button(Ctx.T("menu.quit"), Quit, "title-quit");
                buttons.Add(_quitButton);
            }

            var footer = MenuContext.Box("menu-title-footer");
            footer.pickingMode = PickingMode.Ignore;
            footer.Add(Ctx.CoinBadge(out _coins));
            _hero = Ctx.Label("", "menu-title-hero");
            footer.Add(_hero);
            Root.Add(footer);

            var version = Ctx.Label(Ctx.F("menu.version", Application.version), "menu-version");
            version.pickingMode = PickingMode.Ignore;
            Root.Add(version);
        }

        public override void Refresh()
        {
            Ctx.SetCoins(_coins);
            var hero = Ctx.Root.Config.FindHero(Ctx.Root.Save.Data.selectedHero) ?? Ctx.Root.Config.defaultHero;
            _hero.text = hero != null ? Ctx.F("menu.selected_hero", Ctx.T(hero.nameKey)) : "";
        }

        /// <summary>Cancel on the title screen moves focus to Quit (desktop) instead of quitting outright.</summary>
        public override bool HandleCancel()
        {
            var target = (Focusable)_quitButton ?? _playButton;
            if (target != null && Ctx.Screen.focusController?.focusedElement != target)
            {
                Ctx.PlayBack();
                target.Focus();
            }
            return true;
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
