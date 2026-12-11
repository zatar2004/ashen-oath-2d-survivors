using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>Credits: original game, font licences (SIL OFL), the MIT reference project and tools.</summary>
    public sealed class CreditsPage : MenuPage
    {
        public const string PageId = "credits";
        public override string Id => PageId;

        // Each entry: section heading key, then body line keys.
        static readonly string[][] Sections =
        {
            new[] { "credits.game.heading", "credits.game.body" },
            new[] { "credits.fonts.heading", "credits.fonts.almarai", "credits.fonts.bodoni", "credits.fonts.noto", "credits.fonts.licence" },
            new[] { "credits.reference.heading", "credits.reference.body", "credits.reference.licence" },
            new[] { "credits.tools.heading", "credits.tools.body" },
            new[] { "credits.thanks.heading", "credits.thanks.body" },
        };

        Button _back;
        Label _coins;

        public CreditsPage(MenuContext ctx) : base(ctx) { Root.AddToClassList("menu-page--credits"); }

        public override Focusable DefaultFocus => _back;

        protected override void Build()
        {
            Root.Add(Header(Ctx.T("credits.title"), out _coins));
            var frame = MenuContext.Box("menu-frame", "menu-credits-frame");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("menu-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            foreach (var section in Sections)
            {
                scroll.Add(Ctx.Label(Ctx.T(section[0]), "menu-section-title"));
                for (int i = 1; i < section.Length; i++) scroll.Add(Ctx.Label(Ctx.T(section[i]), "menu-credits-line"));
            }
            frame.Add(scroll);
            Root.Add(frame);
            var footer = MenuContext.Box("menu-footer");
            _back = BackButton();
            // Back is the only focusable element: Up/Down scroll the credits for keyboard and gamepad.
            _back.RegisterCallback<NavigationMoveEvent>(e =>
            {
                float step = e.direction == NavigationMoveEvent.Direction.Up ? -140f
                           : e.direction == NavigationMoveEvent.Direction.Down ? 140f : 0f;
                if (step == 0f) return;
                var offset = scroll.scrollOffset;
                offset.y = UnityEngine.Mathf.Max(0f, offset.y + step);
                scroll.scrollOffset = offset;
                e.StopPropagation();
                _back.focusController?.IgnoreEvent(e);
            });
            footer.Add(_back);
            Root.Add(footer);
        }

        public override void Refresh() => Ctx.SetCoins(_coins);
    }
}
