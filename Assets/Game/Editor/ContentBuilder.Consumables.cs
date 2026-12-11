using AshenOath.Data;

namespace AshenOath.EditorTools
{
    public static partial class ContentBuilder
    {
        const string ConsumablesFolder = DataRoot + "/Consumables";

        /// <summary>
        /// The four consumables, one per inventory slot (keys 1-4 / Z X C V; gamepad A B X Y):
        /// 0 Healing Draught, 1 Crimson Elixir, 2 Lodestone Charm, 3 Alchemist's Bomb.
        /// Every item stacks up to 5.
        /// </summary>
        static partial void BuildConsumables()
        {
            BuildConsumable("healing_draught", slot: 0, capacity: 5, ConsumableEffect.HealInstant, amount: 30f, duration: 0f);
            BuildConsumable("crimson_elixir", slot: 1, capacity: 5, ConsumableEffect.HealOverTime, amount: 50f, duration: 30f);
            // The charm's duration is a short linger: gems and coins dropped right after use are attracted too.
            BuildConsumable("lodestone_charm", slot: 2, capacity: 5, ConsumableEffect.Magnet, amount: 0f, duration: 0.5f);
            BuildConsumable("alchemists_bomb", slot: 3, capacity: 5, ConsumableEffect.Bomb, amount: 40f, duration: 0f);
        }

        static void BuildConsumable(string id, int slot, int capacity, ConsumableEffect effect, float amount, float duration)
        {
            var c = GetOrCreate<ConsumableDefinition>($"{ConsumablesFolder}/{id}.asset");
            c.id = id;
            c.nameKey = $"item.{id}.name";
            c.descriptionKey = $"item.{id}.desc";
            c.icon = Sprite("item_" + id, required: false);
            c.slot = slot;
            c.stackCapacity = capacity;
            c.effect = effect;
            c.amount = amount;
            c.duration = duration;
            Save(c);
        }
    }
}
