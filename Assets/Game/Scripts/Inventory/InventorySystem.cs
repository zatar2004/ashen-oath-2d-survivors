using System;
using System.Collections.Generic;
using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Loot;

namespace AshenOath.Inventory
{
    /// <summary>
    /// Run-side owner of the consumable inventory: listens to the item buttons
    /// (InputService.ItemPressed), applies the item on the next simulation step, and ticks
    /// lasting effects. Items can be used only while the run is playing and not paused.
    /// </summary>
    public sealed class InventorySystem : IRunSystem, IRunView, IRunDisposable
    {
        const int MaxQueuedUses = 4;

        readonly RunContext _ctx;
        readonly ConsumableEffects _effects;
        readonly Queue<int> _pendingUses = new Queue<int>(MaxQueuedUses);
        GameRoot _root;

        public int Order => SystemOrder.Inventory;
        public ConsumableInventory Inventory { get; }
        public ConsumableEffects Effects => _effects;

        /// <summary>Raised after an item was used (slot, definition).</summary>
        public event Action<int, ConsumableDefinition> Used;
        /// <summary>Raised when a use was requested on an empty slot.</summary>
        public event Action<int> UseDenied;

        public InventorySystem(RunContext ctx)
        {
            _ctx = ctx;
            Inventory = new ConsumableInventory(ctx.Config != null ? ctx.Config.consumables : null);
            _effects = new ConsumableEffects(ctx);
            _root = GameRoot.Instance;
            if (_root != null && _root.Input != null) _root.Input.ItemPressed += OnItemPressed;
        }

        bool CanUseNow =>
            _ctx.State == RunState.Playing &&
            _ctx.Player != null && _ctx.Player.Alive &&
            (_root == null || !_root.Pause.IsPaused);

        void OnItemPressed(int slot) => RequestUse(slot);

        /// <summary>Queues a use of the slot for the next simulation step (ignored while paused or after the run).</summary>
        public void RequestUse(int slot)
        {
            if (!ConsumableInventory.IsValidSlot(slot) || !CanUseNow) return;
            if (_pendingUses.Count < MaxQueuedUses) _pendingUses.Enqueue(slot);
        }

        /// <summary>Uses one item from the slot right now. False when the slot is empty.</summary>
        public bool TryUse(int slot)
        {
            var cues = _ctx.Config != null ? _ctx.Config.audio : null;
            if (!Inventory.TryTake(slot, out var def))
            {
                LootSfx.PlayUi(cues?.uiDenied);
                UseDenied?.Invoke(slot);
                return false;
            }
            _effects.Apply(def);
            var at = _ctx.Player != null ? _ctx.Player.Position : UnityEngine.Vector2.zero;
            LootSfx.Play(cues?.consumableUse, at);
            if (def.useSound != null) LootSfx.Play(def.useSound, at);
            Used?.Invoke(slot, def);
            return true;
        }

        public void Tick(float dt)
        {
            while (_pendingUses.Count > 0)
            {
                int slot = _pendingUses.Dequeue();
                if (_ctx.Player != null && _ctx.Player.Alive) TryUse(slot);
            }
            _effects.Tick(dt);
        }

        public void SyncViews(float frameDelta)
        {
            // A press that arrived just before a pause must not fire when the game resumes.
            if (_root != null && _root.Pause.IsPaused) _pendingUses.Clear();
        }

        public void DisposeRun()
        {
            if (_root != null && _root.Input != null) _root.Input.ItemPressed -= OnItemPressed;
            _pendingUses.Clear();
            _effects.Clear();
            Used = null;
            UseDenied = null;
        }
    }
}
