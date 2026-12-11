using System;
using UnityEngine;

namespace AshenOath.Data
{
    public enum EnemyFamily
    {
        Melee,      // pursue and hit on contact
        Ranged,     // approach to range, then fire bolts
        Throwing,   // lob an area-control vessel at the player's position
        Returning,  // keep an effective range and throw a returning blade; still hurts on contact
    }

    [CreateAssetMenu(menuName = "Ashen Oath/Enemy")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        public string id;
        public string nameKey;
        public EnemyFamily family;
        public RigDefinition rig;
        public float visualScale = 1f;

        [Header("Body")]
        public float maxHealth = 10f;
        public float moveSpeed = 1.6f;
        [Tooltip("Separation / feet radius.")]
        public float bodyRadius = 0.3f;
        [Tooltip("Radius that receives player attacks.")]
        public float hurtRadius = 0.42f;
        [Tooltip("Height above the feet that projectiles aim at.")]
        public float aimHeight = 0.6f;
        [Range(0f, 1f)] public float knockbackResistance;

        [Header("Contact")]
        public float contactDamage = 5f;
        public float contactCooldown = 1f;
        public float contactRange = 0.2f;

        [Header("Family")]
        public RangedParams ranged = new RangedParams();
        public ThrowingParams throwing = new ThrowingParams();
        public ReturningParams returning = new ReturningParams();

        [Header("Rewards")]
        public LootTable loot = new LootTable();

        [Header("Presentation")]
        public float strideScale = 1f;
        public AudioCue attackSound;
        public AudioCue deathSound;
    }

    [Serializable]
    public sealed class RangedParams
    {
        [Tooltip("Starts the attack when the player is closer than this.")]
        public float attackRange = 6f;
        [Tooltip("Stops approaching when closer than this.")]
        public float holdDistance = 4.5f;
        public float attackCooldown = 2.2f;
        public float windup = 0.45f;
        public ProjectileSpec projectile = new ProjectileSpec();
    }

    [Serializable]
    public sealed class ThrowingParams
    {
        public float throwRange = 6.5f;
        public float holdDistance = 5f;
        public float attackCooldown = 3.5f;
        public float windup = 0.55f;
        [Tooltip("Seconds the vessel is in the air; the landing marker is shown for this long.")]
        public float flightTime = 1.1f;
        public float arcHeight = 1.6f;
        public Sprite vesselSprite;
        public HazardSpec hazard = new HazardSpec();
    }

    [Serializable]
    public sealed class ReturningParams
    {
        public float preferredRange = 4.5f;
        public float attackCooldown = 3f;
        public float windup = 0.4f;
        [Tooltip("How far the blade travels before turning back.")]
        public float outwardDistance = 5f;
        [Tooltip("Total seconds for the outward and return flight.")]
        public float flightTime = 1.4f;
        public float damage = 8f;
        public float radius = 0.35f;
        public float spinDegreesPerSecond = 720f;
        public Sprite sprite;
    }
}
