using AshenOath.Abilities.Weapons.Set2;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.EditorTools
{
    /// <summary>
    /// Weapons set 2: thrown flasks, returning blades and the two recovery abilities. Numbers follow
    /// Docs/Reference/abilities.md (sections 3.4-3.6, 3.11-3.14); distances and speeds are converted
    /// with ReferenceDistance (x2.49) and reference knockback with W2Knockback (x7, the same factor
    /// Oathsteel Thrust uses: reference knockback 1 = 7 here). Float upgrades that compounded in
    /// the reference are written out as their per-level totals.
    /// </summary>
    public static partial class ContentBuilder
    {
        /// <summary>Reference knockback -> our knockback (Oathsteel Thrust: 1 -> 7).</summary>
        static float W2Knockback(float referenceKnockback) => referenceKnockback * 7f;

        static partial void BuildWeapons2()
        {
            BuildAlchemicalShatterflask();
            BuildGreekFireFlask();
            BuildReturningHatchet();
            BuildCrescentFalchion();
            BuildSunforgedBlade();
            BuildBlessingOfRenewal();
            BuildSanguineSeal();
        }

        static void W2Common(AbilityDefinition d, string id, AbilityKind kind, bool inStagePool)
        {
            d.id = id;
            d.nameKey = $"ability.{id}.name";
            d.descriptionKey = $"ability.{id}.desc";
            d.icon = Sprite($"icon_ability_{id}", required: false);
            d.kind = kind;
            d.rarity = Rarity.Common;
            d.weightOverride = 0f;
            d.maxLevel = 5;
            d.inStagePool = inStagePool;
        }

        // Reference Grenade: 10 dmg per fragment x1.5 per level, 1..5 grenades, 6..10 fragments,
        // cooldown 3 + 0.25 s per grenade, knockback 0.5, thrown within radius 3, fragments 4 u/s
        // that stop after ~1.6 u. The reference bounce (~2.3 s) becomes a single exact 1.1 s arc.
        static void BuildAlchemicalShatterflask()
        {
            var d = GetOrCreate<ShatterflaskDefinition>(AbilitiesRoot + "/alchemical_shatterflask.asset");
            W2Common(d, "alchemical_shatterflask", AbilityKind.Weapon, true);
            d.damage = new LeveledFloat(10f, 15f, 22.5f, 33.75f, 50.625f);
            d.flasks = new LeveledInt(1, 2, 3, 4, 5);
            d.fragments = new LeveledInt(6, 7, 8, 9, 10);
            d.cooldown = new LeveledFloat(3f);
            d.knockback = new LeveledFloat(W2Knockback(0.5f));
            d.throwInterval = 0.25f;
            d.throwRadius = ReferenceDistance(3f);
            d.maxThrowDistance = ReferenceDistance(5f);
            d.targetScatter = 0.6f;
            d.flightTime = 1.1f;
            d.arcHeight = 1.8f;
            d.releaseHeight = 0.7f;
            d.flaskWidth = 0.5f;
            d.flaskSpinDegreesPerSecond = 540f;
            d.flaskSprite = Sprite("wpn_shatterflask");
            // 4 u/s decelerating to rest over 0.8 s = 1.6 u: same distance and duration at constant speed
            d.fragmentRange = ReferenceDistance(1.6f);
            d.fragmentSpeed = ReferenceDistance(1.6f) / 0.8f;
            d.fragmentRadius = ReferenceDistance(0.075f);
            d.fragmentWidth = 0.38f;
            d.fragmentHeight = 0.35f;
            d.fragmentSprite = Sprite("wpn_flask_shard");
            Save(d);
        }

        // Reference Molotov: 3 dmg/tick x2 per level, 1..5 bottles, duration 3 x1.2, radius 0.5
        // x(1.2,1.2,1.15,1.15), tick rate 3/s x1.1, cooldown 2 + 0.25 s per bottle, targets within
        // radius 2, throw capped at 3, ~0.9 s flight, first tick at full size.
        static void BuildGreekFireFlask()
        {
            var d = GetOrCreate<GreekFireFlaskDefinition>(AbilitiesRoot + "/greek_fire_flask.asset");
            W2Common(d, "greek_fire_flask", AbilityKind.Weapon, true);
            d.damagePerTick = new LeveledFloat(3f, 6f, 12f, 24f, 48f);
            d.flasks = new LeveledInt(1, 2, 3, 4, 5);
            d.radius = new LeveledFloat(ReferenceDistance(0.5f), ReferenceDistance(0.6f), ReferenceDistance(0.72f),
                                        ReferenceDistance(0.828f), ReferenceDistance(0.9522f));
            d.duration = new LeveledFloat(3f, 3.6f, 4.32f, 5.184f, 6.2208f);
            d.tickInterval = new LeveledFloat(1f / 3f, 1f / 3.3f, 1f / 3.63f, 1f / 3.993f, 1f / 4.3923f);
            d.cooldown = new LeveledFloat(2f);
            d.throwInterval = 0.25f;
            d.throwRadius = ReferenceDistance(2f);
            d.maxThrowDistance = ReferenceDistance(3f);
            d.targetScatter = 0.3f;
            d.flightTime = 0.9f;
            d.arcHeight = 1.4f;
            d.releaseHeight = 0.7f;
            d.flaskWidth = 0.45f;
            d.flaskSpinDegreesPerSecond = 600f;
            d.flaskSprite = Sprite("wpn_greek_fire_flask");
            d.fireSprite = Sprite("hazard_greek_fire");
            d.growTime = 0f;
            d.fireSpinDegreesPerSecond = 25f;
            Save(d);
        }

        // Reference Boomerang Ability (not in the stage pool there either): throw radius 2.5,
        // throw time 1 (2 s round trip), damage 10 x2 per level, cooldown 2, 1 blade, 2 throws/s,
        // re-hit 0.2 s, hit radius ~0.146, no knockback.
        static void BuildReturningHatchet()
        {
            var d = GetOrCreate<ReturningBladeWeaponDefinition>(AbilitiesRoot + "/returning_hatchet.asset");
            W2Common(d, "returning_hatchet", AbilityKind.Weapon, false);
            d.damage = new LeveledFloat(10f, 20f, 40f, 80f, 160f);
            d.cooldown = new LeveledFloat(2f);
            d.range = new LeveledFloat(ReferenceDistance(2.5f));
            d.flightTime = new LeveledFloat(2f);
            d.blades = new LeveledInt(1);
            d.knockback = new LeveledFloat(0f);
            d.fanned = false;
            d.throwInterval = 0.5f;
            d.rehitInterval = 0.2f;
            d.hitRadius = ReferenceDistance(0.146f);
            d.visualWidth = 0.75f;
            d.spinDegreesPerSecond = 720f;
            d.height = 0.55f;
            d.bladeSprite = Sprite("wpn_hatchet");
            d.tint = new Color(0f, 0f, 0f, 0f);
            d.glowTrail = false;
            Save(d);
        }

        // Reference Machete, reworked into a distinct weapon: longer range (3 -> 3.4 at L4), a fan of
        // blades that grows with level (2, 2, 3, 3, 4), stronger per-blade damage than the
        // machete's 2..13.5 because the machete never gained blades, knockback 1, re-hit 0.15 s,
        // cooldown 1.75 + one 1/3 s volley.
        static void BuildCrescentFalchion()
        {
            var d = GetOrCreate<ReturningBladeWeaponDefinition>(AbilitiesRoot + "/crescent_falchion.asset");
            W2Common(d, "crescent_falchion", AbilityKind.Weapon, true);
            d.damage = new LeveledFloat(4f, 6f, 8f, 11f, 16f);
            d.cooldown = new LeveledFloat(1.75f);
            d.range = new LeveledFloat(ReferenceDistance(3f), ReferenceDistance(3f), ReferenceDistance(3f),
                                       ReferenceDistance(3.4f), ReferenceDistance(3.4f));
            d.flightTime = new LeveledFloat(2f, 2f, 2f, 2.1f, 2.1f);
            d.blades = new LeveledInt(2, 2, 3, 3, 4);
            d.knockback = new LeveledFloat(W2Knockback(1f));
            d.fanned = true;
            d.fanSpreadDegrees = 40f;
            d.throwInterval = 1f / 3f;
            d.rehitInterval = 0.15f;
            d.hitRadius = 0.55f;
            d.visualWidth = 1f;
            d.spinDegreesPerSecond = 600f;
            d.height = 0.55f;
            d.bladeSprite = Sprite("wpn_falchion");
            d.tint = new Color(0f, 0f, 0f, 0f);
            d.glowTrail = false;
            Save(d);
        }

        // Reference Lightsword, reworked: faster (1.2 s round trip vs 1.5), shorter range (2 vs 2.5),
        // higher damage (12 .. 60 vs 5 .. 33.75), knockback 0.2, re-hit 0.15 s, cooldown 2.5 + 0.5 s
        // per blade, additive glow trail.
        static void BuildSunforgedBlade()
        {
            var d = GetOrCreate<ReturningBladeWeaponDefinition>(AbilitiesRoot + "/sunforged_blade.asset");
            W2Common(d, "sunforged_blade", AbilityKind.Weapon, true);
            d.damage = new LeveledFloat(12f, 18f, 27f, 40f, 60f);
            d.cooldown = new LeveledFloat(2.5f, 2.5f, 2.25f, 2.25f, 2f);
            d.range = new LeveledFloat(ReferenceDistance(2f));
            d.flightTime = new LeveledFloat(1.2f);
            d.blades = new LeveledInt(1);
            d.knockback = new LeveledFloat(W2Knockback(0.2f));
            d.fanned = false;
            d.throwInterval = 0.5f;
            d.rehitInterval = 0.15f;
            d.hitRadius = 0.5f;
            d.visualWidth = 0.95f;
            d.spinDegreesPerSecond = 900f;
            d.height = 0.6f;
            d.bladeSprite = Sprite("wpn_sunblade");
            d.tint = new Color(0f, 0f, 0f, 0f);
            d.glowTrail = true;
            d.trailSprite = null;   // shared additive glow from the art catalog
            d.trailColor = new Color(1f, 0.78f, 0.35f, 0.75f);
            d.trailInterval = 0.035f;
            d.trailLife = 0.22f;
            d.trailWidth = 0.75f;
            Save(d);
        }

        // Reference Recovery: 1..5 HP every 10 s, first heal 10 s after the pick, not affected by
        // the global cooldown.
        static void BuildBlessingOfRenewal()
        {
            var d = GetOrCreate<RenewalBlessingDefinition>(AbilitiesRoot + "/blessing_of_renewal.asset");
            W2Common(d, "blessing_of_renewal", AbilityKind.Recovery, true);
            d.heal = new LeveledFloat(1f, 2f, 3f, 4f, 5f);
            d.interval = new LeveledFloat(10f);
            d.healSprite = Sprite("vfx_heal");
            d.healVisualWidth = 1.4f;
            d.healTint = new Color(0f, 0f, 0f, 0f);
            Save(d);
        }

        // Reference Lifesteal: heal 1..5, chance 2.5 / 2.5 / 5 / 5 / 10 % per valid hit.
        static void BuildSanguineSeal()
        {
            var d = GetOrCreate<SanguineSealDefinition>(AbilitiesRoot + "/sanguine_seal.asset");
            W2Common(d, "sanguine_seal", AbilityKind.Recovery, true);
            d.heal = new LeveledFloat(1f, 2f, 3f, 4f, 5f);
            d.chance = new LeveledFloat(0.025f, 0.025f, 0.05f, 0.05f, 0.1f);
            d.visualThrottle = 0.25f;
            d.healSprite = Sprite("vfx_heal", required: false);
            d.healVisualWidth = 1.1f;
            d.healTint = new Color(1f, 0.45f, 0.45f, 0.9f);
            Save(d);
        }
    }
}
