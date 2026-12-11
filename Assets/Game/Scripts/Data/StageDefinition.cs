using System;
using UnityEngine;

namespace AshenOath.Data
{
    [Serializable]
    public struct RateKey
    {
        public float time;
        public float perSecond;
    }

    /// <summary>Spawn probabilities at a time, one weight per entry of StageDefinition.enemyTypes.</summary>
    [Serializable]
    public struct ProbabilityKey
    {
        public float time;
        public float[] weights;
    }

    [Serializable]
    public struct HealthKey
    {
        public float time;
        [Tooltip("Flat HP added before multiplying.")]
        public float additive;
        [Tooltip("Final multiplier on (base + additive).")]
        public float multiplier;
    }

    [CreateAssetMenu(menuName = "Ashen Oath/Stage")]
    public sealed class StageDefinition : ScriptableObject
    {
        public string id = "fallen_watch";
        public string nameKey;

        [Header("Timing")]
        public float duration = 600f;
        public float minibossTime = 300f;
        public BossDefinition miniboss;
        public BossDefinition finalBoss;

        [Header("Regular enemies (fixed order: weights index into this array)")]
        public EnemyDefinition[] enemyTypes = Array.Empty<EnemyDefinition>();
        public RateKey[] spawnRate = Array.Empty<RateKey>();
        public ProbabilityKey[] probabilities = Array.Empty<ProbabilityKey>();
        public HealthKey[] meleeHealth = Array.Empty<HealthKey>();
        public HealthKey[] specialistHealth = Array.Empty<HealthKey>();

        [Header("Spawn placement")]
        [Tooltip("Extra distance beyond the visible area where enemies appear.")]
        public float spawnBuffer = 1.5f;
        [Tooltip("0 = uniform around the screen, 1 = always ahead of the player's movement.")]
        [Range(0f, 1f)] public float movementDirectionBias = 0.45f;
        [Tooltip("At most this many enemies are created in one frame; the rest are carried over.")]
        public int maxSpawnsPerFrame = 12;

        [Header("Loot and chests")]
        public int initialGems = 25;
        public float initialGemRadius = 6f;
        public int initialChests = 1;
        public float chestInterval = 30f;
        public int chestsPerInterval = 2;
        public ChestDefinition treasureChest;
        public ChestDefinition abilityChest;
        public float chestMinDistance = 5f;
        public float chestMaxDistance = 11f;

        [Header("Presentation")]
        public AudioCue music;
        public AudioCue bossMusic;
    }
}
