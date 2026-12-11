using System;
using UnityEngine;

namespace AshenOath.Data
{
    /// <summary>A straight-flying projectile (enemy bolts, boss volleys, flask fragments).</summary>
    [Serializable]
    public sealed class ProjectileSpec
    {
        public Sprite sprite;
        public float speed = 6f;
        public float damage = 5f;
        public float lifetime = 4f;
        public float radius = 0.18f;
        [Tooltip("Extra targets a projectile may pass through (0 = stops at the first hit).")]
        public int pierce;
        public float spinDegreesPerSecond;
        public float visualScale = 1f;
        public bool alignToVelocity = true;
        public AudioCue hitSound;
    }

    /// <summary>A lingering ground area (fire, plague puddle, gravity well).</summary>
    [Serializable]
    public sealed class HazardSpec
    {
        public Sprite sprite;
        public float radius = 1.2f;
        public float duration = 3f;
        public float tickInterval = 0.5f;
        public float damagePerTick = 3f;
        [Tooltip("Units per second pulling targets toward the centre (gravity vessels).")]
        public float pullStrength;
        [Tooltip("Seconds the area is shown as a telegraph before it becomes harmful.")]
        public float armDelay;
        public AudioCue loopSound;
    }
}
