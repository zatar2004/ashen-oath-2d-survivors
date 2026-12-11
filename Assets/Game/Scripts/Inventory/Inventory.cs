using System;
using System.Collections.Generic;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.Inventory
{
    /// <summary>
    /// Four consumable slots, one per <see cref="ConsumableDefinition.slot"/>, each holding up to
    /// the definition's stack capacity. Items already flying to the player hold a reservation that
    /// counts against capacity, so several pickups arriving at once can never overfill a slot; a
    /// pickup that cannot reserve space simply stays on the ground. Pure logic (no scene objects).
    /// </summary>
    public sealed class ConsumableInventory
    {
        public const int SlotCount = 4;

        sealed class Slot
        {
            /// <summary>The definition registered for this slot (shown when empty).</summary>
            public ConsumableDefinition Home;
            /// <summary>The definition currently stored or reserved (null when empty).</summary>
            public ConsumableDefinition Held;
            public int Count;
            public int Reserved;
        }

        readonly Slot[] _slots = new Slot[SlotCount];

        /// <summary>Raised with the slot index whenever a count or reservation changes.</summary>
        public event Action<int> Changed;

        public ConsumableInventory(IEnumerable<ConsumableDefinition> definitions)
        {
            for (int i = 0; i < SlotCount; i++) _slots[i] = new Slot();
            if (definitions == null) return;
            foreach (var def in definitions)
            {
                int s = SlotOf(def);
                if (s >= 0 && _slots[s].Home == null) _slots[s].Home = def;
            }
        }

        public static bool IsValidSlot(int slot) => slot >= 0 && slot < SlotCount;

        /// <summary>The slot an item goes to, or -1 when it has no valid slot.</summary>
        public static int SlotOf(ConsumableDefinition def) => def != null && IsValidSlot(def.slot) ? def.slot : -1;

        /// <summary>What the slot holds, or the definition registered for it when empty.</summary>
        public ConsumableDefinition DefinitionAt(int slot) => IsValidSlot(slot) ? (_slots[slot].Held ?? _slots[slot].Home) : null;

        public int CountAt(int slot) => IsValidSlot(slot) ? _slots[slot].Count : 0;
        public int ReservedAt(int slot) => IsValidSlot(slot) ? _slots[slot].Reserved : 0;

        public int CapacityAt(int slot)
        {
            var def = DefinitionAt(slot);
            return def != null ? Mathf.Max(0, def.stackCapacity) : 0;
        }

        /// <summary>True when one more item of this kind fits (stored + reserved below capacity).</summary>
        public bool CanAccept(ConsumableDefinition def)
        {
            int s = SlotOf(def);
            if (s < 0) return false;
            var slot = _slots[s];
            if (slot.Held != null && slot.Held != def && slot.Count + slot.Reserved > 0) return false;
            return slot.Count + slot.Reserved < Mathf.Max(0, def.stackCapacity);
        }

        /// <summary>Reserves space for an item that is on its way. False (and nothing changes) when full.</summary>
        public bool TryReserve(ConsumableDefinition def)
        {
            if (!CanAccept(def)) return false;
            int s = def.slot;
            _slots[s].Held = def;
            _slots[s].Reserved++;
            Changed?.Invoke(s);
            return true;
        }

        /// <summary>Turns a reservation into a stored item.</summary>
        public bool CommitReservation(ConsumableDefinition def)
        {
            int s = SlotOf(def);
            if (s < 0) return false;
            var slot = _slots[s];
            if (slot.Reserved <= 0 || slot.Held != def) return false;
            slot.Reserved--;
            slot.Count++;
            Changed?.Invoke(s);
            return true;
        }

        /// <summary>Releases a reservation whose item will not arrive.</summary>
        public void CancelReservation(ConsumableDefinition def)
        {
            int s = SlotOf(def);
            if (s < 0) return;
            var slot = _slots[s];
            if (slot.Reserved <= 0 || slot.Held != def) return;
            slot.Reserved--;
            if (slot.Count + slot.Reserved == 0) slot.Held = null;
            Changed?.Invoke(s);
        }

        /// <summary>Stores an item immediately (no flight). False when full.</summary>
        public bool TryAdd(ConsumableDefinition def)
        {
            if (!CanAccept(def)) return false;
            int s = def.slot;
            _slots[s].Held = def;
            _slots[s].Count++;
            Changed?.Invoke(s);
            return true;
        }

        /// <summary>Removes one stored item from the slot (first in, first out within one kind).</summary>
        public bool TryTake(int slot, out ConsumableDefinition def)
        {
            def = null;
            if (!IsValidSlot(slot)) return false;
            var s = _slots[slot];
            if (s.Count <= 0 || s.Held == null) return false;
            def = s.Held;
            s.Count--;
            if (s.Count + s.Reserved == 0) s.Held = null;
            Changed?.Invoke(slot);
            return true;
        }
    }
}
