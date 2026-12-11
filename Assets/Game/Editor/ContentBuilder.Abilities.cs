using AshenOath.Abilities.Weapons;
using AshenOath.Data;

namespace AshenOath.EditorTools
{
    public static partial class ContentBuilder
    {
        const string AbilitiesRoot = DataRoot + "/Abilities";

        // Implemented in ContentBuilder.Weapons1.cs, ContentBuilder.Weapons2.cs, ContentBuilder.Passives.cs.
        static partial void BuildWeapons1();
        static partial void BuildWeapons2();
        static partial void BuildPassives();

        static partial void BuildAbilities()
        {
            BuildOathsteelThrust();
            BuildWeapons1();
            BuildWeapons2();
            BuildPassives();
        }

        // 01 Oathsteel Thrust - reference "Fixed Direction Stab": damage 30, knockback 1, period
        // 1 s + 0.25 s stab = 1.25 s, max level 1, not in the stage pool. Reach scaled to our world
        // (the reference view is 10 units wide, ours is ~25).
        static void BuildOathsteelThrust()
        {
            var d = GetOrCreate<ThrustWeaponDefinition>(AbilitiesRoot + "/oathsteel_thrust.asset");
            d.id = "oathsteel_thrust";
            d.nameKey = "ability.oathsteel_thrust.name";
            d.descriptionKey = "ability.oathsteel_thrust.desc";
            d.icon = Sprite("icon_ability_oathsteel_thrust");
            d.kind = AbilityKind.Weapon;
            d.rarity = Rarity.Common;
            d.maxLevel = 1;
            d.inStagePool = false;
            d.damage = new LeveledFloat(30f);
            d.cooldown = new LeveledFloat(1.25f);
            d.length = new LeveledFloat(3.2f);
            d.width = new LeveledFloat(0.8f);
            d.knockback = new LeveledFloat(7f);
            d.thrusts = new LeveledInt(1);
            d.heightOffset = 0.55f;
            d.effectSprite = Sprite("vfx_thrust");
            d.effectNativeLength = (320f - 16f) / 128f;
            Save(d);
        }
    }
}
