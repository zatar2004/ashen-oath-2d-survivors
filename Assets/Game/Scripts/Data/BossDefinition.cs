using System;
using UnityEngine;

namespace AshenOath.Data
{
    public enum BossAttackType
    {
        Walk,           // pursue the player for a duration
        Charge,         // telegraphed straight dash
        FanVolley,      // telegraphed cone of projectiles
        FlaskBarrage,   // thrown explosive flasks that burst into fragments
        BulletHell,     // optional rotating spiral (not in default loadouts)
    }

    [Serializable]
    public sealed class BossAttack
    {
        public BossAttackType type;
        public float weight = 1f;
        [Tooltip("Seconds before this attack may be chosen again.")]
        public float cooldown = 4f;
        [Tooltip("Preferred distance to the player; outside it the weight is reduced.")]
        public float minRange;
        public float maxRange = 99f;
        public float windup = 0.8f;
        public float recovery = 0.6f;
        [Tooltip("Walk duration / bullet-hell duration.")]
        public float duration = 2.5f;

        [Header("Charge")]
        public float chargeSpeed = 12f;
        public float chargeDistance = 9f;
        public float chargeWidth = 1.4f;
        public float chargeDamage = 20f;
        [Tooltip("Fraction of the windup after which the direction is locked.")]
        [Range(0f, 1f)] public float lockDirectionAt = 0.7f;

        [Header("Volley")]
        public int projectileCount = 7;
        public float spreadDegrees = 60f;
        public int volleys = 1;
        public float volleyInterval = 0.3f;
        public ProjectileSpec projectile = new ProjectileSpec();

        [Header("Flask")]
        public int flaskCount = 3;
        public float flaskFlightTime = 1.1f;
        public float flaskRadius = 1.5f;
        public float flaskDamage = 15f;
        public int fragments = 6;
        public float flaskScatter = 2.5f;
        public ProjectileSpec fragment = new ProjectileSpec();

        [Header("Bullet hell")]
        public int arms = 4;
        public float rotationSpeed = 90f;
        public float fireInterval = 0.12f;
    }

    [CreateAssetMenu(menuName = "Ashen Oath/Boss")]
    public sealed class BossDefinition : ScriptableObject
    {
        public string id;
        public string nameKey;
        public string titleKey;
        public RigDefinition rig;
        public float visualScale = 1f;

        [Header("Body")]
        public float maxHealth = 250f;
        public float moveSpeed = 1.4f;
        public float bodyRadius = 0.85f;
        public float hurtRadius = 1.05f;
        public float aimHeight = 1.4f;
        [Range(0f, 1f)] public float knockbackResistance = 0.95f;
        public float contactDamage = 15f;
        public float contactCooldown = 1f;

        [Header("Behaviour")]
        public BossAttack[] attacks = Array.Empty<BossAttack>();
        [Tooltip("Pause between attacks.")]
        public float idleBetweenAttacks = 0.4f;

        [Header("Rewards")]
        public LootTable reward = new LootTable();
        public ChestDefinition rewardChest;
        public int rewardCoins;

        [Header("Presentation")]
        public AudioCue arrivalSound;
        public AudioCue attackSound;
        public AudioCue deathSound;
    }
}
