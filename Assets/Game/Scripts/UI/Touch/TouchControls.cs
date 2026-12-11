using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Input;
using AshenOath.Inventory;
using AshenOath.UI.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;

namespace AshenOath.UI.Touch
{
    /// <summary>
    /// On-screen controls for touch devices in the Arena:
    /// - a floating virtual joystick: it appears where a finger lands in the left 45% of the
    ///   screen, follows that pointer id only (other fingers can press buttons), outputs an analog
    ///   vector with a dead zone to InputService.TouchMove, and resets on release, cancel, pause,
    ///   focus loss and when the controls hide;
    /// - four large consumable buttons (bottom right, 112 px) calling InputService.PressTouchItem;
    ///   while they are visible the smaller RunExtrasHud slots are hidden, so each slot is shown once;
    /// - a large pause button calling InputService.PressTouchPause.
    /// Visible when settings.touchControls == 1 (always), or 0 (automatic) while the last used device
    /// is touch or on a mobile platform; hidden when 2 (never). Lives in its own UIDocument below the
    /// run HUD (same panel, lower sorting order), so HUD overlays (pause, level-up, results) cover
    /// and block it. Respects the safe area through UiFactory.Screen.
    /// Created automatically for every scene that contains a RunController.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        const int SortingOrder = 5;
        const float JoystickRadius = 120f;   // logical px (1920x1080 reference)
        const float DeadZone = 0.12f;        // fraction of the radius
        const float ZoneWidthPercent = 45f;

        static bool _hooked;

        GameRoot _root;
        UIDocument _doc;
        VisualElement _screen, _layer, _zone, _base, _knob, _hint, _items;
        readonly VisualElement[] _slotRoots = new VisualElement[ConsumableInventory.SlotCount];
        readonly VisualElement[] _slotIcons = new VisualElement[ConsumableInventory.SlotCount];
        readonly Label[] _slotCounts = new Label[ConsumableInventory.SlotCount];
        readonly ConsumableDefinition[] _shownDefs = new ConsumableDefinition[ConsumableInventory.SlotCount];
        readonly int[] _shownCounts = { -1, -1, -1, -1 };
        int _pointerId = -1;
        Vector2 _origin;
        Vector2 _output;
        bool _visible;
        VisualElement _hiddenHudSlots;
        float _nextHudLookup;

        // ------------------------------------------------------------------------------------
        // Automatic creation

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _hooked = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // sceneLoaded runs after the scene's Awake calls (RunController.Active is set) and before Start.
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<TouchControls>() != null) return;
            var run = RunController.Active != null ? RunController.Active : FindAnyObjectByType<RunController>();
            if (run == null || run.gameObject.scene != scene) return;
            var go = new GameObject("[TouchControls]");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<TouchControls>();
        }

        // ------------------------------------------------------------------------------------
        // Lifetime

        void Start()
        {
            _root = GameRoot.Ensure();
            _doc = UiFactory.CreateDocument(gameObject, _root.Config, SortingOrder);
            _screen = UiFactory.Screen(_doc, _root);
            MenuStyles.Apply(_doc.rootVisualElement);
            Build();
            _root.SettingsChanged += UpdateVisibility;
            _root.Input.DeviceKindChanged += OnDeviceChanged;
            _root.Pause.PausedChanged += OnPausedChanged;
            Application.focusChanged += OnFocusChanged;
            UpdateVisibility();
        }

        void OnDestroy()
        {
            ReleaseJoystick();
            RestoreHudSlots();
            Application.focusChanged -= OnFocusChanged;
            if (_root == null) return;
            _root.SettingsChanged -= UpdateVisibility;
            if (_root.Input != null) _root.Input.DeviceKindChanged -= OnDeviceChanged;
            if (_root.Pause != null) _root.Pause.PausedChanged -= OnPausedChanged;
        }

        void OnDisable() => ReleaseJoystick();

        void OnDeviceChanged(InputDeviceKind kind) => UpdateVisibility();

        void OnPausedChanged(bool paused)
        {
            if (paused) ReleaseJoystick();
        }

        void OnFocusChanged(bool focused)
        {
            if (!focused) ReleaseJoystick();
        }

        public static bool ShouldShow(GameRoot root)
        {
            if (root == null) return false;
            switch (root.Settings.touchControls)
            {
                case 1: return true;
                case 2: return false;
                default: return Application.isMobilePlatform || root.Input.LastDevice == InputDeviceKind.Touch;
            }
        }

        void UpdateVisibility()
        {
            if (_layer == null) return;
            bool show = ShouldShow(_root);
            if (show == _visible) return;
            _visible = show;
            _layer.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show)
            {
                ReleaseJoystick();
                RestoreHudSlots();
            }
            else
            {
                _nextHudLookup = 0f;
                for (int i = 0; i < _shownCounts.Length; i++) _shownCounts[i] = -1;
            }
        }

        // ------------------------------------------------------------------------------------
        // Build

        void Build()
        {
            _layer = new VisualElement();
            _layer.AddToClassList("touch-layer");
            _layer.pickingMode = PickingMode.Ignore;
            _layer.style.display = DisplayStyle.None;
            _screen.Add(_layer);

            _zone = new VisualElement { name = "touch-joystick-zone" };
            _zone.AddToClassList("touch-zone");
            _zone.style.width = Length.Percent(ZoneWidthPercent);
            _layer.Add(_zone);

            _hint = new VisualElement();
            _hint.AddToClassList("touch-stick-hint");
            _hint.pickingMode = PickingMode.Ignore;
            _zone.Add(_hint);

            _base = new VisualElement();
            _base.AddToClassList("touch-stick-base");
            _base.pickingMode = PickingMode.Ignore;
            _base.style.width = _base.style.height = JoystickRadius * 2f;
            _knob = new VisualElement();
            _knob.AddToClassList("touch-stick-knob");
            _knob.pickingMode = PickingMode.Ignore;
            _base.Add(_knob);
            _base.style.display = DisplayStyle.None;
            _zone.Add(_base);

            _zone.RegisterCallback<PointerDownEvent>(OnPointerDown);
            _zone.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _zone.RegisterCallback<PointerUpEvent>(OnPointerUp);
            _zone.RegisterCallback<PointerCancelEvent>(OnPointerCancel);
            _zone.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);

            _items = new VisualElement();
            _items.AddToClassList("touch-items");
            _items.pickingMode = PickingMode.Ignore;
            _layer.Add(_items);
            // 2 x 2 cluster in slot order: [1][2] / [3][4] (keys 1-4 on keyboard).
            for (int rowIndex = 0; rowIndex < 2; rowIndex++)
            {
                var row = new VisualElement();
                row.AddToClassList("touch-items-row");
                row.pickingMode = PickingMode.Ignore;
                _items.Add(row);
                for (int col = 0; col < 2; col++) row.Add(BuildSlot(rowIndex * 2 + col));
            }

            var pause = new VisualElement { name = "touch-pause" };
            pause.AddToClassList("touch-pause");
            var bar1 = new VisualElement();
            bar1.AddToClassList("touch-pause-bar");
            bar1.pickingMode = PickingMode.Ignore;
            var bar2 = new VisualElement();
            bar2.AddToClassList("touch-pause-bar");
            bar2.pickingMode = PickingMode.Ignore;
            pause.Add(bar1);
            pause.Add(bar2);
            pause.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 && e.pointerType == PointerType.mouse) return;
                ReleaseJoystick();
                pause.AddToClassList("touch-button--pressed");
                pause.schedule.Execute(() => pause.RemoveFromClassList("touch-button--pressed")).StartingIn(120);
                _root.Input.PressTouchPause();
                e.StopPropagation();
            });
            _layer.Add(pause);
        }

        VisualElement BuildSlot(int slot)
        {
            var root = new VisualElement { name = "touch-item-" + slot };
            root.AddToClassList("touch-item");
            var icon = new VisualElement();
            icon.AddToClassList("touch-item-icon");
            icon.pickingMode = PickingMode.Ignore;
            root.Add(icon);
            var count = new Label();
            count.AddToClassList("touch-item-count");
            count.pickingMode = PickingMode.Ignore;
            root.Add(count);
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 && e.pointerType == PointerType.mouse) return;
                root.AddToClassList("touch-button--pressed");
                root.schedule.Execute(() => root.RemoveFromClassList("touch-button--pressed")).StartingIn(120);
                _root.Input.PressTouchItem(slot);
                e.StopPropagation();
            });
            _slotRoots[slot] = root;
            _slotIcons[slot] = icon;
            _slotCounts[slot] = count;
            return root;
        }

        // ------------------------------------------------------------------------------------
        // Joystick

        void OnPointerDown(PointerDownEvent e)
        {
            if (_pointerId != -1 || !_visible || _root.Pause.IsPaused) return;
            if (e.pointerType == PointerType.mouse && e.button != 0) return;
            _pointerId = e.pointerId;
            _zone.CapturePointer(_pointerId);
            _origin = new Vector2(e.localPosition.x, e.localPosition.y);
            _base.style.left = _origin.x - JoystickRadius;
            _base.style.top = _origin.y - JoystickRadius;
            _base.style.display = DisplayStyle.Flex;
            _hint.style.display = DisplayStyle.None;
            SetKnob(Vector2.zero);
            _output = Vector2.zero;
            e.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent e)
        {
            if (e.pointerId != _pointerId) return;
            var p = new Vector2(e.localPosition.x, e.localPosition.y);
            Vector2 delta = p - _origin;
            float len = delta.magnitude;
            Vector2 clamped = len > JoystickRadius ? delta / len * JoystickRadius : delta;
            SetKnob(clamped);
            float dead = DeadZone * JoystickRadius;
            if (len <= dead) _output = Vector2.zero;
            else
            {
                float magnitude = Mathf.Clamp01((len - dead) / (JoystickRadius - dead));
                // Screen y grows downwards; world up is +y.
                _output = new Vector2(delta.x, -delta.y) / len * magnitude;
            }
            e.StopPropagation();
        }

        void OnPointerUp(PointerUpEvent e)
        {
            if (e.pointerId != _pointerId) return;
            ReleaseJoystick();
            e.StopPropagation();
        }

        void OnPointerCancel(PointerCancelEvent e)
        {
            if (e.pointerId == _pointerId) ReleaseJoystick();
        }

        void OnCaptureOut(PointerCaptureOutEvent e)
        {
            if (e.pointerId == _pointerId) ReleaseJoystick();
        }

        void SetKnob(Vector2 offset)
        {
            _knob.style.translate = new Translate(offset.x, offset.y);
        }

        void ReleaseJoystick()
        {
            if (_pointerId == -1) return;
            int id = _pointerId;
            _pointerId = -1;
            _output = Vector2.zero;
            if (_zone != null && _zone.HasPointerCapture(id)) _zone.ReleasePointer(id);
            if (_base != null) _base.style.display = DisplayStyle.None;
            if (_hint != null) _hint.style.display = DisplayStyle.Flex;
            if (_root != null && _root.Input != null) _root.Input.TouchMove = Vector2.zero;
        }

        // ------------------------------------------------------------------------------------
        // Per frame

        void Update()
        {
            if (_root == null || _layer == null) return;
            if (_pointerId != -1)
            {
                if (_root.Pause.IsPaused) ReleaseJoystick();
                else _root.Input.TouchMove = _output;
            }
            if (!_visible) return;
            HideHudSlots();
            RefreshSlots();
        }

        void RefreshSlots()
        {
            var run = RunController.Active;
            var inv = run != null && run.Context != null ? run.Context.Get<InventorySystem>() : null;
            for (int i = 0; i < _slotRoots.Length; i++)
            {
                var def = inv?.Inventory.DefinitionAt(i);
                int count = inv != null ? inv.Inventory.CountAt(i) : 0;
                if (def == _shownDefs[i] && count == _shownCounts[i]) continue;
                _shownDefs[i] = def;
                _shownCounts[i] = count;
                if (def != null && def.icon != null)
                {
                    _slotIcons[i].style.backgroundImage = new StyleBackground(def.icon);
                    _slotIcons[i].RemoveFromClassList("touch-item-icon--missing");
                }
                else
                {
                    _slotIcons[i].style.backgroundImage = StyleKeyword.None;
                    _slotIcons[i].AddToClassList("touch-item-icon--missing");
                }
                _slotCounts[i].text = def != null ? count.ToString() : "";
                _slotRoots[i].EnableInClassList("touch-item--empty", count <= 0);
                _slotRoots[i].EnableInClassList("touch-item--unassigned", def == null);
            }
        }

        /// <summary>Hides the RunExtrasHud slot row while the large touch buttons replace it.</summary>
        void HideHudSlots()
        {
            if (_hiddenHudSlots != null && _hiddenHudSlots.panel != null) return;
            if (Time.unscaledTime < _nextHudLookup) return;
            _nextHudLookup = Time.unscaledTime + 0.5f;
            var run = RunController.Active;
            var hud = run != null ? run.GetComponent<RunHud>() : null;
            var slots = hud != null && hud.Screen != null ? hud.Screen.Q(className: "rx-items") : null;
            if (slots == null) return;
            slots.style.display = DisplayStyle.None;
            _hiddenHudSlots = slots;
        }

        void RestoreHudSlots()
        {
            if (_hiddenHudSlots == null) return;
            _hiddenHudSlots.style.display = StyleKeyword.Null;
            _hiddenHudSlots = null;
        }
    }
}
