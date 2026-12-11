using UnityEngine;

namespace AshenOath.Data
{
    public enum ConsumableEffect
    {
        HealInstant,     // amount HP immediately
        HealOverTime,    // amount HP spread over duration seconds
        Magnet,          // attract every eligible gem and coin
        Bomb,            // amount damage to every enemy currently visible
    }

    [CreateAssetMenu(menuName = "Ashen Oath/Consumable")]
    public sealed class ConsumableDefinition : ScriptableObject
    {
        public string id;
        public string nameKey;
        public string descriptionKey;
        public Sprite icon;
        [Tooltip("0..3 - the inventory slot this item always occupies.")]
        public int slot;
        public int stackCapacity = 2;
        public ConsumableEffect effect;
        public float amount;
        public float duration;
        public AudioCue useSound;
    }
}
