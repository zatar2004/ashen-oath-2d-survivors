using UnityEngine;

namespace AshenOath.Data
{
    [CreateAssetMenu(menuName = "Ashen Oath/Hero")]
    public sealed class HeroDefinition : ScriptableObject
    {
        [Tooltip("Stable save id. Never change it after release.")]
        public string id;
        public string nameKey;
        public string titleKey;
        public string classKey;
        public string descriptionKey;
        public Sprite portrait;
        public RigDefinition rig;
        public Color accentColor = Color.white;

        [Header("Stats")]
        public float maxHealth = 100f;
        public float armor;
        [Tooltip("Multiplier on CombatSettings.playerBaseMoveSpeed.")]
        public float moveSpeedMultiplier = 1f;
        public float luck = 1f;

        [Header("Loadout")]
        public AbilityDefinition[] startingAbilities;

        [Header("Ownership")]
        public bool ownedByDefault = true;
        public int unlockPrice;

        [Header("Animation")]
        [Tooltip("Visual scale applied to the rig.")]
        public float visualScale = 1f;
        public float strideScale = 1f;
    }
}
