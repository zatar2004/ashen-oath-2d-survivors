using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>
    /// Keeps keyboard/gamepad focus inside the top-most modal of a panel. A full-screen backdrop
    /// already blocks the pointer, but navigation could otherwise move focus to (and submit) a
    /// button behind the modal (reference defect 15). Modals push their container when they open
    /// and pop it when they close; focus that lands outside the top container is sent back.
    /// </summary>
    public static class FocusTrap
    {
        sealed class Entry
        {
            public VisualElement Container;
            public Func<Focusable> Fallback;
        }

        static readonly List<Entry> Stack = new List<Entry>();
        static readonly HashSet<VisualElement> HookedRoots = new HashSet<VisualElement>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Stack.Clear();
            HookedRoots.Clear();
        }

        public static void Push(VisualElement container, Func<Focusable> fallback)
        {
            if (container == null) return;
            Pop(container);
            Stack.Add(new Entry { Container = container, Fallback = fallback });
            var root = container.panel?.visualTree;
            if (root != null && HookedRoots.Add(root))
            {
                root.RegisterCallback<FocusInEvent>(OnFocusIn, TrickleDown.TrickleDown);
                root.RegisterCallback<NavigationSubmitEvent>(BlockOutside, TrickleDown.TrickleDown);
                root.RegisterCallback<NavigationMoveEvent>(BlockOutside, TrickleDown.TrickleDown);
                root.RegisterCallback<DetachFromPanelEvent>(_ => HookedRoots.Remove(root));
            }
        }

        public static void Pop(VisualElement container)
        {
            for (int i = Stack.Count - 1; i >= 0; i--)
                if (Stack[i].Container == container) Stack.RemoveAt(i);
        }

        /// <summary>True while any modal of this element's panel is trapping focus.</summary>
        public static bool IsActive(VisualElement anyElementOfPanel)
        {
            var panel = anyElementOfPanel?.panel;
            if (panel == null) return false;
            for (int i = Stack.Count - 1; i >= 0; i--)
                if (Stack[i].Container.panel == panel) return true;
            return false;
        }

        static Entry TopFor(VisualElement target)
        {
            for (int i = Stack.Count - 1; i >= 0; i--)
            {
                var c = Stack[i].Container;
                if (c.panel == null) { Stack.RemoveAt(i); continue; }
                if (c.panel == target.panel) return Stack[i];
            }
            return null;
        }

        static bool Outside(Entry top, VisualElement target) =>
            top != null && target != top.Container && !top.Container.Contains(target);

        /// <summary>Submit/move aimed at an element behind the modal (focus not yet moved) is dropped.</summary>
        static void BlockOutside(EventBase e)
        {
            if (!(e.target is VisualElement target)) return;
            var top = TopFor(target);
            if (!Outside(top, target)) return;
            e.StopPropagation();
            target.focusController?.IgnoreEvent(e);
            Refocus(top);
        }

        static void OnFocusIn(FocusInEvent e)
        {
            if (!(e.target is VisualElement target)) return;
            var top = TopFor(target);
            if (!Outside(top, target)) return;
            Refocus(top);
        }

        static void Refocus(Entry top)
        {
            var fallback = top.Fallback;
            var container = top.Container;
            container.schedule.Execute(() =>
            {
                var f = fallback?.Invoke();
                if (f != null) f.Focus();
                else container.Q<Button>()?.Focus();
            });
        }
    }
}
