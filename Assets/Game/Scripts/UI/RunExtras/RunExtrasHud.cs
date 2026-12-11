using System.Collections.Generic;
using AshenOath.Abilities;
using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Input;
using AshenOath.Inventory;
using AshenOath.Loot;
using AshenOath.Progression;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.RunExtras
{
    /// <summary>
    /// HUD additions for loot and progression, drawn into the run HUD's screen: the four
    /// consumable slots (icon, count, key hint, empty state; click or tap to use) at the bottom,
    /// the owned abilities with their levels under the bars (top-left), and short toasts.
    /// Built lazily once the HUD exists; refreshed only when something changes.
    /// </summary>
    public sealed class RunExtrasHud : IRunView, IRunDisposable
    {
        static readonly string[] KeyboardHints = { "1", "2", "3", "4" };
        static readonly string[] GamepadHints = { "A", "B", "X", "Y" };
        const long ToastMs = 2400;

        sealed class SlotView
        {
            public VisualElement Root;
            public VisualElement Icon;
            public Label Count;
            public Label Key;
        }

        sealed class Chip
        {
            public VisualElement Root;
            public VisualElement Icon;
            public Label Level;
            public AbilityDefinition Definition;
        }

        readonly RunContext _ctx;
        readonly SlotView[] _slots = new SlotView[ConsumableInventory.SlotCount];
        readonly List<Chip> _chips = new List<Chip>(24);
        GameRoot _root;
        InventorySystem _inventory;
        LevelSystem _levels;
        VisualElement _items, _abilities;
        Label _toast;
        IVisualElementScheduledItem _toastHide;
        bool _built, _slotsDirty = true, _abilitiesDirty = true, _hintsDirty = true;

        public RunExtrasHud(RunContext ctx)
        {
            _ctx = ctx;
            if (ctx.Abilities != null) ctx.Abilities.Changed += OnAbilityChanged;
        }

        void OnAbilityChanged(AbilityDefinition def, int level) => _abilitiesDirty = true;
        void OnSlotChanged(int slot) => _slotsDirty = true;
        void OnDeviceChanged(InputDeviceKind kind) => _hintsDirty = true;

        void OnItemUsed(int slot, ConsumableDefinition def)
        {
            var v = slot >= 0 && slot < _slots.Length ? _slots[slot] : null;
            if (v == null) return;
            v.Root.AddToClassList("rx-slot--used");
            v.Root.schedule.Execute(() => v.Root.RemoveFromClassList("rx-slot--used")).StartingIn(140);
        }

        void OnUseDenied(int slot)
        {
            var v = slot >= 0 && slot < _slots.Length ? _slots[slot] : null;
            if (v == null) return;
            v.Root.AddToClassList("rx-slot--denied");
            v.Root.schedule.Execute(() => v.Root.RemoveFromClassList("rx-slot--denied")).StartingIn(180);
        }

        void OnFallbackGranted(float healed, int coins)
        {
            if (!_built) return;
            ShowToast(_root.Localization.Format("levelup.fallback", Mathf.RoundToInt(healed), coins));
        }

        // ------------------------------------------------------------------------------------
        // Build

        bool TryBuild()
        {
            _root = GameRoot.Instance;
            if (_root == null) return false;
            var screen = RunUiStyles.TryGetHudScreen(out _);
            if (screen == null) return false;

            _inventory = _ctx.Get<InventorySystem>();
            if (_inventory != null)
            {
                _inventory.Inventory.Changed += OnSlotChanged;
                _inventory.Used += OnItemUsed;
                _inventory.UseDenied += OnUseDenied;
            }
            _levels = _ctx.Get<LevelSystem>();
            if (_levels != null) _levels.FallbackGranted += OnFallbackGranted;
            _root.Input.DeviceKindChanged += OnDeviceChanged;
            _root.Localization.Changed += OnLocaleChanged;

            _abilities = new VisualElement();
            _abilities.AddToClassList("rx-abilities");
            _abilities.pickingMode = PickingMode.Ignore;
            screen.Add(_abilities);

            _items = new VisualElement();
            _items.AddToClassList("rx-items");
            _items.pickingMode = PickingMode.Ignore;
            screen.Add(_items);
            for (int i = 0; i < _slots.Length; i++) _slots[i] = BuildSlot(i);

            _toast = new Label();
            _toast.AddToClassList("rx-toast");
            _toast.pickingMode = PickingMode.Ignore;
            screen.Add(_toast);

            // Keep modal overlays (pause, level-up, results) drawn above the HUD additions.
            _abilities.SendToBack();
            _items.SendToBack();
            _toast.SendToBack();
            _built = true;
            return true;
        }

        SlotView BuildSlot(int index)
        {
            var v = new SlotView { Root = new VisualElement() };
            v.Root.AddToClassList("rx-slot");
            v.Root.AddToClassList("rx-slot-" + index);
            v.Icon = new VisualElement();
            v.Icon.AddToClassList("rx-slot-icon");
            v.Icon.pickingMode = PickingMode.Ignore;
            v.Root.Add(v.Icon);
            v.Key = new Label();
            v.Key.AddToClassList("rx-slot-key");
            v.Key.pickingMode = PickingMode.Ignore;
            v.Root.Add(v.Key);
            v.Count = new Label();
            v.Count.AddToClassList("rx-slot-count");
            v.Count.pickingMode = PickingMode.Ignore;
            v.Root.Add(v.Count);
            int slot = index;
            v.Root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                // Touch goes through the input service (marks the device as touch); mouse uses the slot directly.
                if (e.pointerType == UnityEngine.UIElements.PointerType.touch) _root.Input.PressTouchItem(slot);
                else _inventory?.RequestUse(slot);
                e.StopPropagation();
            });
            _items.Add(v.Root);
            return v;
        }

        // ------------------------------------------------------------------------------------
        // Refresh

        public void SyncViews(float frameDelta)
        {
            if (!_built && !TryBuild()) return;
            if (_slotsDirty) RefreshSlots();
            if (_hintsDirty) RefreshHints();
            if (_abilitiesDirty) RefreshAbilities();
        }

        void RefreshSlots()
        {
            _slotsDirty = false;
            var inv = _inventory != null ? _inventory.Inventory : null;
            for (int i = 0; i < _slots.Length; i++)
            {
                var v = _slots[i];
                var def = inv?.DefinitionAt(i);
                int count = inv != null ? inv.CountAt(i) : 0;
                int cap = inv != null ? inv.CapacityAt(i) : 0;
                v.Root.EnableInClassList("rx-slot--unassigned", def == null);
                v.Root.EnableInClassList("rx-slot--empty", count <= 0);
                v.Root.EnableInClassList("rx-slot--full", cap > 0 && count >= cap);
                v.Count.text = count > 1 || cap > 1 ? count.ToString() : string.Empty;
                if (def != null && def.icon != null)
                {
                    v.Icon.style.backgroundImage = new StyleBackground(Background.FromSprite(def.icon));
                    v.Icon.style.backgroundColor = StyleKeyword.Null;
                    v.Icon.RemoveFromClassList("rx-slot-icon--missing");
                }
                else
                {
                    v.Icon.style.backgroundImage = StyleKeyword.None;
                    v.Icon.style.backgroundColor = def != null ? FallbackSprites.ConsumableColor(def) : new Color(0f, 0f, 0f, 0f);
                    v.Icon.EnableInClassList("rx-slot-icon--missing", def != null);
                }
                v.Root.tooltip = def != null && _root.Localization.Has(def.nameKey) ? _root.Localization.Get(def.nameKey) : string.Empty;
            }
        }

        void RefreshHints()
        {
            _hintsDirty = false;
            var kind = _root.Input.LastDevice;
            for (int i = 0; i < _slots.Length; i++)
            {
                var v = _slots[i];
                v.Key.text = kind == InputDeviceKind.Gamepad ? GamepadHints[i] : KeyboardHints[i];
                v.Key.style.display = kind == InputDeviceKind.Touch ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        void RefreshAbilities()
        {
            _abilitiesDirty = false;
            var owned = _ctx.Abilities != null ? _ctx.Abilities.Owned : null;
            int n = owned != null ? owned.Count : 0;
            while (_chips.Count < n) _chips.Add(BuildChip());
            for (int i = 0; i < _chips.Count; i++)
            {
                var chip = _chips[i];
                bool show = i < n;
                chip.Root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;
                var inst = owned[i];
                var def = inst.Definition;
                if (chip.Definition != def)
                {
                    chip.Definition = def;
                    if (def.icon != null)
                    {
                        chip.Icon.style.backgroundImage = new StyleBackground(Background.FromSprite(def.icon));
                        chip.Icon.RemoveFromClassList("rx-chip-icon--missing");
                    }
                    else
                    {
                        chip.Icon.style.backgroundImage = StyleKeyword.None;
                        chip.Icon.AddToClassList("rx-chip-icon--missing");
                    }
                    chip.Root.EnableInClassList("rx-chip--passive", def.kind == AbilityKind.Passive);
                }
                chip.Level.text = inst.IsMaxLevel && def.maxLevel > 1 ? _root.Localization.Get("hud.ability_max") : inst.Level.ToString();
                chip.Root.EnableInClassList("rx-chip--max", inst.IsMaxLevel);
                chip.Root.tooltip = _root.Localization.Has(def.nameKey) ? _root.Localization.Get(def.nameKey) : def.id;
            }
        }

        Chip BuildChip()
        {
            var chip = new Chip { Root = new VisualElement() };
            chip.Root.AddToClassList("rx-chip");
            chip.Root.pickingMode = PickingMode.Ignore;
            chip.Icon = new VisualElement();
            chip.Icon.AddToClassList("rx-chip-icon");
            chip.Icon.pickingMode = PickingMode.Ignore;
            chip.Root.Add(chip.Icon);
            chip.Level = new Label();
            chip.Level.AddToClassList("rx-chip-level");
            chip.Level.pickingMode = PickingMode.Ignore;
            chip.Root.Add(chip.Level);
            _abilities.Add(chip.Root);
            return chip;
        }

        void ShowToast(string text)
        {
            if (_toast == null) return;
            _toast.text = text;
            _toast.AddToClassList("rx-toast--visible");
            _toastHide?.Pause();
            _toastHide = _toast.schedule.Execute(() => _toast.RemoveFromClassList("rx-toast--visible")).StartingIn(ToastMs);
        }

        void OnLocaleChanged()
        {
            _slotsDirty = true;
            _abilitiesDirty = true;
        }

        public void DisposeRun()
        {
            if (_ctx.Abilities != null) _ctx.Abilities.Changed -= OnAbilityChanged;
            if (_inventory != null)
            {
                _inventory.Inventory.Changed -= OnSlotChanged;
                _inventory.Used -= OnItemUsed;
                _inventory.UseDenied -= OnUseDenied;
            }
            if (_levels != null) _levels.FallbackGranted -= OnFallbackGranted;
            if (_root != null)
            {
                _root.Input.DeviceKindChanged -= OnDeviceChanged;
                _root.Localization.Changed -= OnLocaleChanged;
            }
            _items?.RemoveFromHierarchy();
            _abilities?.RemoveFromHierarchy();
            _toast?.RemoveFromHierarchy();
            _built = false;
        }
    }
}
