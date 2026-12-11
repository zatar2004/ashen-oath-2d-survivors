using AshenOath.Data;

namespace AshenOath.Gameplay
{
    /// <summary>
    /// Experience requirements. Requirement(L) is the experience needed to go from level L to L+1.
    /// Requirement(1) = firstLevelRequirement (5). Each time a new level L is reached, the next
    /// requirement grows by a band increment chosen by L: +10 below level 10, +13 for 10-19,
    /// +16 for 20-29 and +20 from level 30. So: 5, 15, 25, ..., 85 (level 9), 98 (level 10), ...
    /// </summary>
    public sealed class LevelCurve
    {
        readonly int _first;
        readonly int _incBelow10, _inc10To19, _inc20To29, _inc30Plus;

        public LevelCurve(CombatSettings settings)
            : this(settings.firstLevelRequirement, settings.increaseBelow10, settings.increase10To19,
                   settings.increase20To29, settings.increase30Plus) { }

        public LevelCurve(int first, int incBelow10, int inc10To19, int inc20To29, int inc30Plus)
        {
            _first = first;
            _incBelow10 = incBelow10;
            _inc10To19 = inc10To19;
            _inc20To29 = inc20To29;
            _inc30Plus = inc30Plus;
        }

        public int IncrementOnReaching(int newLevel)
        {
            if (newLevel < 10) return _incBelow10;
            if (newLevel < 20) return _inc10To19;
            if (newLevel < 30) return _inc20To29;
            return _inc30Plus;
        }

        public int Requirement(int level)
        {
            if (level <= 1) return _first;
            int req = _first;
            for (int l = 2; l <= level; l++) req += IncrementOnReaching(l);
            return req;
        }
    }

    /// <summary>Experience bank: converts gained experience into queued level-ups.</summary>
    public sealed class ExperienceTrack
    {
        readonly LevelCurve _curve;

        public int Level { get; private set; } = 1;
        public int Experience { get; private set; }
        public int Requirement => _curve.Requirement(Level);
        public float Progress => Requirement <= 0 ? 0f : (float)Experience / Requirement;

        public ExperienceTrack(LevelCurve curve) { _curve = curve; }

        /// <summary>Adds experience and returns how many levels were gained (possibly several).</summary>
        public int Add(int amount)
        {
            if (amount <= 0) return 0;
            Experience += amount;
            int gained = 0;
            while (Experience >= Requirement)
            {
                Experience -= Requirement;
                Level++;
                gained++;
            }
            return gained;
        }
    }
}
