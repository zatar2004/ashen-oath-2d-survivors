using System;
using System.Globalization;
using AshenOath.Core;
using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;

namespace AshenOath.UI.Menu
{
    /// <summary>Loads the menu stylesheet (Resources/UI/menu.uss) once.</summary>
    public static class MenuStyles
    {
        public const string ResourcePath = "UI/menu";
        static StyleSheet _sheet;
        static bool _warned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _sheet = null; _warned = false; }

        public static StyleSheet Sheet
        {
            get
            {
                if (_sheet == null) _sheet = Resources.Load<StyleSheet>(ResourcePath);
                if (_sheet == null && !_warned)
                {
                    _warned = true;
                    Debug.LogWarning($"[UI] Stylesheet Resources/{ResourcePath}.uss not found; menus will use game.uss only.");
                }
                return _sheet;
            }
        }

        public static void Apply(VisualElement element)
        {
            var sheet = Sheet;
            if (element != null && sheet != null && !element.styleSheets.Contains(sheet)) element.styleSheets.Add(sheet);
        }
    }

    /// <summary>
    /// Shared services for menu pages and panels: localization shortcuts, buttons with UI sounds
    /// and visible focus, number formatting and the reusable confirmation dialog. One context
    /// exists per UI screen (main menu, or a settings overlay opened from elsewhere).
    /// </summary>
    public sealed class MenuContext
    {
        public GameRoot Root { get; }
        /// <summary>The safe-area screen element all pages and dialogs are added to.</summary>
        public VisualElement Screen { get; }
        /// <summary>Whether modal dialogs created by this context hold a pause token (true inside a run).</summary>
        public bool DialogsPause { get; }

        float _lastPointerTime = -10f;
        ConfirmDialog _confirm;

        public MenuContext(GameRoot root, VisualElement screen, bool dialogsPause)
        {
            Root = root;
            Screen = screen;
            DialogsPause = dialogsPause;
            MenuStyles.Apply(screen);
            // Focus changes caused by a pointer (click, tap, hover) do not play the "move" sound.
            screen.RegisterCallback<PointerDownEvent>(_ => _lastPointerTime = Time.unscaledTime, TrickleDown.TrickleDown);
            screen.RegisterCallback<PointerMoveEvent>(_ => _lastPointerTime = Time.unscaledTime, TrickleDown.TrickleDown);
        }

        public ConfirmDialog Confirm => _confirm ??= new ConfirmDialog(this);

        public string T(string key) => Root.Localization.Get(key);
        public string F(string key, params object[] args) => Root.Localization.Format(key, args);

        public static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

        public static string Number(float value)
        {
            float rounded = Mathf.Round(value);
            if (Mathf.Abs(value - rounded) < 0.001f) return ((int)rounded).ToString("N0", CultureInfo.InvariantCulture);
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        public bool PointerRecentlyActive => Time.unscaledTime - _lastPointerTime < 0.2f;

        public void PlayMove() { if (!PointerRecentlyActive) Root.Audio.Play(Root.Config.audio.uiMove); }
        /// <summary>Value-change tick (sliders, option arrows), also for pointer input.</summary>
        public void PlayTick() => Root.Audio.Play(Root.Config.audio.uiMove);
        public void PlayConfirm() => Root.Audio.Play(Root.Config.audio.uiConfirm);
        public void PlayBack() => Root.Audio.Play(Root.Config.audio.uiBack);
        public void PlayDenied() => Root.Audio.Play(Root.Config.audio.uiDenied);
        public void PlayPurchase()
        {
            var cue = Root.Config.audio.purchase != null ? Root.Config.audio.purchase : Root.Config.audio.uiConfirm;
            Root.Audio.Play(cue);
        }

        /// <summary>
        /// A menu button: confirm sound on click (unless <paramref name="silent"/>, for actions that
        /// play their own result sound), move sound when focus arrives by keyboard/gamepad, and the
        /// mouse pointer moves focus with it so only one element ever looks highlighted.
        /// </summary>
        public Button Button(string text, Action onClick, string name = null, bool silent = false, params string[] classes)
        {
            var b = new Button(() =>
            {
                if (!silent) PlayConfirm();
                onClick?.Invoke();
            }) { text = text };
            if (!string.IsNullOrEmpty(name)) b.name = name;
            b.AddToClassList("ao-button");
            b.AddToClassList("menu-button");
            foreach (var c in classes) if (!string.IsNullOrEmpty(c)) b.AddToClassList(c);
            WireFocusFeedback(b);
            return b;
        }

        /// <summary>Move sound on keyboard/gamepad focus; mouse hover focuses the element.</summary>
        public void WireFocusFeedback(VisualElement element)
        {
            element.RegisterCallback<FocusInEvent>(_ => PlayMove());
            element.RegisterCallback<PointerEnterEvent>(e =>
            {
                if (e.pointerType != PointerType.mouse) return;
                if (element.focusable && element.enabledInHierarchy && element.focusController?.focusedElement != element)
                    element.Focus();
            });
        }

        public Label Label(string text, params string[] classes)
        {
            var l = new Label(text);
            foreach (var c in classes) if (!string.IsNullOrEmpty(c)) l.AddToClassList(c);
            return l;
        }

        public static VisualElement Box(params string[] classes)
        {
            var v = new VisualElement();
            foreach (var c in classes) if (!string.IsNullOrEmpty(c)) v.AddToClassList(c);
            return v;
        }

        /// <summary>Scrolls a ScrollView so the focused descendant is always visible (gamepad/keyboard).</summary>
        public static void KeepFocusVisible(ScrollView scroll)
        {
            scroll.contentContainer.RegisterCallback<FocusInEvent>(e =>
            {
                if (e.target is VisualElement ve) scroll.schedule.Execute(() => scroll.ScrollTo(ve));
            });
        }

        /// <summary>The coin total with the coin glyph; refresh with <see cref="SetCoins"/>.</summary>
        public VisualElement CoinBadge(out Label value)
        {
            var badge = Box("menu-coins");
            var glyph = Box("menu-coin-glyph");
            glyph.pickingMode = PickingMode.Ignore;
            value = new Label();
            value.AddToClassList("menu-coins-value");
            badge.Add(glyph);
            badge.Add(value);
            SetCoins(value);
            return badge;
        }

        public void SetCoins(Label value)
        {
            if (value != null) value.text = F("menu.coins", Number(Root.Save.Data.coins));
        }

        public static void SetIcon(VisualElement icon, Sprite sprite)
        {
            if (sprite != null)
            {
                icon.style.backgroundImage = new StyleBackground(sprite);
                icon.RemoveFromClassList("menu-icon--missing");
            }
            else
            {
                icon.style.backgroundImage = StyleKeyword.None;
                icon.AddToClassList("menu-icon--missing");
            }
        }
    }
}
