using System;
using UnityEngine;

namespace AshenOath.Data
{
    /// <summary>Global combat tuning shared by every run.</summary>
    [Serializable]
    public sealed class CombatSettings
    {
        [Header("Player")]
        public float playerBaseMoveSpeed = 3.3f;
        public float playerAcceleration = 55f;
        public float playerDeceleration = 70f;
        public float playerHurtRadius = 0.38f;
        public float playerBodyRadius = 0.32f;
        [Tooltip("Seconds of invulnerability after taking a hit (0 = only per-attacker cooldowns apply).")]
        public float playerHitGrace = 0f;
        public float basePickupRange = 1.4f;

        [Header("Experience")]
        public int firstLevelRequirement = 5;
        [Tooltip("Requirement increase applied after reaching a level in each band (see LevelCurve).")]
        public int increaseBelow10 = 10;
        public int increase10To19 = 13;
        public int increase20To29 = 16;
        public int increase30Plus = 20;

        [Header("Knockback")]
        public float knockbackDecay = 12f;
        public float maxKnockbackSpeed = 14f;

        [Header("Feedback")]
        public float hitFlashSeconds = 0.07f;
        public float playerHitStopSeconds = 0.05f;
        public float bossHitStopSeconds = 0.03f;

        [Header("Limits")]
        public int maxAliveEnemies = 420;
        public int maxDamageNumbers = 80;
        public int maxPickups = 900;
    }
}
