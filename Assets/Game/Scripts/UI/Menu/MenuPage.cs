using System;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>
    /// One full-screen page of the main menu. <see cref="Build"/> recreates every element from the
    /// current language (called once and again on every language change); <see cref="Refresh"/>
    /// rewrites values from live data and runs every time the page is shown, so prices, ownership
    /// and coin totals can never be stale (reference defect 13).
    /// </summary>
    public abstract class MenuPage
    {
        protected readonly MenuContext Ctx;
        /// <summary>Set by the navigator: opens another page or goes back.</summary>
        public MenuNavigator Navigator { get; internal set; }
        public VisualElement Root { get; }
        public abstract string Id { get; }

        protected MenuPage(MenuContext ctx)
        {
            Ctx = ctx;
            Root = new VisualElement();
            Root.AddToClassList("menu-page");
            Root.style.display = DisplayStyle.None;
        }

        public void Rebuild()
        {
            Root.Clear();
            Build();
            Refresh();
        }

        protected abstract void Build();
        public virtual void Refresh() { }
        /// <summary>Element focused when the page opens for keyboard/gamepad users.</summary>
        public abstract Focusable DefaultFocus { get; }
        public virtual void OnShown() { }
        public virtual void OnHidden() { }
        /// <summary>Return true when the page consumed Cancel itself (otherwise the navigator goes back).</summary>
        public virtual bool HandleCancel() => false;

        /// <summary>Standard header: title, coin total on the trailing side.</summary>
        protected VisualElement Header(string title, out Label coins)
        {
            var header = MenuContext.Box("menu-header");
            header.Add(Ctx.Label(title, "menu-page-title"));
            header.Add(MenuContext.Box("menu-spacer"));
            header.Add(Ctx.CoinBadge(out coins));
            return header;
        }

        protected Button BackButton(Action extra = null)
        {
            return Ctx.Button(Ctx.T("menu.back"), () =>
            {
                extra?.Invoke();
                Navigator?.Back();
            }, Id + "-back", silent: true, "menu-button--back");
        }
    }
}
