using AshenOath.Data;
using AshenOath.Gameplay;
using NUnit.Framework;

namespace AshenOath.Tests
{
    public sealed class LevelCurveTests
    {
        static LevelCurve DefaultCurve() => new LevelCurve(new CombatSettings());

        [Test]
        public void Requirements_FollowTheReferenceSequence()
        {
            var curve = DefaultCurve();
            int[] expected = { 5, 15, 25, 35, 45, 55, 65, 75, 85, 98, 111, 124 };
            for (int level = 1; level <= expected.Length; level++)
                Assert.AreEqual(expected[level - 1], curve.Requirement(level), $"requirement at level {level}");
        }

        [Test]
        public void Requirements_UseEachBandIncrement()
        {
            var curve = DefaultCurve();
            Assert.AreEqual(215, curve.Requirement(19));
            Assert.AreEqual(231, curve.Requirement(20), "+16 from level 20");
            Assert.AreEqual(375, curve.Requirement(29));
            Assert.AreEqual(395, curve.Requirement(30), "+20 from level 30");
        }

        [Test]
        public void CumulativeExperience_ToReachLevel10_Is405()
        {
            var track = new ExperienceTrack(DefaultCurve());
            Assert.AreEqual(9, track.Add(405));
            Assert.AreEqual(10, track.Level);
            Assert.AreEqual(0, track.Experience);
        }

        [Test]
        public void OnePickup_CanGainSeveralLevels_AndKeepsTheRemainder()
        {
            var track = new ExperienceTrack(DefaultCurve());
            // 5 (1->2) + 15 (2->3) + 25 (3->4) = 45; 50 leaves 5 toward level 5.
            int gained = track.Add(50);
            Assert.AreEqual(3, gained);
            Assert.AreEqual(4, track.Level);
            Assert.AreEqual(5, track.Experience);
            Assert.AreEqual(35, track.Requirement);
            Assert.AreEqual(5f / 35f, track.Progress, 1e-6f);
        }

        [Test]
        public void InitialGems_ReachLevelThree()
        {
            // 25 gems worth 1 (reference): level 3 with 5/25 toward level 4.
            var track = new ExperienceTrack(DefaultCurve());
            int gained = 0;
            for (int i = 0; i < 25; i++) gained += track.Add(1);
            Assert.AreEqual(2, gained);
            Assert.AreEqual(3, track.Level);
            Assert.AreEqual(5, track.Experience);
        }

        [Test]
        public void NonPositiveExperience_IsIgnored()
        {
            var track = new ExperienceTrack(DefaultCurve());
            Assert.AreEqual(0, track.Add(0));
            Assert.AreEqual(0, track.Add(-10));
            Assert.AreEqual(1, track.Level);
            Assert.AreEqual(0, track.Experience);
        }
    }
}
