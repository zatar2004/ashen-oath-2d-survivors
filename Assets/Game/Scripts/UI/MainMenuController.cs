using AshenOath.Core;
using AshenOath.UI.Menu;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI
{
    /// <summary>
    /// Main menu scene driver. Builds the UI Toolkit menu (title, Hero Hall, permanent upgrades,
    /// settings, credits) on a safe-area screen and routes Cancel/Back:
    /// - an open dialog handles Cancel itself (Overlay), and focus stays trapped inside it;
    /// - otherwise Cancel returns to the previous page; on the title page it moves focus to Quit.
    /// Every page is rebuilt on a language change and refreshed from the save whenever it opens or
    /// the save changes. Keyboard/gamepad users always have a focused element: the first navigation
    /// input after the mouse cleared focus restores the page's default focus.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        GameRoot _root;
        UIDocument _doc;
        VisualElement _screen;
        VisualElement _eventRoot;
        MenuContext _ctx;
        MenuNavigator _nav;
        TitlePage _title;
        HeroHallPage _heroes;
        UpgradesPage _upgrades;
        SettingsPage _settings;
        CreditsPage _credits;
        bool _starting;

        void Start()
        {
            _root = GameRoot.Ensure();
            _doc = UiFactory.CreateDocument(gameObject, _root.Config, 0);
            _screen = UiFactory.Screen(_doc, _root);
            var docRoot = _doc.rootVisualElement;
            MenuStyles.Apply(docRoot);

            // Full-bleed backdrop behind the safe-area screen (fills notches and letterbox areas).
            var background = new VisualElement();
            background.AddToClassList("menu-background");
            background.pickingMode = PickingMode.Ignore;
            background.Add(new VisualElement { pickingMode = PickingMode.Ignore, name = "menu-eclipse" });
            background.Q("menu-eclipse").AddToClassList("menu-eclipse");
            var art = Resources.Load<Texture2D>("UI/menu_bg");
            if (art != null) background.style.backgroundImage = new StyleBackground(art);
            docRoot.Insert(0, background);

            var host = new VisualElement();
            host.AddToClassList("menu-host");
            host.pickingMode = PickingMode.Ignore;
            _screen.Add(host);

            _ctx = new MenuContext(_root, _screen, dialogsPause: false);
            _nav = new MenuNavigator(_ctx, host);
            _title = _nav.Register(new TitlePage(_ctx, OpenPage, Play));
            _heroes = _nav.Register(new HeroHallPage(_ctx, StartRun));
            _upgrades = _nav.Register(new UpgradesPage(_ctx));
            _settings = _nav.Register(new SettingsPage(_ctx, OnProgressReset));
            _credits = _nav.Register(new CreditsPage(_ctx));
            _nav.Open(_title);

            // Navigation events with no focused element are sent to the panel root, so listen there.
            _eventRoot = docRoot.panel?.visualTree ?? docRoot;
            _eventRoot.RegisterCallback<NavigationCancelEvent>(OnCancel);
            _eventRoot.RegisterCallback<NavigationMoveEvent>(OnMove);
            _eventRoot.RegisterCallback<NavigationSubmitEvent>(OnSubmit);

            _root.Localization.Changed += OnLocaleChanged;
            _root.Save.Changed += OnSaveChanged;
            _root.Audio.PlayMusic(_root.Config.audio.menuMusic);
        }

        void OpenPage(string id)
        {
            switch (id)
            {
                case HeroHallPage.PageId: _nav.Open(_heroes); break;
                case UpgradesPage.PageId: _nav.Open(_upgrades); break;
                case SettingsPage.PageId: _nav.Open(_settings); break;
                case CreditsPage.PageId: _nav.Open(_credits); break;
                default: _nav.Open(_title); break;
            }
        }

        void Play() => StartRun(_root.Save.Data.selectedHero);

        void StartRun(string heroId)
        {
            if (_starting) return;
            if (!_root.Save.OwnsHero(heroId))
                heroId = _root.Config.defaultHero != null ? _root.Config.defaultHero.id : heroId;
            _starting = true;
            _root.Scenes.StartRun(heroId);
        }

        void OnProgressReset() => _nav.RefreshCurrent();

        void OnLocaleChanged() => _nav.RebuildAll();

        void OnSaveChanged()
        {
            if (_nav != null) _nav.RefreshCurrent();
        }

        bool HasFocus()
        {
            var f = _screen.focusController?.focusedElement as VisualElement;
            return f != null && f.panel != null && f.resolvedStyle.display != DisplayStyle.None && f.enabledInHierarchy;
        }

        void OnCancel(NavigationCancelEvent e)
        {
            if (_starting || FocusTrap.IsActive(_screen) || _ctx.Confirm.IsOpen) return;
            var page = _nav.Current;
            if (page != null && page.HandleCancel()) { e.StopPropagation(); return; }
            if (_nav.Back()) e.StopPropagation();
        }

        void OnMove(NavigationMoveEvent e)
        {
            if (HasFocus() || FocusTrap.IsActive(_screen)) return;
            _nav.FocusDefault();
            e.StopPropagation();
        }

        void OnSubmit(NavigationSubmitEvent e)
        {
            if (HasFocus() || FocusTrap.IsActive(_screen)) return;
            _nav.FocusDefault();
            e.StopPropagation();
        }

        void OnDestroy()
        {
            if (_eventRoot != null)
            {
                _eventRoot.UnregisterCallback<NavigationCancelEvent>(OnCancel);
                _eventRoot.UnregisterCallback<NavigationMoveEvent>(OnMove);
                _eventRoot.UnregisterCallback<NavigationSubmitEvent>(OnSubmit);
            }
            _ctx?.Confirm.Dispose();
            if (_root != null)
            {
                _root.Localization.Changed -= OnLocaleChanged;
                if (_root.Save != null) _root.Save.Changed -= OnSaveChanged;
            }
        }
    }
}
