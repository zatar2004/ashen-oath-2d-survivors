using System;
using UnityEngine;

namespace AshenOath.Data
{
    /// <summary>
    /// Explicit per-level values (index 0 = level 1). Values are listed in full rather than as
    /// increments so BALANCE.md and the upgrade cards show exactly what each level does.
    /// </summary>
    [Serializable]
    public struct LeveledFloat
    {
        public float[] values;

        public LeveledFloat(params float[] v) { values = v; }

        public float At(int level)
        {
            if (values == null || values.Length == 0) return 0f;
            return values[Mathf.Clamp(level - 1, 0, values.Length - 1)];
        }

        public int Count => values?.Length ?? 0;
        public bool Changes(int fromLevel, int toLevel) => !Mathf.Approximately(At(fromLevel), At(toLevel));
    }

    [Serializable]
    public struct LeveledInt
    {
        public int[] values;

        public LeveledInt(params int[] v) { values = v; }

        public int At(int level)
        {
            if (values == null || values.Length == 0) return 0;
            return values[Mathf.Clamp(level - 1, 0, values.Length - 1)];
        }

        public int Count => values?.Length ?? 0;
        public bool Changes(int fromLevel, int toLevel) => At(fromLevel) != At(toLevel);
    }
}
