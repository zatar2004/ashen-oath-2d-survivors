using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Save;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>
    /// Permanent upgrades: one card per definition with icon, name, description, rank pips, the
    /// current total effect, the next rank's effect and price, and a Buy button (or "Maxed").
    /// Purchases go through SaveService.PurchaseUpgrade (coins and rank saved together). Effects
    /// are applied once per run by RunController from the saved ranks.
    /// </summary>
    public sealed class UpgradesPage : MenuPage
    {
        public const string PageId = "upgrades";
        public override string Id => PageId;

        sealed class Row
        {
            public PermanentUpgradeDefinition Def;
            public VisualElement Root;
            public VisualElement Pips;
            public Label Rank, Current, Next;
            public Button Buy;
        }

        readonly List<Row> _rows = new List<Row>();
        Label _coins, _message;
        Button _back;

        public UpgradesPage(MenuContext ctx) : base(ctx) { Root.AddToClassList("menu-page--upgrades"); }

        public override Focusable DefaultFocus => _rows.Count > 0 ? _rows[0].Buy : _back;

        protected override void Build()
        {
            _rows.Clear();
            Root.Add(Header(Ctx.T("upgrades.title"), out _coins));
            var frame = MenuContext.Box("menu-frame", "menu-upgrades-frame");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("menu-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            MenuContext.KeepFocusVisible(scroll);
            var grid = MenuContext.Box("menu-upgrade-grid");
            scroll.Add(grid);
            frame.Add(scroll);
            Root.Add(frame);

            foreach (var def in Ctx.Root.Config.permanentUpgrades)
            {
                if (def == null || def.MaxRank <= 0) continue;
                var row = BuildRow(def);
                _rows.Add(row);
                grid.Add(row.Root);
            }
            if (_rows.Count == 0) grid.Add(Ctx.Label(Ctx.T("upgrades.empty"), "menu-status"));

            var footer = MenuContext.Box("menu-footer");
            _back = BackButton();
            footer.Add(_back);
            _message = Ctx.Label("", "menu-status", "menu-footer-status");
            footer.Add(_message);
            Root.Add(footer);
        }

        Row BuildRow(PermanentUpgradeDefinition def)
        {
            var row = new Row { Def = def, Root = MenuContext.Box("menu-upgrade") };
            row.Root.name = "upgrade-" + def.id;

            var top = MenuContext.Box("menu-upgrade-top");
            var icon = MenuContext.Box("menu-upgrade-icon", "menu-stat-icon--" + def.id);
            MenuContext.SetIcon(icon, def.icon);
            top.Add(icon);
            var text = MenuContext.Box("menu-upgrade-text");
            text.Add(Ctx.Label(Ctx.T(def.nameKey), "menu-upgrade-name"));
            text.Add(Ctx.Label(Ctx.T(def.descriptionKey), "menu-upgrade-desc"));
            top.Add(text);
            row.Root.Add(top);

            var rankLine = MenuContext.Box("menu-upgrade-rankline");
            row.Pips = MenuContext.Box("menu-pips");
            for (int i = 0; i < def.MaxRank; i++) row.Pips.Add(MenuContext.Box("menu-pip"));
            rankLine.Add(row.Pips);
            row.Rank = Ctx.Label("", "menu-upgrade-rank");
            rankLine.Add(row.Rank);
            row.Root.Add(rankLine);

            row.Current = Ctx.Label("", "menu-upgrade-effect");
            row.Next = Ctx.Label("", "menu-upgrade-effect", "menu-upgrade-effect--next");
            row.Root.Add(row.Current);
            row.Root.Add(row.Next);

            row.Buy = Ctx.Button("", () => OnBuy(row), "upgrade-buy-" + def.id, silent: true, "menu-button--inline", "menu-upgrade-buy");
            row.Root.Add(row.Buy);
            return row;
        }

        public override void OnShown() => _message.text = "";

        public override void Refresh()
        {
            Ctx.SetCoins(_coins);
            int coins = Ctx.Root.Save.Data.coins;
            foreach (var row in _rows)
            {
                var def = row.Def;
                int rank = Mathf.Clamp(Ctx.Root.Save.Data.RankOf(def.id), 0, def.MaxRank);
                int price = def.PriceOfNext(rank);
                bool maxed = price < 0;

                for (int i = 0; i < row.Pips.childCount; i++)
                    row.Pips[i].EnableInClassList("menu-pip--filled", i < rank);
                row.Rank.text = Ctx.F("upgrades.rank", rank, def.MaxRank);
                row.Current.text = rank > 0 ? Ctx.F("upgrades.current", Effect(def, rank)) : Ctx.T("upgrades.none");
                row.Next.text = maxed ? "" : Ctx.F("upgrades.next", Effect(def, rank + 1));
                row.Next.style.display = maxed ? DisplayStyle.None : DisplayStyle.Flex;

                row.Root.EnableInClassList("menu-upgrade--maxed", maxed);
                row.Buy.text = maxed ? Ctx.T("upgrades.maxed") : Ctx.F("upgrades.buy", MenuContext.Number(price));
                row.Buy.EnableInClassList("menu-button--selected", maxed);
                row.Buy.EnableInClassList("menu-button--buy", !maxed);
                row.Buy.EnableInClassList("menu-button--unaffordable", !maxed && coins < price);
            }
        }

        /// <summary>"+20 max health" / "+10% damage": per-upgrade format key, generic fallback.</summary>
        string Effect(PermanentUpgradeDefinition def, int rank)
        {
            float value = def.ValueAtRank(rank);
            string number = def.mode == ModifierMode.Percent ? MenuContext.Number(value * 100f) : MenuContext.Number(value);
            string key = "upgrade." + def.id + ".effect";
            if (Ctx.Root.Localization.Has(key)) return Ctx.F(key, number);
            return Ctx.F(def.mode == ModifierMode.Percent ? "upgrades.effect_percent" : "upgrades.effect_flat", number);
        }

        void OnBuy(Row row)
        {
            var save = Ctx.Root.Save;
            var def = row.Def;
            string name = Ctx.T(def.nameKey);
            int rank = save.Data.RankOf(def.id);
            int price = def.PriceOfNext(rank);
            if (price < 0)
            {
                Ctx.PlayDenied();
                _message.text = Ctx.F("upgrades.already_maxed", name);
                return;
            }
            var result = save.PurchaseUpgrade(def);
            switch (result)
            {
                case PurchaseResult.Success:
                    Ctx.PlayPurchase();
                    _message.text = Ctx.F("upgrades.purchased", name, save.Data.RankOf(def.id));
                    break;
                case PurchaseResult.NotEnoughCoins:
                    Ctx.PlayDenied();
                    _message.text = Ctx.F("upgrades.not_enough", MenuContext.Number(Mathf.Max(0, price - save.Data.coins)));
                    break;
                case PurchaseResult.MaxRank:
                    Ctx.PlayDenied();
                    _message.text = Ctx.F("upgrades.already_maxed", name);
                    break;
                default:
                    Ctx.PlayDenied();
                    _message.text = Ctx.T("menu.save_failed");
                    break;
            }
            Refresh();
        }
    }
}
