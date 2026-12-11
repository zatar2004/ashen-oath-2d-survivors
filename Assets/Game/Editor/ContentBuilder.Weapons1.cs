using AshenOath.Abilities.Weapons;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.EditorTools
{
    /// <summary>
    /// First weapon set: Serrated Dagger, Iron War Mace, Throwing Knives, Repeating Crossbow, Runic
    /// Siege Arbalest and Warding Grimoire. Numbers come from Docs/Reference/abilities.md (Dagger, Bat,
    /// Shuriken, AK-47, Bazooka, Book), converted to our world: distances and speeds × 2.49
    /// (<see cref="ReferenceDistance"/>), knockback × 7. Per-level arrays are written in full so the
    /// upgrade cards (DescribeLevel) show exactly what each level changes. Deviations from the reference
    /// are explained on each definition class.
    /// </summary>
    public static partial class ContentBuilder
    {
        /// <summary>Reference knockback k feels like our 7·k (our knockback is a velocity with exponential decay).</summary>
        const float Weapons1KnockbackScale = 7f;

        static float Weapons1Knockback(float k) => k * Weapons1KnockbackScale;

        static partial void BuildWeapons1()
        {
            BuildSerratedDagger();
            BuildIronWarMace();
            BuildThrowingKnives();
            BuildRepeatingCrossbow();
            BuildRunicSiegeArbalest();
            BuildWardingGrimoire();
        }

        static T Weapon1Asset<T>(string id, bool inStagePool = true) where T : AbilityDefinition
        {
            var d = GetOrCreate<T>(AbilitiesRoot + "/" + id + ".asset");
            d.id = id;
            d.nameKey = "ability." + id + ".name";
            d.descriptionKey = "ability." + id + ".desc";
            d.icon = Sprite("icon_ability_" + id, required: false);
            d.kind = AbilityKind.Weapon;
            d.rarity = Rarity.Common;
            d.weightOverride = 0f;
            d.maxLevel = 5;
            d.inStagePool = inStagePool;
            return d;
        }

        // Reference Dagger: damage 10, knockback 0.3, period 0.5 + 0.25 s; reach 0.3 → 1.425 u (× 2.49);
        // bleed 5 × 2^n per tick, rate 1.5 × 1.25^n, duration 3 × 1.2^n → ticks 4/7/10/15/23.
        static void BuildSerratedDagger()
        {
            var d = Weapon1Asset<SerratedDaggerDefinition>("serrated_dagger");
            d.damage = new LeveledFloat(10f);
            d.cooldown = new LeveledFloat(0.75f);
            d.reach = new LeveledFloat(ReferenceDistance(1.425f));
            d.width = new LeveledFloat(ReferenceDistance(0.25f));
            d.knockback = new LeveledFloat(Weapons1Knockback(0.3f));
            d.startOffset = ReferenceDistance(0.3f);
            d.targetRange = 6f;
            d.bleedDamage = new LeveledFloat(5f, 10f, 20f, 40f, 80f);
            d.bleedInterval = new LeveledFloat(1f / 1.5f, 1f / 1.875f, 1f / 2.34375f, 1f / 2.9296875f, 1f / 3.662109375f);
            d.bleedTicks = new LeveledInt(4, 7, 10, 15, 23);
            d.bleedUsesDamageMultiplier = true;
            d.effectSprite = Sprite("wpn_dagger_slash", required: false);
            d.effectTint = Color.white;
            d.heightOffset = 0.55f;
            d.attackAnimation = 0.3f;
            Save(d);
        }

        // Reference Bat: damage 10, knockback 2 × 1.1^n, cooldown 1.5 + 0.6 s swing, 120° sweep, reach
        // 0.25 + 1.167 u. Knockback rescaled under the global cap and a damage curve added (see class notes).
        static void BuildIronWarMace()
        {
            var d = Weapon1Asset<IronWarMaceDefinition>("iron_war_mace");
            d.damage = new LeveledFloat(10f, 12f, 14f, 17f, 20f);
            d.cooldown = new LeveledFloat(1.5f);
            d.swingTime = new LeveledFloat(0.6f, 0.6f, 0.55f, 0.55f, 0.5f);
            d.reach = new LeveledFloat(ReferenceDistance(1.417f), ReferenceDistance(1.417f), 3.7f, 3.7f, 3.9f);
            d.knockback = new LeveledFloat(10f, 11f, 12f, 13f, 14f);
            d.arcDegrees = 120f;
            d.innerRadius = 0.3f;
            d.targetRangeFactor = 1.3f;
            d.effectSprite = Sprite("vfx_slash_arc", required: false);   // null → ArtCatalog.slashArc at runtime
            d.effectTint = new Color(0.78f, 0.84f, 0.92f, 1f);
            d.heightOffset = 0.55f;
            Save(d);
        }

        // Reference Shuriken (GunAbility): damage 5 × 2^n, count 2 → 6, 4 per second, cooldown 0.5,
        // speed 3.5, range 10, radius 0.2, knockback 0.25.
        static void BuildThrowingKnives()
        {
            var d = Weapon1Asset<ThrowingKnivesDefinition>("throwing_knives");
            d.damage = new LeveledFloat(5f, 10f, 20f, 40f, 80f);
            d.cooldown = new LeveledFloat(0.5f);
            d.count = new LeveledInt(2, 3, 4, 5, 6);
            d.throwInterval = new LeveledFloat(0.25f);
            d.speed = new LeveledFloat(ReferenceDistance(3.5f));
            d.knockback = new LeveledFloat(Weapons1Knockback(0.25f));
            d.pierce = new LeveledInt(0);
            d.maxDistance = ReferenceDistance(10f);
            d.hitRadius = 0.3f;
            d.targetRange = 12f;
            d.projectileSprite = Sprite("wpn_throwing_knife", required: false);
            d.visualScale = 1.5f;
            d.throwHeight = 0.6f;
            Save(d);
        }

        // Reference AK-47: damage 5/10/12.5/25/50, cooldown 2 × 0.9^n, speed 5, range 10, knockback 0.15,
        // orbit radius 0.7, 1 rad/s. Magazine and fire rate reworked for a crossbow (see class notes).
        static void BuildRepeatingCrossbow()
        {
            var d = Weapon1Asset<RepeatingCrossbowDefinition>("repeating_crossbow");
            d.damage = new LeveledFloat(5f, 10f, 12.5f, 25f, 50f);
            d.cooldown = new LeveledFloat(2f, 1.8f, 1.62f, 1.458f, 1.3122f);
            d.magazine = new LeveledInt(16, 20, 24, 28, 32);
            d.fireRate = new LeveledFloat(6f, 6.5f, 7f, 8f, 9f);
            d.speed = new LeveledFloat(ReferenceDistance(5f));
            d.knockback = new LeveledFloat(Weapons1Knockback(0.15f));
            d.boltsPerExtraProjectile = 3;
            d.maxDistance = ReferenceDistance(10f);
            d.hitRadius = 0.15f;
            d.targetRange = 11f;
            d.fireConeDegrees = 25f;
            d.orbitRadius = ReferenceDistance(0.7f);
            d.orbitSpeed = 1f;
            d.turnSpeed = 540f;
            d.hoverHeight = 0.95f;
            d.bobAmplitude = 0.08f;
            d.turretSprite = Sprite("wpn_crossbow_turret", required: false);
            d.boltSprite = Sprite("wpn_crossbow_bolt", required: false);
            d.turretWidth = 0.95f;
            d.muzzleFraction = 0.55f;
            d.boltScale = 1.3f;
            Save(d);
        }

        // Reference Bazooka: damage 20 × 2^n, cooldown 3 × 0.9^n, rockets 1 → 5, explosion radius
        // 0.5 × 1.2^n, knockback 2, launch 0.5 accelerating 5/s², range 5, target radius 5. Fire rate
        // fixed to rise +25 % per level (the reference's -25 % made upgrades slower). Not in the stage pool.
        static void BuildRunicSiegeArbalest()
        {
            var d = Weapon1Asset<RunicSiegeArbalestDefinition>("runic_siege_arbalest", inStagePool: false);
            d.damage = new LeveledFloat(20f, 40f, 80f, 160f, 320f);
            d.cooldown = new LeveledFloat(3f, 2.7f, 2.43f, 2.187f, 1.9683f);
            d.bolts = new LeveledInt(1, 2, 3, 4, 5);
            d.fireRate = new LeveledFloat(1f, 1.25f, 1.5625f, 1.953125f, 2.44140625f);
            d.explosionRadius = new LeveledFloat(ReferenceDistance(0.5f), ReferenceDistance(0.6f), ReferenceDistance(0.72f),
                                                 ReferenceDistance(0.864f), ReferenceDistance(1.0368f));
            d.knockback = new LeveledFloat(Weapons1Knockback(2f));
            d.launchSpeed = ReferenceDistance(0.5f);
            d.acceleration = ReferenceDistance(5f);
            d.maxDistance = ReferenceDistance(5f);
            d.targetRange = ReferenceDistance(5f);
            d.explosionDuration = 0.5f;
            d.hitRadius = 0.18f;
            d.projectileSprite = Sprite("wpn_arbalest_bolt", required: false);
            d.explosionSprite = null;   // ArtCatalog.explosionRing at runtime
            d.explosionTint = new Color(1f, 0.78f, 0.5f, 1f);
            d.visualScale = 1.2f;
            d.launchHeight = 0.65f;
            Save(d);
        }

        // Reference Book: orbiters 1 → 5, damage 10/15/19.95/24.94/49.88, knockback 1 × 1.1^n, orbit
        // speed 2 × 1.1^n rad/s, effective orbit 1.0 u (radius upgrade 1.35 × 1.1^n was never read).
        static void BuildWardingGrimoire()
        {
            var d = Weapon1Asset<WardingGrimoireDefinition>("warding_grimoire");
            d.damage = new LeveledFloat(10f, 15f, 20f, 25f, 50f);
            d.count = new LeveledInt(1, 2, 3, 4, 5);
            d.orbitRadius = new LeveledFloat(2.5f, 2.75f, 3f, 3.3f, 3.6f);
            d.orbitSpeed = new LeveledFloat(2f, 2.2f, 2.42f, 2.662f, 2.9282f);
            d.knockback = new LeveledFloat(Weapons1Knockback(1f), Weapons1Knockback(1.1f), Weapons1Knockback(1.21f),
                                           Weapons1Knockback(1.331f), Weapons1Knockback(1.4641f));
            d.rehitInterval = new LeveledFloat(0.6f);
            d.hitRadius = ReferenceDistance(0.221f);
            d.bookSprite = Sprite("wpn_grimoire_book", required: false);
            d.bookWidth = 0.7f;
            d.spinDegreesPerSecond = 400f;
            d.hoverHeight = 0.45f;
            Save(d);
        }
    }
}
