using System.Collections.Generic;
using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Loot;
using AshenOath.Progression;
using AshenOath.UI.RunExtras;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.LevelUp
{
    /// <summary>
    /// Presents queued ability choices (level-ups and ability chests) one at a time in a modal
    /// overlay that pauses the run with its own token ("level-up"). Each card shows the icon,
    /// name, short description, "New" or "Lv N → N+1", and the statistics that change. Works with
    /// mouse (hover focuses, click picks), keyboard/gamepad (first card focused, left/right moves,
    /// submit picks) and touch. Picking applies the ability and shows the next queued choice in
    /// place, closing only when the queue is empty, so no simulation step runs in between.
    /// </summary>
    public sealed class LevelUpPanel : IRunView, IRunDisposable
    {
        public const string PauseOwner = "level-up";
        /// <summary>Clicks/submits are ignored this long after a choice appears (protects against held keys).</summary>
        const float InputGuardSeconds = 0.3f;
        const int CardStaggerMs = 70;

        readonly RunContext _ctx;
        readonly List<AbilityDefinition> _offer = new List<AbilityDefinition>(4);
        readonly List<StatChange> _changes = new List<StatChange>(8);
        readonly List<Button> _cards = new List<Button>(4);
        GameRoot _root;
        Overlay _overlay;
        Label _title, _subtitle;
        VisualElement _cardRow;
        OfferRequest _current;
        float _shownAt;
        int _focusIndex;

        public bool IsOpen => _overlay != null && _overlay.IsOpen;
        /// <summary>The abilities on the cards currently shown (empty when closed).</summary>
        public IReadOnlyList<AbilityDefinition> CurrentOffer => _offer;

        public LevelUpPanel(RunContext ctx) { _ctx = ctx; }

        // ------------------------------------------------------------------------------------
        // Frame update

        public void SyncViews(float frameDelta)
        {
            if (IsOpen)
            {
                MaintainFocus();
                return;
            }
            var levels = _ctx.Get<LevelSystem>();
            if (levels == null || levels.PendingCount == 0 || !CanPresent()) return;
            if (!EnsureBuilt())
            {
                // No HUD to draw on (headless runs): apply the first card so the run never stalls.
                ResolveWithoutUi(levels);
                return;
            }
            if (!PresentNext(levels) && IsOpen) _overlay.Close();
        }

        bool CanPresent()
        {
            if (_ctx.State != RunState.Playing || _ctx.Player == null || !_ctx.Player.Alive) return false;
            var run = RunController.Active;
            if (run != null && run.IsResolved) return false;
            // Wait for the pause menu (or results) to close.
            return !Overlay.AnyOpenExcept(_overlay);
        }

        bool EnsureBuilt()
        {
            if (_overlay != null) return true;
            _root = GameRoot.Instance;
            if (_root == null) return false;
            var screen = RunUiStyles.TryGetHudScreen(out _);
            if (screen == null) return false;

            _overlay = new Overlay(screen, _root, PauseOwner) { OnCancel = null };
            _overlay.Panel.AddToClassList("lvl-panel");
            _title = new Label();
            _title.AddToClassList("ao-title");
            _title.AddToClassList("lvl-title");
            _overlay.Panel.Add(_title);
            _subtitle = new Label();
            _subtitle.AddToClassList("lvl-subtitle");
            _overlay.Panel.Add(_subtitle);
            _cardRow = new VisualElement();
            _cardRow.AddToClassList("lvl-cards");
            _overlay.Panel.Add(_cardRow);
            _cardRow.RegisterCallback<NavigationMoveEvent>(OnNavigate);
            _root.Localization.Changed += OnLocaleChanged;
            return true;
        }

        /// <summary>Shows the next request that has at least one card; empty ones resolve their fallback.</summary>
        bool PresentNext(LevelSystem levels)
        {
            while (levels.TryDequeue(out var request))
            {
                levels.Generate(request, _offer);
                if (_offer.Count == 0)
                {
                    levels.ResolveEmpty(request);
                    continue;
                }
                Show(request);
                return true;
            }
            _current = null;
            _offer.Clear();
            return false;
        }

        void ResolveWithoutUi(LevelSystem levels)
        {
            while (levels.TryDequeue(out var request))
            {
                levels.Generate(request, _offer);
                if (_offer.Count == 0) levels.ResolveEmpty(request);
                else _ctx.Abilities.AcquireOrUpgrade(_offer[0]);
            }
            _offer.Clear();
        }

        // ------------------------------------------------------------------------------------
        // Content

        void Show(OfferRequest request)
        {
            _current = request;
            _focusIndex = 0;
            FillContent(animate: true);
            var cues = _ctx.Config != null ? _ctx.Config.audio : null;
            if (request.Source == OfferSource.LevelUp) LootSfx.PlayUi(cues?.levelUp);
            _shownAt = Time.unscaledTime;
            _overlay.DefaultFocus = _cards.Count > 0 ? _cards[0] : null;
            if (!_overlay.IsOpen) _overlay.Open();
            else if (_cards.Count > 0) _cards[0].Focus();
        }

        void FillContent(bool animate)
        {
            var loc = _root.Localization;
            if (_current.Source == OfferSource.Chest)
            {
                string chestName = _current.Chest != null && loc.Has(_current.Chest.nameKey) ? loc.Get(_current.Chest.nameKey) : loc.Get("levelup.chest_title");
                _title.text = chestName;
                _subtitle.text = loc.Get("levelup.chest_subtitle");
            }
            else
            {
                _title.text = loc.Format("levelup.title", _current.Level);
                _subtitle.text = loc.Get("levelup.subtitle");
            }
            _overlay.Panel.EnableInClassList("lvl-panel--chest", _current.Source == OfferSource.Chest);

            _cardRow.Clear();
            _cards.Clear();
            for (int i = 0; i < _offer.Count; i++)
            {
                var card = BuildCard(_offer[i], i);
                _cards.Add(card);
                _cardRow.Add(card);
                if (animate)
                {
                    card.AddToClassList("lvl-card--enter");
                    var c = card;
                    card.schedule.Execute(() => c.RemoveFromClassList("lvl-card--enter")).StartingIn(30 + i * CardStaggerMs);
                }
            }
        }

        Button BuildCard(AbilityDefinition def, int index)
        {
            var loc = _root.Localization;
            int level = _ctx.Abilities.LevelOf(def);
            var card = new Button { text = string.Empty };
            card.AddToClassList("lvl-card");
            card.AddToClassList(level > 0 ? "lvl-card--upgrade" : "lvl-card--new");
            card.clicked += () => Pick(index);
            card.RegisterCallback<PointerEnterEvent>(_ => { if (card.focusController?.focusedElement != card) card.Focus(); });
            card.RegisterCallback<FocusInEvent>(_ =>
            {
                _focusIndex = index;
                if (Time.unscaledTime - _shownAt > 0.15f) LootSfx.PlayUi(_ctx.Config?.audio.uiMove);
            });

            var header = new VisualElement();
            header.AddToClassList("lvl-card-header");
            header.pickingMode = PickingMode.Ignore;
            card.Add(header);

            var frame = new VisualElement();
            frame.AddToClassList("lvl-card-icon-frame");
            frame.pickingMode = PickingMode.Ignore;
            var icon = new VisualElement();
            icon.AddToClassList("lvl-card-icon");
            icon.pickingMode = PickingMode.Ignore;
            if (def.icon != null) icon.style.backgroundImage = new StyleBackground(Background.FromSprite(def.icon));
            else icon.AddToClassList("lvl-card-icon--missing");
            frame.Add(icon);
            header.Add(frame);

            var headText = new VisualElement();
            headText.AddToClassList("lvl-card-headtext");
            headText.pickingMode = PickingMode.Ignore;
            header.Add(headText);

            var tag = MakeLabel(level > 0 ? loc.Format("levelup.upgrade", level, level + 1) : loc.Get("levelup.new"), "lvl-card-tag");
            tag.AddToClassList(level > 0 ? "lvl-card-tag--upgrade" : "lvl-card-tag--new");
            headText.Add(tag);
            headText.Add(MakeLabel(loc.Get(KindKey(def.kind)), "lvl-card-kind"));

            string name = loc.Has(def.nameKey) ? loc.Get(def.nameKey) : (string.IsNullOrEmpty(def.id) ? def.name : def.id);
            card.Add(MakeLabel(name, "lvl-card-name"));

            if (loc.Has(def.descriptionKey)) card.Add(MakeLabel(loc.Get(def.descriptionKey), "lvl-card-desc"));

            _changes.Clear();
            def.DescribeUpgrade(level, Mathf.Min(level + 1, Mathf.Max(1, def.maxLevel)), _changes);
            if (_changes.Count > 0)
            {
                var stats = new VisualElement();
                stats.AddToClassList("lvl-card-stats");
                stats.pickingMode = PickingMode.Ignore;
                foreach (var change in _changes)
                {
                    var row = new VisualElement();
                    row.AddToClassList("lvl-stat");
                    row.pickingMode = PickingMode.Ignore;
                    row.Add(MakeLabel(StatText.Label(change.key, loc), "lvl-stat-label"));
                    row.Add(MakeLabel(StatText.Change(change, loc), "lvl-stat-value"));
                    stats.Add(row);
                }
                card.Add(stats);
            }
            return card;
        }

        static string KindKey(AbilityKind kind)
        {
            switch (kind)
            {
                case AbilityKind.Passive: return "ability.kind.passive";
                case AbilityKind.Recovery: return "ability.kind.recovery";
                default: return "ability.kind.weapon";
            }
        }

        static Label MakeLabel(string text, string className)
        {
            var l = new Label(text);
            l.AddToClassList(className);
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        // ------------------------------------------------------------------------------------
        // Input

        void Pick(int index)
        {
            if (!IsOpen || _current == null || index < 0 || index >= _offer.Count) return;
            if (Time.unscaledTime - _shownAt < InputGuardSeconds) return;
            var def = _offer[index];
            _current = null;
            _ctx.Abilities.AcquireOrUpgrade(def);
            LootSfx.PlayUi(_ctx.Config?.audio.upgradeSelect);

            var levels = _ctx.Get<LevelSystem>();
            if (levels == null || !CanContinue() || !PresentNext(levels)) _overlay.Close();
        }

        bool CanContinue() =>
            _ctx.State == RunState.Playing && _ctx.Player != null && _ctx.Player.Alive &&
            (RunController.Active == null || !RunController.Active.IsResolved);

        void OnNavigate(NavigationMoveEvent e)
        {
            if (_cards.Count == 0) return;
            int step = 0;
            switch (e.direction)
            {
                case NavigationMoveEvent.Direction.Left:
                case NavigationMoveEvent.Direction.Up:
                case NavigationMoveEvent.Direction.Previous:
                    step = -1;
                    break;
                case NavigationMoveEvent.Direction.Right:
                case NavigationMoveEvent.Direction.Down:
                case NavigationMoveEvent.Direction.Next:
                    step = 1;
                    break;
            }
            if (step == 0) return;
            // Cards are laid out right-to-left in RTL locales: keep left/right matching the screen.
            bool horizontal = e.direction == NavigationMoveEvent.Direction.Left || e.direction == NavigationMoveEvent.Direction.Right;
            if (horizontal && _root != null && _root.Localization.IsRightToLeft) step = -step;
            int current = Mathf.Clamp(_focusIndex, 0, _cards.Count - 1);
            int next = (current + step + _cards.Count) % _cards.Count;
            _cards[next].Focus();
            e.StopPropagation();
            _cardRow.focusController?.IgnoreEvent(e);
        }

        /// <summary>After another overlay (pause on focus loss) closes, give the keyboard/gamepad focus back to a card.</summary>
        void MaintainFocus()
        {
            if (_cards.Count == 0 || Overlay.AnyOpenExcept(_overlay)) return;
            var focused = _cardRow.focusController?.focusedElement as VisualElement;
            if (focused != null && _cardRow.Contains(focused)) return;
            _cards[Mathf.Clamp(_focusIndex, 0, _cards.Count - 1)].Focus();
        }

        void OnLocaleChanged()
        {
            if (!IsOpen || _current == null) return;
            int focus = _focusIndex;
            FillContent(animate: false);
            if (_cards.Count > 0) _cards[Mathf.Clamp(focus, 0, _cards.Count - 1)].Focus();
        }

        public void DisposeRun()
        {
            if (_root != null) _root.Localization.Changed -= OnLocaleChanged;
            if (_overlay != null && _overlay.IsOpen) _overlay.Close();
            _current = null;
            _offer.Clear();
            _cards.Clear();
        }
    }
}
