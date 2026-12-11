using UnityEngine;

namespace AshenOath.Data
{
    public enum ChestKind
    {
        /// <summary>Contains loot rolled from its table (coins, gems, consumables).</summary>
        Treasure,
        /// <summary>Offers an ability or upgrade when one is eligible; otherwise falls back to its loot table.</summary>
        Ability,
    }

    [CreateAssetMenu(menuName = "Ashen Oath/Chest")]
    public sealed class ChestDefinition : ScriptableObject
    {
        public string id;
        public string nameKey;
        public ChestKind kind;
        public Sprite closedSprite;
        public Sprite openSprite;
        public LootTable loot = new LootTable();
        [Tooltip("Ability chests: how many ability choices are presented.")]
        public int abilityChoices = 3;
        public float interactRadius = 0.9f;
        public AudioCue openSound;
    }
}
