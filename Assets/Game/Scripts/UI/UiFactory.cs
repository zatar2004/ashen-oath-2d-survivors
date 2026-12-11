using System;
using System.Collections.Generic;
using AshenOath.Core;
using AshenOath.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI
{
    /// <summary>Shared helpers for building UI Toolkit screens with the game's stylesheet.</summary>
    public static class UiFactory
    {
        public static UIDocument CreateDocument(GameObject host, GameConfig config, int sortingOrder)
        {
            var doc = host.AddComponent<UIDocument>();
            var settings = config.ui.panelSettings;
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                settings.referenceResolution = new Vector2Int(1920, 1080);
                settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                settings.match = 1f;
            }
            else
            {
                // Runtime copy: UI scale changes must never write into the shared asset.
                settings = UnityEngine.Object.Instantiate(settings);
            }
            doc.panelSettings = settings;
            doc.sortingOrder = sortingOrder;
            return doc;
        }

        /// <summary>Full-screen root with the stylesheets, safe-area padding and RTL class applied.</summary>
        public static VisualElement Screen(UIDocument doc, GameRoot root)
        {
            var r = doc.rootVisualElement;
            foreach (var ss in root.Config.ui.styleSheets) if (ss != null) r.styleSheets.Add(ss);
            r.AddToClassList("ao-root");
            var screen = new VisualElement();
            screen.AddToClassList("ao-screen");
            screen.pickingMode = PickingMode.Ignore;
            r.Add(screen);
            ApplyLocaleClasses(r, root);
            ApplyScale(doc, root);
            Action onLocale = () => ApplyLocaleClasses(r, root);
            Action onSettings = () => ApplyScale(doc, root);
            root.Localization.Changed += onLocale;
            root.SettingsChanged += onSettings;
            // Unsubscribe when the document goes away (scene change), so nothing leaks between runs.
            r.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                root.Localization.Changed -= onLocale;
                root.SettingsChanged -= onSettings;
            });
            screen.RegisterCallback<GeometryChangedEvent>(_ => ApplySafeArea(screen));
            return screen;
        }

        static void ApplyScale(UIDocument doc, GameRoot root)
        {
            if (doc == null || doc.panelSettings == null) return;
            doc.panelSettings.scale = Mathf.Clamp(root.Settings.uiScale, 0.85f, 1.25f);
        }

        public static void ApplyLocaleClasses(VisualElement r, GameRoot root)
        {
            r.EnableInClassList("rtl", root.Localization.IsRightToLeft);
            foreach (var l in root.Localization.Locales) r.RemoveFromClassList("lang-" + l.Code);
            r.AddToClassList("lang-" + root.Localization.Locale);
        }

        /// <summary>Pads the screen so nothing sits under notches or rounded corners.</summary>
        public static void ApplySafeArea(VisualElement screen)
        {
            var panel = screen.panel;
            if (panel == null) return;
            Rect safe = UnityEngine.Screen.safeArea;
            float w = UnityEngine.Screen.width, h = UnityEngine.Screen.height;
            if (w <= 0f || h <= 0f) return;
            var full = screen.parent != null ? screen.parent.layout : screen.layout;
            float kx = full.width / w, ky = full.height / h;
            screen.style.paddingLeft = safe.xMin * kx;
            screen.style.paddingRight = (w - safe.xMax) * kx;
            screen.style.paddingTop = (h - safe.yMax) * ky;
            screen.style.paddingBottom = safe.yMin * ky;
        }

        public static VisualElement Bar(string className, out VisualElement fill)
        {
            var bar = new VisualElement();
            bar.AddToClassList("ao-bar");
            bar.AddToClassList(className);
            fill = new VisualElement();
            fill.AddToClassList("ao-bar-fill");
            bar.Add(fill);
            var frame = new VisualElement();
            frame.AddToClassList("ao-bar-frame");
            frame.pickingMode = PickingMode.Ignore;
            bar.Add(frame);
            return bar;
        }
    }

    /// <summary>
    /// A modal panel that pauses the simulation with its own token while open, takes focus for
    /// keyboard/gamepad navigation and handles Cancel (ignored on the frame it opened, so the
    /// same key press that opened it cannot close it).
    /// </summary>
    public sealed class Overlay
    {
        static readonly List<Overlay> OpenList = new List<Overlay>();

        readonly GameRoot _root;
        readonly object _pauseOwner;
        readonly VisualElement _backdrop;
        int _openedFrame;

        public VisualElement Panel { get; }
        public Focusable DefaultFocus;
        public Action OnCancel;
        public Action Closed;
        public bool IsOpen { get; private set; }
        public bool PausesGame = true;

        public static bool AnyOpenExcept(Overlay o)
        {
            foreach (var x in OpenList) if (x != o && x.IsOpen) return true;
            return false;
        }

        public static bool AnyOpen => OpenList.Count > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => OpenList.Clear();

        public Overlay(VisualElement screen, GameRoot root, object pauseOwner)
        {
            _root = root;
            _pauseOwner = pauseOwner;
            _backdrop = new VisualElement();
            _backdrop.AddToClassList("ao-backdrop");
            Panel = new VisualElement();
            Panel.AddToClassList("ao-panel");
            _backdrop.Add(Panel);
            _backdrop.style.display = DisplayStyle.None;
            screen.Add(_backdrop);
            _backdrop.RegisterCallback<NavigationCancelEvent>(e =>
            {
                if (Time.frameCount == _openedFrame) return;
                if (OnCancel != null) { _root.Audio.Play(_root.Config.audio.uiBack); OnCancel(); }
                e.StopPropagation();
            });
        }

        public void Title(string text)
        {
            var l = new Label(text);
            l.AddToClassList("ao-title");
            Panel.Add(l);
        }

        public void Line(string label, string value, bool wide = false)
        {
            var row = new VisualElement();
            row.AddToClassList("ao-line");
            if (wide) row.AddToClassList("ao-line-wide");
            var a = new Label(label);
            a.AddToClassList("ao-line-label");
            var b = new Label(value);
            b.AddToClassList("ao-line-value");
            row.Add(a);
            row.Add(b);
            Panel.Add(row);
        }

        public Button AddButton(string text, Action onClick)
        {
            var b = new Button(() =>
            {
                _root.Audio.Play(_root.Config.audio.uiConfirm);
                onClick();
            }) { text = text };
            b.AddToClassList("ao-button");
            b.RegisterCallback<FocusInEvent>(_ => _root.Audio.Play(_root.Config.audio.uiMove));
            Panel.Add(b);
            return b;
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            _openedFrame = Time.frameCount;
            if (!OpenList.Contains(this)) OpenList.Add(this);
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            if (PausesGame) _root.Pause.Acquire(_pauseOwner);
            _root.Input.ResetAll();
            (DefaultFocus ?? Panel.Q<Button>())?.Focus();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            OpenList.Remove(this);
            _backdrop.style.display = DisplayStyle.None;
            if (PausesGame) _root.Pause.Release(_pauseOwner);
            Closed?.Invoke();
        }
    }
}
