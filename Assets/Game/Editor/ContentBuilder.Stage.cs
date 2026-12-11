using System.Collections.Generic;
using System.Linq;
using AshenOath.Data;
using UnityEditor;

namespace AshenOath.EditorTools
{
    public static partial class ContentBuilder
    {
        /// <summary>Regular enemy order used by every probability key (GAME_SPEC.md wave table).</summary>
        public static readonly string[] EnemyOrder =
        {
            "gravebound_footman", "corrupted_guard", "fallen_iron_knight",
            "blackwood_crossbowman", "plague_alchemist", "crescent_reaver",
        };

        static partial void BuildStage()
        {
            var s = GetOrCreate<StageDefinition>(DataRoot + "/Stages/fallen_watch.asset");
            s.id = "fallen_watch";
            s.nameKey = "stage.fallen_watch.name";
            s.duration = 600f;
            s.minibossTime = 300f;
            s.miniboss = AssetDatabase.LoadAssetAtPath<BossDefinition>(DataRoot + "/Bosses/hollow_castellan.asset");
            s.finalBoss = AssetDatabase.LoadAssetAtPath<BossDefinition>(DataRoot + "/Bosses/eclipse_regent.asset");

            // Only enemies that exist are included; weights for missing types are dropped and the
            // remaining weights are renormalised by the director at runtime.
            var types = new List<EnemyDefinition>();
            var indexMap = new List<int>();
            for (int i = 0; i < EnemyOrder.Length; i++)
            {
                var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"{EnemiesRoot}/{EnemyOrder[i]}.asset");
                if (def == null) continue;
                types.Add(def);
                indexMap.Add(i);
            }
            s.enemyTypes = types.ToArray();

            s.spawnRate = new[]
            {
                Rate(0, 1f), Rate(60, 3f), Rate(258, 4.5f), Rate(288, 1f), Rate(330, 1.5f),
                Rate(390, 3.5f), Rate(585, 6f), Rate(600, 2f),
            };

            float[][] table =
            {
                //          Foot  Guard Iron  Xbow  Alch  Reaver
                new float[] { 100, 0, 0, 0, 0, 0 },     // 0
                new float[] { 100, 0, 0, 0, 0, 0 },     // 30
                new float[] { 25, 75, 0, 0, 0, 0 },     // 150
                new float[] { 15, 60, 25, 0, 0, 0 },    // 210
                new float[] { 0, 25, 75, 0, 0, 0 },     // 258
                new float[] { 80, 10, 10, 0, 0, 0 },    // 288
                new float[] { 100, 0, 0, 0, 0, 0 },     // 330
                new float[] { 30, 30, 30, 10, 0, 0 },   // 360
                new float[] { 30, 30, 30, 0, 10, 0 },   // 420
                new float[] { 30, 30, 30, 0, 0, 10 },   // 480
                new float[] { 25, 25, 25, 5, 10, 10 },  // 540
                new float[] { 30, 30, 40, 0, 0, 0 },    // 600
            };
            float[] times = { 0, 30, 150, 210, 258, 288, 330, 360, 420, 480, 540, 600 };
            s.probabilities = times.Select((t, k) => new ProbabilityKey
            {
                time = t,
                weights = indexMap.Select(i => table[k][i]).ToArray(),
            }).ToArray();

            // Melee: 1x -> 2x at the midpoint -> 3x near the end. Specialists grow toward 2x.
            s.meleeHealth = new[] { Health(0, 1f), Health(300, 2f), Health(570, 3f) };
            s.specialistHealth = new[] { Health(0, 1f), Health(600, 2f) };

            s.spawnBuffer = 1.5f;
            s.movementDirectionBias = 0.45f;
            s.maxSpawnsPerFrame = 12;
            s.initialGems = 25;
            s.initialGemRadius = 6f;
            s.initialChests = 1;
            s.chestInterval = 30f;
            s.chestsPerInterval = 2;
            s.treasureChest = AssetDatabase.LoadAssetAtPath<ChestDefinition>(DataRoot + "/Chests/treasure_chest.asset");
            s.abilityChest = AssetDatabase.LoadAssetAtPath<ChestDefinition>(DataRoot + "/Chests/ability_chest.asset");
            s.music = AssetDatabase.LoadAssetAtPath<AudioCue>(DataRoot + "/Audio/music_arena.asset");
            s.bossMusic = AssetDatabase.LoadAssetAtPath<AudioCue>(DataRoot + "/Audio/music_boss.asset");
            Save(s);
        }

        static RateKey Rate(float t, float perSecond) => new RateKey { time = t, perSecond = perSecond };
        static HealthKey Health(float t, float multiplier, float additive = 0f) => new HealthKey { time = t, multiplier = multiplier, additive = additive };
    }
}
