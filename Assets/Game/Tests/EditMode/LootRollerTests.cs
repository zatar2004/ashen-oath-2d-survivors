using System.Collections.Generic;
using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Loot;
using NUnit.Framework;

namespace AshenOath.Tests
{
    public sealed class LootRollerTests
    {
        [Test]
        public void Split_PreservesTheTotal_WithStandardDenominations()
        {
            var pieces = new List<int>();
            LootRoller.Split(87, LootRoller.CoinDenominations, pieces);
            CollectionAssert.AreEqual(new[] { 50, 30, 5, 2 }, pieces);

            LootRoller.Split(63, LootRoller.GemDenominations, pieces);
            CollectionAssert.AreEqual(new[] { 50, 10, 2, 1 }, pieces);
        }

        [Test]
        public void Split_FoldsTheRemainder_WhenPiecesAreCapped()
        {
            var pieces = new List<int>();
            LootRoller.Split(1000, LootRoller.GemDenominations, pieces, maxPieces: 3);
            Assert.AreEqual(3, pieces.Count);
            int sum = 0;
            foreach (int p in pieces) sum += p;
            Assert.AreEqual(1000, sum);
        }

        [Test]
        public void Tiers_MatchTheSpriteTables()
        {
            Assert.AreEqual(0, LootRoller.GemTier(1));
            Assert.AreEqual(1, LootRoller.GemTier(2));
            Assert.AreEqual(2, LootRoller.GemTier(10));
            Assert.AreEqual(3, LootRoller.GemTier(50));
            Assert.AreEqual(3, LootRoller.GemTier(137), "merged gems use the highest tier they reach");
            Assert.AreEqual(0, LootRoller.CoinTier(1));
            Assert.AreEqual(2, LootRoller.CoinTier(5));
            Assert.AreEqual(3, LootRoller.CoinTier(30));
            Assert.AreEqual(4, LootRoller.CoinTier(50));
        }

        [Test]
        public void Roll_NoneEntriesMeanNothing_AndWeightsAreRespected()
        {
            var table = new LootTable
            {
                rolls = 1,
                entries = new[]
                {
                    new LootEntry { type = LootType.None, weight = 75f },
                    new LootEntry { type = LootType.ExperienceGem, value = 1, weight = 25f },
                },
            };
            var rng = new Rng(12345);
            var results = new List<LootEntry>();
            const int N = 8000;
            for (int i = 0; i < N; i++) LootRoller.Roll(table, rng, results);
            float rate = (float)results.Count / N;
            Assert.That(rate, Is.InRange(0.22f, 0.28f));
            foreach (var e in results) Assert.AreEqual(LootType.ExperienceGem, e.type);
        }

        [Test]
        public void Roll_MakesOneDrawPerRoll()
        {
            var table = new LootTable
            {
                rolls = 3,
                entries = new[] { new LootEntry { type = LootType.Coin, value = 5, weight = 1f } },
            };
            var results = new List<LootEntry>();
            Assert.AreEqual(3, LootRoller.Roll(table, new Rng(7), results));
            Assert.AreEqual(3, results.Count);
        }

        [Test]
        public void Roll_EmptyOrWeightlessTables_DropNothing()
        {
            var results = new List<LootEntry>();
            Assert.AreEqual(0, LootRoller.Roll(null, new Rng(1), results));
            Assert.AreEqual(0, LootRoller.Roll(new LootTable(), new Rng(1), results));
            var zero = new LootTable { entries = new[] { new LootEntry { type = LootType.Coin, value = 1, weight = 0f } } };
            Assert.AreEqual(0, LootRoller.Roll(zero, new Rng(1), results));
            Assert.AreEqual(0, results.Count);
        }
    }
}
