using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>
    /// Stack of menu pages: one visible at a time, Back returns to the previous page and restores
    /// the element that was focused there (so leaving "Heroes" puts focus back on the Heroes button).
    /// </summary>
    public sealed class MenuNavigator
    {
        readonly MenuContext _ctx;
        readonly VisualElement _host;
        readonly List<MenuPage> _pages = new List<MenuPage>();
        readonly List<MenuPage> _stack = new List<MenuPage>();
        readonly Dictionary<MenuPage, string> _focusMemory = new Dictionary<MenuPage, string>();

        public MenuNavigator(MenuContext ctx, VisualElement host)
        {
            _ctx = ctx;
            _host = host;
        }

        public MenuPage Current => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;
        public int Depth => _stack.Count;

        public T Register<T>(T page) where T : MenuPage
        {
            page.Navigator = this;
            _pages.Add(page);
            _host.Add(page.Root);
            page.Rebuild();
            return page;
        }

        public void Open(MenuPage page)
        {
            if (page == null || page == Current) return;
            var current = Current;
            if (current != null)
            {
                RememberFocus(current);
                Hide(current);
            }
            _stack.Remove(page);
            _stack.Add(page);
            Show(page, null);
        }

        /// <summary>Returns to the previous page. False on the root page.</summary>
        public bool Back()
        {
            if (_stack.Count <= 1) return false;
            var leaving = Current;
            _stack.RemoveAt(_stack.Count - 1);
            Hide(leaving);
            _ctx.PlayBack();
            var target = Current;
            _focusMemory.TryGetValue(target, out var name);
            Show(target, name);
            return true;
        }

        /// <summary>Rebuilds every page (language change) and keeps the focused element where possible.</summary>
        public void RebuildAll()
        {
            var current = Current;
            string focused = (_ctx.Screen.focusController?.focusedElement as VisualElement)?.name;
            foreach (var p in _pages) p.Rebuild();
            if (current != null)
            {
                current.OnShown();
                FocusByNameOrDefault(current, focused);
            }
        }

        /// <summary>Refreshes the visible page from live data (save changed elsewhere).</summary>
        public void RefreshCurrent() => Current?.Refresh();

        public void FocusDefault()
        {
            var c = Current;
            if (c != null) FocusSoon(c.DefaultFocus);
        }

        void Show(MenuPage page, string focusName)
        {
            page.Refresh();
            page.Root.style.display = DisplayStyle.Flex;
            page.Root.BringToFront();
            page.OnShown();
            FocusByNameOrDefault(page, focusName);
        }

        void Hide(MenuPage page)
        {
            page.Root.style.display = DisplayStyle.None;
            page.OnHidden();
        }

        void RememberFocus(MenuPage page)
        {
            var f = _ctx.Screen.focusController?.focusedElement as VisualElement;
            if (f != null && !string.IsNullOrEmpty(f.name) && page.Root.Contains(f)) _focusMemory[page] = f.name;
        }

        void FocusByNameOrDefault(MenuPage page, string name)
        {
            Focusable target = null;
            if (!string.IsNullOrEmpty(name))
            {
                var ve = page.Root.Q(name);
                if (ve != null && ve.focusable) target = ve;
            }
            FocusSoon(target ?? page.DefaultFocus);
        }

        /// <summary>
        /// Focus after the next style pass: an element that was display:none a moment ago cannot
        /// take focus until its resolved style updates.
        /// </summary>
        public static void FocusSoon(Focusable target)
        {
            if (!(target is VisualElement ve)) return;
            ve.schedule.Execute(() =>
            {
                if (ve.panel == null) return;
                ve.Focus();
                if (ve.focusController?.focusedElement != ve)
                    ve.schedule.Execute(() => { if (ve.panel != null) ve.Focus(); }).StartingIn(60);
            });
        }
    }
}
