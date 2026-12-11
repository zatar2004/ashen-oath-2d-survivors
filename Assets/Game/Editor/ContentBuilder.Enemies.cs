using System.Collections.Generic;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.EditorTools
{
    public static partial class ContentBuilder
    {
        const string EnemiesRoot = DataRoot + "/Enemies";

        /// <summary>Our view is 2.49× wider than the reference's 10-unit view: reference distances scale by this.</summary>
        public const float ReferenceDistanceScale = 2.49f;

        /// <summary>
        /// Reference speeds are converted with top speed = movespeed² (the reference drag model)
        /// times 2.49 (our view is 2.49× wider than the reference's 10-unit view).
        /// </summary>
        public static float ReferenceSpeed(float movespeed) => movespeed * movespeed * 2.49f;

        /// <summary>Converts a reference distance (or a reference linear speed) to our units.</summary>
        public static float ReferenceDistance(float referenceUnits) => referenceUnits * ReferenceDistanceScale;

        static partial void BuildEnemies()
        {
            // 1. Gravebound Footman - reference T1 melee: hp 10, atk 2, atkspeed 2 (0.5 s), movespeed 0.7.
            var footman = GetOrCreate<EnemyDefinition>(EnemiesRoot + "/gravebound_footman.asset");
            footman.id = "gravebound_footman";
            footman.nameKey = "enemy.gravebound_footman.name";
            footman.family = EnemyFamily.Melee;
            footman.rig = Rig("enemy_gravebound_footman");
            footman.maxHealth = 10f;
            footman.moveSpeed = ReferenceSpeed(0.7f);
            footman.bodyRadius = 0.28f;
            footman.hurtRadius = 0.4f;
            footman.aimHeight = 0.55f;
            footman.knockbackResistance = 0f;
            footman.contactDamage = 2f;
            footman.contactCooldown = 0.5f;
            footman.contactRange = 0.12f;
            footman.loot = new LootTable { rolls = 1, entries = new[]
            {
                new LootEntry { type = LootType.ExperienceGem, value = 1, weight = 90f },
                new LootEntry { type = LootType.ExperienceGem, value = 2, weight = 8f },
                new LootEntry { type = LootType.Coin, value = 1, weight = 2f },
            } };
            Save(footman);

            // 2. Corrupted Guard - reference T2 melee: hp 30, atk 5, atkspeed 2 (0.5 s), movespeed 0.65.
            //    Loot: gem 2 at 0.3; coins 1 / 2 / 5 at 0.15 / 0.03 / 0.01.
            var guard = EnemyAsset("corrupted_guard", EnemyFamily.Melee);
            guard.maxHealth = 30f;
            guard.moveSpeed = ReferenceSpeed(0.65f);
            EnemyBody(guard, body: 0.3f, hurt: 0.42f, aim: 0.58f, knockbackResistance: 0.15f);
            EnemyContact(guard, damage: 5f, cooldown: 0.5f, range: 0.12f);
            guard.loot = ReferenceLoot(RefGem(2, 0.3f), RefCoin(1, 0.15f), RefCoin(2, 0.03f), RefCoin(5, 0.01f));
            Save(guard);

            // 3. Fallen Iron Knight - reference T3 melee: hp 50, atk 10, atkspeed 2 (0.5 s), movespeed 0.6.
            //    Heavier armour: more knockback resistance. Loot: gem 10 at 0.1; coins as T2.
            var knight = EnemyAsset("fallen_iron_knight", EnemyFamily.Melee);
            knight.maxHealth = 50f;
            knight.moveSpeed = ReferenceSpeed(0.6f);
            EnemyBody(knight, body: 0.34f, hurt: 0.48f, aim: 0.62f, knockbackResistance: 0.5f);
            EnemyContact(knight, damage: 10f, cooldown: 0.5f, range: 0.14f);
            knight.loot = ReferenceLoot(RefGem(10, 0.1f), RefCoin(1, 0.15f), RefCoin(2, 0.03f), RefCoin(5, 0.01f));
            Save(knight);

            // 4. Blackwood Crossbowman - reference ranged shooter: hp 25, bullet damage 4, atkspeed 0.5
            //    (one shot per 2 s), movespeed 0.9, range 2, projectile speed 3, max distance 10, no contact
            //    damage. Loot: gem 2 at 0.9; coins 1 / 2 / 5 at 0.4 / 0.09 / 0.01.
            var xbow = EnemyAsset("blackwood_crossbowman", EnemyFamily.Ranged);
            xbow.maxHealth = 25f;
            xbow.moveSpeed = ReferenceSpeed(0.9f);
            EnemyBody(xbow, body: 0.28f, hurt: 0.4f, aim: 0.56f, knockbackResistance: 0f);
            EnemyContact(xbow, damage: 0f, cooldown: 1f, range: 0.12f);
            xbow.ranged = new RangedParams
            {
                attackRange = ReferenceDistance(2f),
                holdDistance = ReferenceDistance(2f) - 0.8f,
                attackCooldown = 2f,
                windup = 0.45f,
                projectile = new ProjectileSpec
                {
                    sprite = Sprite("proj_enemy_bolt", required: false),
                    speed = ReferenceDistance(3f),
                    damage = 4f,
                    lifetime = 10f / 3f,            // reference max distance 10 at speed 3
                    radius = 0.14f,
                    pierce = 0,
                    spinDegreesPerSecond = 0f,
                    visualScale = 1.25f,
                    alignToVelocity = true,
                },
            };
            xbow.loot = ReferenceLoot(RefGem(2, 0.9f), RefCoin(1, 0.4f), RefCoin(2, 0.09f), RefCoin(5, 0.01f));
            Save(xbow);

            // 5. Plague Alchemist - reference gravity thrower: hp 10, throw every 1/0.3 s, range 3.25,
            //    well radius 1.25 that pulls (and in the reference deals no damage and never walks).
            //    Here it walks slowly and its vessel deals a small damage per tick so it is not harmless.
            //    Loot: gem 10 at 0.5; coin 5 at 0.1.
            var alchemist = EnemyAsset("plague_alchemist", EnemyFamily.Throwing);
            alchemist.maxHealth = 10f;
            alchemist.moveSpeed = ReferenceSpeed(0.5f);
            EnemyBody(alchemist, body: 0.28f, hurt: 0.4f, aim: 0.55f, knockbackResistance: 0.3f);
            EnemyContact(alchemist, damage: 0f, cooldown: 1f, range: 0.12f);
            alchemist.throwing = new ThrowingParams
            {
                throwRange = ReferenceDistance(3.25f),
                holdDistance = ReferenceDistance(2.6f),
                attackCooldown = 1f / 0.3f,
                windup = 0.55f,
                flightTime = 1.4f,
                arcHeight = 1.8f,
                vesselSprite = Sprite("proj_plague_vessel", required: false),
                hazard = new HazardSpec
                {
                    sprite = Sprite("hazard_gravity_well", required: false),
                    radius = ReferenceDistance(1.25f),
                    duration = 3.5f,
                    tickInterval = 0.5f,
                    damagePerTick = 1.5f,
                    pullStrength = 1.6f,            // about half the hero's base speed: felt, escapable
                    armDelay = 0.3f,
                },
            };
            alchemist.loot = ReferenceLoot(RefGem(10, 0.5f), RefCoin(5, 0.1f));
            Save(alchemist);

            // 6. Crescent Reaver - reference boomerang thrower: hp 45, blade damage 5 every 1/0.3 s,
            //    range 2.5, throw range 3, throw time 1.2 s per leg, re-hit 0.2 s, spin 400°/s,
            //    movespeed 0.7, contact atk 10 at atkspeed 2 (dead code in the reference, active here).
            //    Loot: gem 10 at 0.4; coins 5 / 30 at 0.2 / 0.01.
            var reaver = EnemyAsset("crescent_reaver", EnemyFamily.Returning);
            reaver.maxHealth = 45f;
            reaver.moveSpeed = ReferenceSpeed(0.7f);
            EnemyBody(reaver, body: 0.3f, hurt: 0.42f, aim: 0.58f, knockbackResistance: 0.1f);
            EnemyContact(reaver, damage: 10f, cooldown: 0.5f, range: 0.12f);
            reaver.returning = new ReturningParams
            {
                preferredRange = ReferenceDistance(2.5f),
                attackCooldown = 1f / 0.3f,
                windup = 0.4f,
                outwardDistance = ReferenceDistance(3f),
                flightTime = 2.4f,                  // 1.2 s out + 1.2 s back
                damage = 5f,
                radius = 0.4f,
                spinDegreesPerSecond = 400f,
                sprite = Sprite("proj_reaver_crescent", required: false),
            };
            reaver.loot = ReferenceLoot(RefGem(10, 0.4f), RefCoin(5, 0.2f), RefCoin(30, 0.01f));
            Save(reaver);
        }

        static EnemyDefinition EnemyAsset(string id, EnemyFamily family)
        {
            var def = GetOrCreate<EnemyDefinition>($"{EnemiesRoot}/{id}.asset");
            def.id = id;
            def.nameKey = $"enemy.{id}.name";
            def.family = family;
            def.rig = Rig("enemy_" + id);
            def.visualScale = 1f;
            def.strideScale = 1f;
            return def;
        }

        static void EnemyBody(EnemyDefinition def, float body, float hurt, float aim, float knockbackResistance)
        {
            def.bodyRadius = body;
            def.hurtRadius = hurt;
            def.aimHeight = aim;
            def.knockbackResistance = knockbackResistance;
        }

        static void EnemyContact(EnemyDefinition def, float damage, float cooldown, float range)
        {
            def.contactDamage = damage;
            def.contactCooldown = cooldown;
            def.contactRange = range;
        }

        static (LootType type, int value, float chance) RefGem(int value, float chance) => (LootType.ExperienceGem, value, chance);
        static (LootType type, int value, float chance) RefCoin(int value, float chance) => (LootType.Coin, value, chance);

        /// <summary>
        /// Converts reference drop chances (one independent gem roll and one coin roll per kill) into
        /// our single weighted table. When the chances add up to at most 1, one roll keeps every
        /// entry's exact chance (only the rare "gem and coin together" outcome disappears). Otherwise
        /// the table rolls several times with every chance divided by the roll count, which keeps the
        /// expected experience and coins per kill exactly. Weights are percentages; a LootType.None
        /// entry holds the remainder ("nothing drops").
        /// </summary>
        static LootTable ReferenceLoot(params (LootType type, int value, float chance)[] drops)
        {
            float sum = 0f;
            foreach (var d in drops) sum += d.chance;
            int rolls = Mathf.Max(1, Mathf.CeilToInt(sum - 1e-4f));
            var entries = new List<LootEntry>(drops.Length + 1);
            foreach (var d in drops)
                entries.Add(new LootEntry { type = d.type, value = d.value, weight = LootPercent(d.chance / rolls) });
            float none = Mathf.Max(0f, 1f - sum / rolls);
            if (none > 1e-4f) entries.Add(new LootEntry { type = LootType.None, weight = LootPercent(none) });
            return new LootTable { rolls = rolls, entries = entries.ToArray() };
        }

        static float LootPercent(float fraction) => Mathf.Round(fraction * 100000f) / 1000f;
    }
}
