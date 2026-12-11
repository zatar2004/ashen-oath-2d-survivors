using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.Menu
{
    /// <summary>
    /// A focusable settings row (label + control). The row itself takes focus, so every setting is
    /// reachable and adjustable the same way with keyboard, gamepad, mouse and touch: Left/Right
    /// change the value, Submit toggles or advances, the pointer works on the control directly.
    /// Left/Right follow the screen in right-to-left layouts.
    /// </summary>
    public abstract class SettingRow : VisualElement
    {
        protected readonly MenuContext Ctx;
        protected readonly VisualElement Control;

        protected SettingRow(MenuContext ctx, string id, string label)
        {
            Ctx = ctx;
            name = "setting-" + id;
            focusable = true;
            tabIndex = 0;
            AddToClassList("menu-setting");
            var l = new Label(label);
            l.AddToClassList("menu-setting-label");
            l.pickingMode = PickingMode.Ignore;
            Add(l);
            Control = new VisualElement();
            Control.AddToClassList("menu-setting-control");
            Add(Control);
            ctx.WireFocusFeedback(this);
            RegisterCallback<NavigationMoveEvent>(OnMove);
            RegisterCallback<NavigationSubmitEvent>(e =>
            {
                if (e.target != this) return;
                OnSubmit();
                e.StopPropagation();
            });
        }

        void OnMove(NavigationMoveEvent e)
        {
            if (e.target != this) return;
            int dir = e.direction == NavigationMoveEvent.Direction.Left ? -1
                    : e.direction == NavigationMoveEvent.Direction.Right ? 1 : 0;
            if (dir == 0) return;
            // RTL rows are mirrored (sliders inverted, cycle arrows swapped): "Right" on screen means "previous".
            if (Ctx.Root.Localization.IsRightToLeft) dir = -dir;
            OnStep(dir);
            e.StopPropagation();
            focusController?.IgnoreEvent(e);
        }

        /// <summary>-1 = towards the start (lower/previous/off), +1 = towards the end; already corrected for RTL.</summary>
        protected abstract void OnStep(int direction);
        protected abstract void OnSubmit();

        /// <summary>Re-reads the value from settings without raising change callbacks.</summary>
        public abstract void Sync();

        /// <summary>Pointer-only arrow (the row owns focus); the glyph points at the screen side it sits on.</summary>
        protected VisualElement Arrow(string cls, Action onClick, bool pointsLeft)
        {
            var arrow = new Label(pointsLeft ? "<" : ">") { focusable = false };
            arrow.AddToClassList("menu-arrow");
            arrow.AddToClassList(cls);
            arrow.AddManipulator(new Clickable(onClick));
            return arrow;
        }
    }

    /// <summary>0..1 value shown as a percentage, adjusted in steps (default 5%).</summary>
    public sealed class SliderRow : SettingRow
    {
        readonly Func<float> _get;
        readonly Action<float> _set;
        readonly Slider _slider;
        readonly Label _value;
        readonly float _step;

        public SliderRow(MenuContext ctx, string id, string label, Func<float> get, Action<float> set, float step = 0.05f)
            : base(ctx, id, label)
        {
            _get = get;
            _set = set;
            _step = step;
            AddToClassList("menu-setting--slider");
            // Mirrored in right-to-left layouts so "Right" on screen always moves the knob right.
            _slider = new Slider(0f, 1f) { focusable = false, fill = true, inverted = ctx.Root.Localization.IsRightToLeft };
            _slider.AddToClassList("menu-slider");
            _slider.RegisterValueChangedCallback(e =>
            {
                float v = Mathf.Clamp01(e.newValue);
                _set(v);
                UpdateLabel(v);
            });
            // Slider drags must not start a focus change on a parent ScrollView.
            _slider.RegisterCallback<PointerDownEvent>(_ => { if (focusController?.focusedElement != this) Focus(); });
            _value = new Label();
            _value.AddToClassList("menu-setting-value");
            _value.pickingMode = PickingMode.Ignore;
            Control.Add(_slider);
            Control.Add(_value);
            Sync();
        }

        void UpdateLabel(float v) => _value.text = Ctx.F("settings.percent", Mathf.RoundToInt(v * 100f));

        public override void Sync()
        {
            float v = Mathf.Clamp01(_get());
            _slider.SetValueWithoutNotify(v);
            UpdateLabel(v);
        }

        protected override void OnStep(int direction)
        {
            float v = Mathf.Clamp01(Mathf.Round((_slider.value + direction * _step) / _step) * _step);
            if (Mathf.Approximately(v, _slider.value)) { Ctx.PlayDenied(); return; }
            _slider.value = v; // raises the change callback
            Ctx.PlayTick();
        }

        protected override void OnSubmit() { }
    }

    /// <summary>On/off switch; click, tap or Submit toggles, Left = off, Right = on.</summary>
    public sealed class ToggleRow : SettingRow
    {
        readonly Func<bool> _get;
        readonly Action<bool> _set;
        readonly VisualElement _box;
        readonly Label _state;

        public ToggleRow(MenuContext ctx, string id, string label, Func<bool> get, Action<bool> set)
            : base(ctx, id, label)
        {
            _get = get;
            _set = set;
            AddToClassList("menu-setting--toggle");
            _box = new VisualElement();
            _box.AddToClassList("menu-check");
            _box.pickingMode = PickingMode.Ignore;
            var mark = new VisualElement();
            mark.AddToClassList("menu-check-mark");
            mark.pickingMode = PickingMode.Ignore;
            _box.Add(mark);
            _state = new Label();
            _state.AddToClassList("menu-setting-value");
            _state.pickingMode = PickingMode.Ignore;
            Control.Add(_box);
            Control.Add(_state);
            this.AddManipulator(new Clickable(() => Apply(!_get())));
            Sync();
        }

        void Apply(bool value)
        {
            if (value == _get()) return;
            _set(value);
            Ctx.PlayConfirm();
            Sync();
        }

        public override void Sync()
        {
            bool on = _get();
            EnableInClassList("menu-setting--on", on);
            _state.text = Ctx.T(on ? "settings.on" : "settings.off");
        }

        protected override void OnStep(int direction)
        {
            // In RTL the switch is mirrored, so "towards on" is still the visual direction of the mark.
            Apply(direction > 0);
        }

        protected override void OnSubmit() => Apply(!_get());
    }

    /// <summary>Choice between labelled options: arrows, Left/Right, or Submit/click to advance (wraps).</summary>
    public sealed class CycleRow : SettingRow
    {
        readonly Func<int> _get;
        readonly Action<int> _set;
        readonly Func<int, string> _labelOf;
        readonly int _count;
        readonly Label _value;

        public CycleRow(MenuContext ctx, string id, string label, int count, Func<int, string> labelOf, Func<int> get, Action<int> set)
            : base(ctx, id, label)
        {
            _count = Mathf.Max(1, count);
            _labelOf = labelOf;
            _get = get;
            _set = set;
            AddToClassList("menu-setting--cycle");
            _value = new Label();
            _value.AddToClassList("menu-setting-value");
            _value.AddToClassList("menu-cycle-value");
            _value.pickingMode = PickingMode.Ignore;
            // Arrow elements sit left/right on screen; in RTL the row is mirrored by the stylesheet,
            // so the "previous" arrow keeps pointing at the screen side it acts on.
            bool rtl = ctx.Root.Localization.IsRightToLeft;
            Control.Add(Arrow("menu-arrow--prev", () => StepBy(-1), pointsLeft: !rtl));
            Control.Add(_value);
            Control.Add(Arrow("menu-arrow--next", () => StepBy(1), pointsLeft: rtl));
            _value.AddManipulator(new Clickable(() => StepBy(1)));
            _value.pickingMode = PickingMode.Position;
            Sync();
        }

        void StepBy(int delta)
        {
            if (_count <= 1) { Ctx.PlayDenied(); return; }
            int next = ((_get() + delta) % _count + _count) % _count;
            _set(next);
            Ctx.PlayTick();
            Sync();
        }

        public override void Sync()
        {
            int i = Mathf.Clamp(_get(), 0, _count - 1);
            _value.text = _labelOf(i);
        }

        protected override void OnStep(int direction) => StepBy(direction);
        protected override void OnSubmit() => StepBy(1);
    }
}
