using System;
using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Save;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>
    /// Hero Hall: a list of hero cards and a detail panel (portrait, name, title, health, armour,
    /// relative speed, luck, starting abilities, description, owned/locked state and the real
    /// unlock price). The action button selects owned heroes or buys locked ones after a
    /// confirmation; purchases go through SaveService.PurchaseHero, which saves coins and ownership
    /// together. Every label is rewritten from live save data whenever the page is shown or the
    /// save changes, so no stale price or state can remain on screen.
    /// </summary>
    public sealed class HeroHallPage : MenuPage
    {
        public const string PageId = "heroes";
        public override string Id => PageId;

        sealed class Card
        {
            public HeroDefinition Hero;
            public Button Root;
            public VisualElement Portrait;
            public Label Monogram;
            public Label Name;
            public Label Tag;
        }

        readonly Action<string> _play;
        readonly List<Card> _cards = new List<Card>();
        HeroDefinition _shown;
        Label _coins;
        VisualElement _portrait;
        Label _portraitMonogram, _name, _title, _state, _desc, _message;
        Label _hpValue, _armorValue, _speedValue, _luckValue;
        VisualElement _abilities;
        Button _action, _playButton;

        public HeroHallPage(MenuContext ctx, Action<string> play) : base(ctx)
        {
            _play = play;
            Root.AddToClassList("menu-page--heroes");
        }

        public override Focusable DefaultFocus
        {
            get
            {
                foreach (var c in _cards) if (c.Hero == _shown) return c.Root;
                return _cards.Count > 0 ? _cards[0].Root : (Focusable)_playButton;
            }
        }

        // ------------------------------------------------------------------------------------
        // Build

        protected override void Build()
        {
            _cards.Clear();
            Root.Add(Header(Ctx.T("heroes.title"), out _coins));

            var body = MenuContext.Box("menu-hero-body");
            Root.Add(body);

            var list = new ScrollView(ScrollViewMode.Vertical);
            list.AddToClassList("menu-scroll");
            list.AddToClassList("menu-hero-list");
            list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            MenuContext.KeepFocusVisible(list);
            body.Add(list);
            foreach (var hero in Ctx.Root.Config.heroes)
            {
                if (hero == null) continue;
                var card = BuildCard(hero);
                _cards.Add(card);
                list.Add(card.Root);
            }

            body.Add(BuildDetail());

            var footer = MenuContext.Box("menu-footer");
            footer.Add(BackButton());
            footer.Add(MenuContext.Box("menu-spacer"));
            _playButton = Ctx.Button(Ctx.T("heroes.play"), () => _play?.Invoke(Ctx.Root.Save.Data.selectedHero),
                                     "heroes-play", silent: false, "menu-button--primary", "menu-button--inline");
            footer.Add(_playButton);
            Root.Add(footer);
        }

        Card BuildCard(HeroDefinition hero)
        {
            var card = new Card { Hero = hero };
            card.Root = new Button(() => OnCardClicked(card)) { name = "hero-card-" + hero.id, text = "" };
            card.Root.AddToClassList("menu-hero-card");
            Ctx.WireFocusFeedback(card.Root);
            card.Root.RegisterCallback<FocusInEvent>(_ => ShowDetail(hero));

            card.Portrait = MenuContext.Box("menu-hero-thumb");
            card.Portrait.pickingMode = PickingMode.Ignore;
            card.Portrait.style.borderTopColor = card.Portrait.style.borderBottomColor =
                card.Portrait.style.borderLeftColor = card.Portrait.style.borderRightColor = hero.accentColor;
            card.Monogram = Ctx.Label("", "menu-portrait-monogram");
            card.Monogram.pickingMode = PickingMode.Ignore;
            card.Portrait.Add(card.Monogram);
            card.Root.Add(card.Portrait);

            var text = MenuContext.Box("menu-hero-card-text");
            text.pickingMode = PickingMode.Ignore;
            card.Name = Ctx.Label("", "menu-hero-card-name");
            card.Tag = Ctx.Label("", "menu-hero-card-tag");
            card.Name.pickingMode = card.Tag.pickingMode = PickingMode.Ignore;
            text.Add(card.Name);
            text.Add(card.Tag);
            card.Root.Add(text);
            return card;
        }

        VisualElement BuildDetail()
        {
            var detail = MenuContext.Box("menu-frame", "menu-hero-detail");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("menu-scroll");
            scroll.AddToClassList("menu-hero-detail-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            detail.Add(scroll);

            var top = MenuContext.Box("menu-hero-top");
            _portrait = MenuContext.Box("menu-portrait");
            _portraitMonogram = Ctx.Label("", "menu-portrait-monogram", "menu-portrait-monogram--large");
            _portrait.Add(_portraitMonogram);
            top.Add(_portrait);

            var info = MenuContext.Box("menu-hero-info");
            _name = Ctx.Label("", "menu-hero-name");
            _title = Ctx.Label("", "menu-hero-title");
            _state = Ctx.Label("", "menu-hero-state");
            info.Add(_name);
            info.Add(_title);
            info.Add(_state);

            var stats = MenuContext.Box("menu-hero-stats");
            stats.Add(Stat("health", out _hpValue));
            stats.Add(Stat("armor", out _armorValue));
            stats.Add(Stat("speed", out _speedValue));
            stats.Add(Stat("luck", out _luckValue));
            info.Add(stats);
            top.Add(info);
            scroll.Add(top);

            scroll.Add(Ctx.Label(Ctx.T("heroes.abilities"), "menu-section-title"));
            _abilities = MenuContext.Box("menu-hero-abilities");
            scroll.Add(_abilities);
            _desc = Ctx.Label("", "menu-hero-desc");
            scroll.Add(_desc);

            var actions = MenuContext.Box("menu-hero-actions");
            _action = Ctx.Button("", OnAction, "hero-action", silent: true, "menu-button--inline", "menu-hero-action");
            actions.Add(_action);
            _message = Ctx.Label("", "menu-status");
            actions.Add(_message);
            detail.Add(actions);
            return detail;
        }

        VisualElement Stat(string id, out Label value)
        {
            var box = MenuContext.Box("menu-stat", "menu-stat--" + id);
            var icon = MenuContext.Box("menu-stat-icon", "menu-stat-icon--" + id);
            icon.pickingMode = PickingMode.Ignore;
            box.Add(icon);
            var col = MenuContext.Box("menu-stat-text");
            var label = Ctx.Label(Ctx.T("heroes." + id), "menu-stat-label");
            value = Ctx.Label("", "menu-stat-value");
            col.Add(label);
            col.Add(value);
            box.Add(col);
            return box;
        }

        // ------------------------------------------------------------------------------------
        // Live data

        public override void OnShown()
        {
            _message.text = "";
            _shown = Ctx.Root.Config.FindHero(Ctx.Root.Save.Data.selectedHero) ?? Ctx.Root.Config.defaultHero;
            Refresh();
        }

        public override void Refresh()
        {
            Ctx.SetCoins(_coins);
            var data = Ctx.Root.Save.Data;
            foreach (var c in _cards)
            {
                c.Name.text = Ctx.T(c.Hero.nameKey);
                c.Tag.text = string.IsNullOrEmpty(c.Hero.classKey) ? StateText(c.Hero) : $"{Ctx.T(c.Hero.classKey)}  ·  {StateText(c.Hero)}";
                bool owned = Ctx.Root.Save.OwnsHero(c.Hero.id);
                c.Root.EnableInClassList("menu-hero-card--locked", !owned);
                c.Root.EnableInClassList("menu-hero-card--selected", owned && data.selectedHero == c.Hero.id);
                c.Root.EnableInClassList("menu-hero-card--shown", c.Hero == _shown);
                ApplyPortrait(c.Hero, c.Portrait, c.Monogram);
            }
            if (_shown == null && _cards.Count > 0) _shown = _cards[0].Hero;
            if (_shown != null) FillDetail(_shown);
        }

        string StateText(HeroDefinition hero)
        {
            var save = Ctx.Root.Save;
            if (!save.OwnsHero(hero.id)) return Ctx.F("heroes.locked_price", MenuContext.Number(hero.unlockPrice));
            return Ctx.T(save.Data.selectedHero == hero.id ? "heroes.selected" : "heroes.owned");
        }

        void ShowDetail(HeroDefinition hero)
        {
            if (hero == null || hero == _shown) return;
            _shown = hero;
            _message.text = "";
            foreach (var c in _cards) c.Root.EnableInClassList("menu-hero-card--shown", c.Hero == hero);
            FillDetail(hero);
        }

        void FillDetail(HeroDefinition hero)
        {
            var save = Ctx.Root.Save;
            bool owned = save.OwnsHero(hero.id);
            bool selected = owned && save.Data.selectedHero == hero.id;

            _name.text = Ctx.T(hero.nameKey);
            _title.text = string.IsNullOrEmpty(hero.titleKey) ? "" : string.IsNullOrEmpty(hero.classKey) ? Ctx.T(hero.titleKey) : $"{Ctx.T(hero.classKey)}  ·  {Ctx.T(hero.titleKey)}";
            _title.style.display = string.IsNullOrEmpty(hero.titleKey) ? DisplayStyle.None : DisplayStyle.Flex;
            _title.style.color = hero.accentColor == Color.white ? new StyleColor(StyleKeyword.Null) : new StyleColor(Lighten(hero.accentColor));
            _state.text = StateText(hero);
            _state.EnableInClassList("menu-hero-state--locked", !owned);
            _state.EnableInClassList("menu-hero-state--selected", selected);
            _portrait.style.borderTopColor = _portrait.style.borderBottomColor =
                _portrait.style.borderLeftColor = _portrait.style.borderRightColor = hero.accentColor;
            ApplyPortrait(hero, _portrait, _portraitMonogram);

            _hpValue.text = MenuContext.Number(hero.maxHealth);
            _armorValue.text = MenuContext.Number(hero.armor);
            _speedValue.text = Ctx.F("heroes.speed_value", Mathf.RoundToInt(hero.moveSpeedMultiplier * 100f));
            _luckValue.text = MenuContext.Number(hero.luck);

            _abilities.Clear();
            int count = 0;
            if (hero.startingAbilities != null)
            {
                foreach (var ability in hero.startingAbilities)
                {
                    if (ability == null) continue;
                    var chip = MenuContext.Box("menu-ability");
                    var icon = MenuContext.Box("menu-ability-icon");
                    MenuContext.SetIcon(icon, ability.icon);
                    chip.Add(icon);
                    chip.Add(Ctx.Label(Ctx.T(ability.nameKey), "menu-ability-name"));
                    _abilities.Add(chip);
                    count++;
                }
            }
            if (count == 0) _abilities.Add(Ctx.Label(Ctx.T("heroes.no_abilities"), "menu-ability-name"));

            _desc.text = string.IsNullOrEmpty(hero.descriptionKey) ? "" : Ctx.T(hero.descriptionKey);

            _action.RemoveFromClassList("menu-button--selected");
            _action.RemoveFromClassList("menu-button--buy");
            _action.RemoveFromClassList("menu-button--unaffordable");
            _action.RemoveFromClassList("menu-button--primary");
            if (selected)
            {
                _action.text = Ctx.T("heroes.is_selected");
                _action.AddToClassList("menu-button--selected");
            }
            else if (owned)
            {
                _action.text = Ctx.T("heroes.select");
                _action.AddToClassList("menu-button--primary");
            }
            else
            {
                _action.text = Ctx.F("heroes.buy", MenuContext.Number(hero.unlockPrice));
                _action.AddToClassList("menu-button--buy");
                _action.EnableInClassList("menu-button--unaffordable", save.Data.coins < hero.unlockPrice);
            }
        }

        static Color Lighten(Color c) => Color.Lerp(c, Color.white, 0.45f);

        /// <summary>Portrait sprite, else the rig's head part, else a monogram on the accent colour.</summary>
        void ApplyPortrait(HeroDefinition hero, VisualElement frame, Label monogram)
        {
            Sprite sprite = hero.portrait;
            if (sprite == null && hero.rig != null)
            {
                var head = hero.rig.Find("head");
                if (head != null) sprite = head.sprite;
            }
            frame.style.backgroundColor = new Color(hero.accentColor.r * 0.35f, hero.accentColor.g * 0.35f, hero.accentColor.b * 0.35f, 1f);
            if (sprite != null)
            {
                frame.style.backgroundImage = new StyleBackground(sprite);
                frame.RemoveFromClassList("menu-portrait--placeholder");
                monogram.text = "";
            }
            else
            {
                frame.style.backgroundImage = StyleKeyword.None;
                frame.AddToClassList("menu-portrait--placeholder");
                string n = Ctx.T(hero.nameKey);
                monogram.text = Monogram(n);
            }
        }

        static string Monogram(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            // Skip a leading article ("The Ash Knight" -> "A").
            var words = name.Split(' ');
            string w = words.Length > 1 && words[0].Length <= 3 && words[0].Equals("The", StringComparison.OrdinalIgnoreCase) ? words[1] : words[0];
            if (string.IsNullOrEmpty(w)) w = name;
            return char.IsSurrogate(w[0]) && w.Length > 1 ? w.Substring(0, 2) : w.Substring(0, 1).ToUpperInvariant();
        }

        // ------------------------------------------------------------------------------------
        // Actions

        void OnCardClicked(Card card)
        {
            ShowDetail(card.Hero);
            // Keyboard/gamepad Submit on a card jumps to the action; a tap or click just shows the hero.
            if (!Ctx.PointerRecentlyActive) _action.Focus();
        }

        void OnAction()
        {
            var hero = _shown;
            if (hero == null) return;
            var save = Ctx.Root.Save;
            string name = Ctx.T(hero.nameKey);
            if (save.OwnsHero(hero.id))
            {
                if (save.Data.selectedHero == hero.id) { Ctx.PlayDenied(); return; }
                if (save.SelectHero(hero.id))
                {
                    Ctx.PlayConfirm();
                    _message.text = Ctx.F("heroes.now_selected", name);
                }
                else
                {
                    Ctx.PlayDenied();
                    _message.text = Ctx.T("menu.save_failed");
                }
                Refresh();
                return;
            }

            int price = hero.unlockPrice;
            int coins = save.Data.coins;
            if (coins < price)
            {
                Ctx.PlayDenied();
                _message.text = Ctx.F("heroes.not_enough", MenuContext.Number(price - coins));
                return;
            }
            Ctx.PlayConfirm();
            Ctx.Confirm.Show(Ctx.T("heroes.confirm_title"),
                             Ctx.F("heroes.confirm_body", name, MenuContext.Number(price), MenuContext.Number(coins)),
                             Ctx.T("heroes.confirm_yes"), Ctx.T("common.cancel"),
                             () => Buy(hero));
        }

        void Buy(HeroDefinition hero)
        {
            var save = Ctx.Root.Save;
            string name = Ctx.T(hero.nameKey);
            var result = save.PurchaseHero(hero);
            switch (result)
            {
                case PurchaseResult.Success:
                    Ctx.PlayPurchase();
                    save.SelectHero(hero.id);
                    _message.text = Ctx.F("heroes.purchased", name);
                    break;
                case PurchaseResult.AlreadyOwned:
                    _message.text = "";
                    break;
                case PurchaseResult.NotEnoughCoins:
                    Ctx.PlayDenied();
                    _message.text = Ctx.F("heroes.not_enough", MenuContext.Number(Mathf.Max(0, hero.unlockPrice - save.Data.coins)));
                    break;
                default:
                    Ctx.PlayDenied();
                    _message.text = Ctx.T("menu.save_failed");
                    break;
            }
            Refresh();
            _action.Focus();
        }
    }
}
