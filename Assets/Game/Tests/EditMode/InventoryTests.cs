using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Inventory;
using NUnit.Framework;
using UnityEngine;

namespace AshenOath.Tests
{
    public sealed class InventoryTests
    {
        readonly List<ConsumableDefinition> _created = new List<ConsumableDefinition>();
        ConsumableDefinition _draught, _elixir, _charm, _bomb;

        ConsumableDefinition Make(string id, int slot, int capacity, ConsumableEffect effect)
        {
            var c = ScriptableObject.CreateInstance<ConsumableDefinition>();
            c.id = id;
            c.slot = slot;
            c.stackCapacity = capacity;
            c.effect = effect;
            _created.Add(c);
            return c;
        }

        [SetUp]
        public void SetUp()
        {
            _draught = Make("healing_draught", 0, 2, ConsumableEffect.HealInstant);
            _elixir = Make("crimson_elixir", 1, 2, ConsumableEffect.HealOverTime);
            _charm = Make("lodestone_charm", 2, 1, ConsumableEffect.Magnet);
            _bomb = Make("alchemists_bomb", 3, 2, ConsumableEffect.Bomb);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var c in _created) Object.DestroyImmediate(c);
            _created.Clear();
        }

        ConsumableInventory NewInventory() => new ConsumableInventory(new[] { _draught, _elixir, _charm, _bomb });

        [Test]
        public void EachSlot_HoldsUpToItsCapacity()
        {
            var inv = NewInventory();
            Assert.IsTrue(inv.TryAdd(_draught));
            Assert.IsTrue(inv.TryAdd(_draught));
            Assert.IsFalse(inv.TryAdd(_draught), "healing draught capacity is 2");
            Assert.AreEqual(2, inv.CountAt(0));

            Assert.IsTrue(inv.TryAdd(_charm));
            Assert.IsFalse(inv.TryAdd(_charm), "lodestone charm capacity is 1");
            Assert.AreEqual(1, inv.CountAt(2));
            Assert.AreEqual(1, inv.CapacityAt(2));
        }

        [Test]
        public void EmptySlots_ShowTheirRegisteredItem()
        {
            var inv = NewInventory();
            Assert.AreSame(_draught, inv.DefinitionAt(0));
            Assert.AreSame(_bomb, inv.DefinitionAt(3));
            Assert.AreEqual(0, inv.CountAt(3));
            Assert.IsNull(inv.DefinitionAt(4));
        }

        [Test]
        public void Reservations_CountAgainstCapacity()
        {
            var inv = NewInventory();
            Assert.IsTrue(inv.TryReserve(_bomb));
            Assert.IsTrue(inv.TryReserve(_bomb));
            Assert.IsFalse(inv.TryReserve(_bomb), "two bombs in flight fill the slot");
            Assert.IsFalse(inv.TryAdd(_bomb), "no direct add past reserved capacity either");
            Assert.AreEqual(0, inv.CountAt(3));
            Assert.AreEqual(2, inv.ReservedAt(3));

            Assert.IsTrue(inv.CommitReservation(_bomb));
            Assert.AreEqual(1, inv.CountAt(3));
            Assert.AreEqual(1, inv.ReservedAt(3));
            Assert.IsFalse(inv.TryReserve(_bomb), "still full: 1 stored + 1 in flight");

            Assert.IsTrue(inv.CommitReservation(_bomb));
            Assert.AreEqual(2, inv.CountAt(3));
            Assert.AreEqual(0, inv.ReservedAt(3));
        }

        [Test]
        public void SimultaneousPickups_NeverOverfill()
        {
            var inv = NewInventory();
            Assert.IsTrue(inv.TryAdd(_elixir));
            int accepted = 0;
            for (int i = 0; i < 5; i++) if (inv.TryReserve(_elixir)) accepted++;
            Assert.AreEqual(1, accepted, "only one more elixir fits");
            for (int i = 0; i < 5; i++) inv.CommitReservation(_elixir);
            Assert.AreEqual(2, inv.CountAt(1));
            Assert.AreEqual(0, inv.ReservedAt(1));
        }

        [Test]
        public void CancelledReservation_FreesSpace()
        {
            var inv = NewInventory();
            Assert.IsTrue(inv.TryReserve(_charm));
            Assert.IsFalse(inv.CanAccept(_charm));
            inv.CancelReservation(_charm);
            Assert.IsTrue(inv.CanAccept(_charm));
            Assert.AreEqual(0, inv.ReservedAt(2));
            Assert.IsFalse(inv.CommitReservation(_charm), "nothing left to commit");
        }

        [Test]
        public void Using_RemovesOneItem_AndEmptySlotsRefuse()
        {
            var inv = NewInventory();
            inv.TryAdd(_draught);
            inv.TryAdd(_draught);
            Assert.IsTrue(inv.TryTake(0, out var used));
            Assert.AreSame(_draught, used);
            Assert.AreEqual(1, inv.CountAt(0));
            Assert.IsTrue(inv.TryTake(0, out _));
            Assert.IsFalse(inv.TryTake(0, out var none));
            Assert.IsNull(none);
            Assert.IsFalse(inv.TryTake(7, out _), "invalid slot");
        }

        [Test]
        public void ReservedItems_CannotBeUsedBeforeTheyArrive()
        {
            var inv = NewInventory();
            Assert.IsTrue(inv.TryReserve(_draught));
            Assert.IsFalse(inv.TryTake(0, out _));
            inv.CommitReservation(_draught);
            Assert.IsTrue(inv.TryTake(0, out _));
        }

        [Test]
        public void ItemsWithoutAValidSlot_AreRefused()
        {
            var stray = Make("stray", 9, 3, ConsumableEffect.HealInstant);
            var inv = NewInventory();
            Assert.IsFalse(inv.CanAccept(stray));
            Assert.IsFalse(inv.TryReserve(stray));
            Assert.IsFalse(inv.TryAdd(stray));
            Assert.IsFalse(inv.CanAccept(null));
        }

        [Test]
        public void ChangedEvent_ReportsTheSlot()
        {
            var inv = NewInventory();
            var slots = new List<int>();
            inv.Changed += s => slots.Add(s);
            inv.TryReserve(_bomb);
            inv.CommitReservation(_bomb);
            inv.TryTake(3, out _);
            inv.TryAdd(_draught);
            CollectionAssert.AreEqual(new[] { 3, 3, 3, 0 }, slots);
        }
    }
}
