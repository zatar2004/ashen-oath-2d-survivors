using System.Collections.Generic;
using AshenOath.Core;
using AshenOath.Progression;
using NUnit.Framework;

namespace AshenOath.Tests
{
    public sealed class OfferGeneratorTests
    {
        const int Seeds = 4000;

        /// <summary>Spreads consecutive integers over the seed space (SplitMix64 finaliser).</summary>
        static Rng SeededRng(int i)
        {
            ulong z = (ulong)(i + 1) * 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return new Rng(z ^ (z >> 31));
        }

        static OfferCandidate New(string id, float weight = 50f, bool inPool = true, int maxLevel = 5) =>
            new OfferCandidate { Item = id, OwnedLevel = 0, MaxLevel = maxLevel, Weight = weight, InStagePool = inPool };

        static OfferCandidate Owned(string id, int level, int maxLevel = 5, bool inPool = true) =>
            new OfferCandidate { Item = id, OwnedLevel = level, MaxLevel = maxLevel, Weight = 50f, InStagePool = inPool };

        static List<OfferCandidate> ManyNew(int count)
        {
            var list = new List<OfferCandidate>();
            for (int i = 0; i < count; i++) list.Add(New("new_" + i));
            return list;
        }

        [Test]
        public void Chances_FollowReferenceFormulas()
        {
            Assert.AreEqual(0f, OfferGenerator.FourthCardChance(1f), 1e-6f);
            Assert.AreEqual(0.5f, OfferGenerator.FourthCardChance(2f), 1e-6f);
            Assert.AreEqual(0f, OfferGenerator.FourthCardChance(0.5f), 1e-6f, "luck below 1 never gives a 4th card");
            Assert.AreEqual(0.3f, OfferGenerator.OwnedPreferenceChance(1f, 3), 1e-5f, "odd level, luck 1");
            Assert.AreEqual(0.6f, OfferGenerator.OwnedPreferenceChance(1f, 2), 1e-5f, "even level, luck 1");
            Assert.AreEqual(0.8f, OfferGenerator.OwnedPreferenceChance(2f, 5), 1e-5f, "odd level, luck 2");
            Assert.AreEqual(1f, OfferGenerator.OwnedPreferenceChance(2f, 4), 1e-6f, "even level, luck 2 clamps to 1");
        }

        [Test]
        public void Offers_NeverContainDuplicates()
        {
            var gen = new OfferGenerator();
            var candidates = ManyNew(10);
            candidates.Add(Owned("owned_a", 2));
            candidates.Add(Owned("owned_b", 4));
            candidates.Add(Owned("owned_c", 1));
            candidates.Add(candidates[0]); // the same item listed twice must still appear at most once
            var result = new List<int>();
            for (int s = 0; s < 1000; s++)
            {
                gen.Generate(candidates, 2f, s + 2, SeededRng(s), result);
                var seen = new HashSet<object>();
                foreach (int index in result)
                    Assert.IsTrue(seen.Add(candidates[index].Item), $"duplicate {candidates[index].Item} for seed {s}");
            }
        }

        [Test]
        public void MaxedAbilities_AreNeverOffered()
        {
            var gen = new OfferGenerator();
            var candidates = new List<OfferCandidate>
            {
                Owned("maxed_weapon", 5, 5),
                Owned("oathsteel", 1, 1, inPool: false),
                Owned("upgradable", 3, 5),
                New("fresh_a"),
                New("fresh_b"),
                New("fresh_c"),
            };
            var result = new List<int>();
            for (int s = 0; s < 500; s++)
            {
                gen.Generate(candidates, 2f, s, SeededRng(s), result);
                foreach (int index in result)
                {
                    var item = (string)candidates[index].Item;
                    Assert.AreNotEqual("maxed_weapon", item);
                    Assert.AreNotEqual("oathsteel", item);
                }
            }
        }

        [Test]
        public void NewAbilitiesOutsideStagePool_AreExcluded_ButOwnedOnesStayUpgradable()
        {
            var gen = new OfferGenerator();
            var candidates = new List<OfferCandidate>
            {
                New("not_in_pool", inPool: false),
                Owned("owned_not_in_pool", 2, 5, inPool: false),
            };
            var result = new List<int>();
            gen.Generate(candidates, 1f, 2, SeededRng(1), result);
            Assert.AreEqual(1, result.Count);
            Assert.AreEqual("owned_not_in_pool", candidates[result[0]].Item);
        }

        [Test]
        public void FourthCard_AtLuckOne_NeverAppears()
        {
            var gen = new OfferGenerator();
            var candidates = ManyNew(12);
            var result = new List<int>();
            for (int s = 0; s < Seeds; s++)
            {
                int n = gen.Generate(candidates, 1f, (s % 20) + 2, SeededRng(s), result);
                Assert.AreEqual(3, n, $"seed {s}");
            }
        }

        [Test]
        public void FourthCard_AtLuckTwo_AppearsAboutHalfTheTime()
        {
            var gen = new OfferGenerator();
            var candidates = ManyNew(12);
            var result = new List<int>();
            int fours = 0;
            for (int s = 0; s < Seeds; s++)
            {
                int n = gen.Generate(candidates, 2f, (s % 20) + 2, SeededRng(s), result);
                Assert.That(n, Is.EqualTo(3).Or.EqualTo(4));
                if (n == 4) fours++;
            }
            float rate = (float)fours / Seeds;
            Assert.That(rate, Is.InRange(0.45f, 0.55f), $"4th-card rate {rate:0.000}");
        }

        [Test]
        public void ExhaustedPool_ReturnsZeroCards()
        {
            var gen = new OfferGenerator();
            var candidates = new List<OfferCandidate>
            {
                Owned("a", 5, 5),
                Owned("b", 1, 1),
                New("c", inPool: false),
            };
            var result = new List<int> { 99 };
            Assert.AreEqual(0, gen.CountEligible(candidates));
            Assert.AreEqual(0, gen.Generate(candidates, 2f, 4, SeededRng(3), result));
            Assert.AreEqual(0, result.Count);
            Assert.AreEqual(0, gen.Generate(new List<OfferCandidate>(), 1f, 2, SeededRng(4), result));
        }

        [Test]
        public void FewerEligible_GiveFewerCards()
        {
            var gen = new OfferGenerator();
            var candidates = new List<OfferCandidate> { New("only_new"), Owned("only_owned", 1) };
            var result = new List<int>();
            for (int s = 0; s < 200; s++)
                Assert.AreEqual(2, gen.Generate(candidates, 3f, s, SeededRng(s), result));
        }

        [Test]
        public void OwnedPreference_AtEvenLevelWithLuckTwo_AlwaysLeadsWithOwnedUpgrades()
        {
            // chance = clamp01(1 + 0.3*2 - 1/2) = 1: both owned-preference rolls succeed.
            var gen = new OfferGenerator();
            var candidates = ManyNew(8);
            candidates.Add(Owned("owned_a", 1));
            candidates.Add(Owned("owned_b", 2));
            candidates.Add(Owned("owned_c", 3));
            var result = new List<int>();
            for (int s = 0; s < 300; s++)
            {
                gen.Generate(candidates, 2f, 4, SeededRng(s), result);
                Assert.IsTrue(candidates[result[0]].IsOwned, $"seed {s}");
                Assert.IsTrue(candidates[result[1]].IsOwned, $"seed {s}");
                Assert.IsFalse(candidates[result[2]].IsOwned, "remaining slots take new abilities first");
            }
        }

        [Test]
        public void OwnedPreference_AtLuckOne_MatchesParityChance()
        {
            // Luck 1: odd level 0.3, even level 0.6 per roll; with one owned candidate the first card
            // is owned exactly when the single roll succeeds.
            var gen = new OfferGenerator();
            var candidates = ManyNew(8);
            candidates.Add(Owned("owned", 2));
            var result = new List<int>();
            int oddHits = 0, evenHits = 0;
            for (int s = 0; s < Seeds; s++)
            {
                gen.Generate(candidates, 1f, 3, SeededRng(s), result);
                if (candidates[result[0]].IsOwned) oddHits++;
                gen.Generate(candidates, 1f, 4, SeededRng(s + Seeds), result);
                if (candidates[result[0]].IsOwned) evenHits++;
            }
            Assert.That((float)oddHits / Seeds, Is.InRange(0.25f, 0.35f));
            Assert.That((float)evenHits / Seeds, Is.InRange(0.55f, 0.65f));
        }

        [Test]
        public void FixedCount_OverridesTheThreeOrFourRule()
        {
            var gen = new OfferGenerator();
            var candidates = ManyNew(10);
            var result = new List<int>();
            for (int s = 0; s < 200; s++)
                Assert.AreEqual(2, gen.Generate(candidates, 5f, s, SeededRng(s), result, fixedCount: 2));
        }

        [Test]
        public void Weights_BiasNewPicks()
        {
            // One heavy candidate (weight 50) against nine light ones (weight 1): the heavy one should
            // be on nearly every 3-card offer.
            var gen = new OfferGenerator();
            var candidates = new List<OfferCandidate> { New("heavy", 50f) };
            for (int i = 0; i < 9; i++) candidates.Add(New("light_" + i, 1f));
            var result = new List<int>();
            int heavy = 0;
            for (int s = 0; s < 1000; s++)
            {
                gen.Generate(candidates, 1f, 2, SeededRng(s), result);
                foreach (int index in result) if ((string)candidates[index].Item == "heavy") heavy++;
            }
            Assert.Greater(heavy, 950);
        }
    }
}
