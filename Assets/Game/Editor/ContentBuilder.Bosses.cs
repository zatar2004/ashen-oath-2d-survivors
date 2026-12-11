using AshenOath.Data;
using UnityEditor;

namespace AshenOath.EditorTools
{
    public static partial class ContentBuilder
    {
        const string BossesRoot = DataRoot + "/Bosses";

        /// <summary>
        /// The two bosses. Numbers follow the reference (Docs/Reference/enemies_waves.md §4) converted to
        /// our scale: speeds with ReferenceSpeed, distances × 2.49. The reference charge accelerated
        /// in proportion to the distance to the player (defect A3); here it dashes at a fixed speed
        /// along the telegraphed lane, and the lane shows exactly the distance it will travel.
        /// </summary>
        static partial void BuildBosses()
        {
            var chest = AssetDatabase.LoadAssetAtPath<ChestDefinition>(DataRoot + "/Chests/ability_chest.asset");
            if (chest == null) Warn("Boss reward chest 'ability_chest' not found; bosses will drop no chest.");
            var boltSprite = Sprite("proj_boss_bolt", required: false);
            var flaskSprite = Sprite("proj_boss_flask", required: false);
            var fragmentSprite = Sprite("proj_fragment", required: false);

            // Miniboss (5:00) - reference Mini Boss: hp 250, movespeed 0.9, abilities [Charge, Walk],
            // melee 20. About 2.8 units tall.
            var castellan = GetOrCreate<BossDefinition>(BossesRoot + "/hollow_castellan.asset");
            castellan.id = "hollow_castellan";
            castellan.nameKey = "boss.hollow_castellan.name";
            castellan.titleKey = "boss.hollow_castellan.title";
            castellan.rig = Rig("boss_hollow_castellan");
            castellan.visualScale = 1f;
            castellan.maxHealth = 3000f;   // reference 250 died in ~2 s against mid-run builds (playtest 2026-11-02)
            castellan.moveSpeed = ReferenceSpeed(0.9f);
            castellan.bodyRadius = 0.7f;
            castellan.hurtRadius = 0.95f;
            castellan.aimHeight = 1.35f;
            castellan.knockbackResistance = 0.9f;
            castellan.contactDamage = 20f;
            castellan.contactCooldown = 1f;
            castellan.idleBetweenAttacks = 0.5f;
            castellan.attacks = new[]
            {
                BossWalk(weight: 1f, duration: 2.5f),
                // reference: 0.4 s tracking + 0.5 s locked, dash 5 × 0.7 = 3.5 units at a top speed of
                // 6 × 5 / drag 6.17 ≈ 4.9 reference units/s, 1 s recovery
                BossCharge(weight: 1f, cooldown: 2.5f, minRange: 3f, width: 1.6f,
                           speed: ReferenceDistance(4.9f), distance: ReferenceDistance(3.5f)),
            };
            BossReward(castellan, chest);
            Save(castellan);

            // Final boss (10:00) - reference Final Boss: hp 500, movespeed 1, abilities [Charge, Shotgun,
            // Grenade], melee 20. About 3.6 units tall.
            var regent = GetOrCreate<BossDefinition>(BossesRoot + "/eclipse_regent.asset");
            regent.id = "eclipse_regent";
            regent.nameKey = "boss.eclipse_regent.name";
            regent.titleKey = "boss.eclipse_regent.title";
            regent.rig = Rig("boss_eclipse_regent");
            regent.visualScale = 1f;
            regent.maxHealth = 12000f;    // reference 500 died in ~2 s at level 19-22 (playtest 2026-11-02)
            regent.moveSpeed = ReferenceSpeed(1f);
            regent.bodyRadius = 0.9f;
            regent.hurtRadius = 1.2f;
            regent.aimHeight = 1.75f;
            regent.knockbackResistance = 0.92f;
            regent.contactDamage = 20f;
            regent.contactCooldown = 1f;
            regent.idleBetweenAttacks = 0.35f;
            regent.attacks = new[]
            {
                BossCharge(weight: 1f, cooldown: 3.5f, minRange: 4f, width: 2f,
                           speed: ReferenceDistance(6f), distance: ReferenceDistance(3.5f)),
                // reference shotgun: 5 pellets over 45°, two volleys 1 s apart, damage 10, reach
                // 1.6-3.6 reference units (peak preference near 3.9 reference units)
                new BossAttack
                {
                    type = BossAttackType.FanVolley,
                    weight = 1.2f,
                    cooldown = 3f,
                    minRange = 3.5f,
                    maxRange = 12f,
                    windup = 0.7f,
                    recovery = 0.6f,
                    lockDirectionAt = 0.6f,
                    projectileCount = 5,
                    spreadDegrees = 45f,
                    volleys = 2,
                    volleyInterval = 0.8f,
                    projectile = new ProjectileSpec
                    {
                        sprite = boltSprite,
                        speed = 8f,
                        damage = 10f,
                        lifetime = 0.95f,
                        radius = 0.22f,
                        visualScale = 1.3f,
                        alignToVelocity = true,
                    },
                },
                // reference grenade: lobbed at the player, bursts into a ring of pellets (damage 10)
                new BossAttack
                {
                    type = BossAttackType.FlaskBarrage,
                    weight = 1f,
                    cooldown = 4.5f,
                    minRange = 4f,
                    maxRange = 99f,
                    windup = 0.55f,
                    recovery = 0.6f,
                    flaskCount = 3,
                    flaskFlightTime = 1.25f,
                    flaskRadius = 1.4f,
                    flaskDamage = 10f,
                    fragments = 8,
                    flaskScatter = 2.5f,
                    // FlaskBarrage uses the projectile spec as the flask's look (sprite, scale, spin)
                    projectile = new ProjectileSpec
                    {
                        sprite = flaskSprite,
                        visualScale = 1.2f,
                        spinDegreesPerSecond = 420f,
                        alignToVelocity = false,
                    },
                    fragment = new ProjectileSpec
                    {
                        sprite = fragmentSprite,
                        speed = 6.5f,
                        damage = 6f,
                        lifetime = 0.6f,
                        radius = 0.16f,
                        visualScale = 1.3f,
                        alignToVelocity = true,
                    },
                },
            };
            BossReward(regent, chest);
            Save(regent);
        }

        static BossAttack BossWalk(float weight, float duration) => new BossAttack
        {
            type = BossAttackType.Walk,
            weight = weight,
            cooldown = 0f,
            minRange = 0f,
            maxRange = 99f,
            windup = 0f,
            recovery = 0f,
            duration = duration,
        };

        static BossAttack BossCharge(float weight, float cooldown, float minRange, float width, float speed, float distance) => new BossAttack
        {
            type = BossAttackType.Charge,
            weight = weight,
            cooldown = cooldown,
            minRange = minRange,
            maxRange = 99f,
            windup = 0.9f,
            lockDirectionAt = 0.45f,   // tracks for 0.4 s of the 0.9 s windup, as the reference
            recovery = 1f,
            chargeSpeed = speed,
            chargeDistance = distance,
            chargeWidth = width,
            chargeDamage = 20f,
        };

        /// <summary>Reference boss loot: a 50-experience gem and 50 coins (always), plus the ability chest.</summary>
        static void BossReward(BossDefinition boss, ChestDefinition chest)
        {
            boss.reward = new LootTable { rolls = 1, entries = new[]
            {
                new LootEntry { type = LootType.ExperienceGem, value = 50, weight = 100f },
            } };
            boss.rewardCoins = 50;
            boss.rewardChest = chest;
        }
    }
}
