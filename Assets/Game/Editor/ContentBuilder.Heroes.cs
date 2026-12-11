using System.Collections.Generic;
using AshenOath.Data;
using UnityEditor;
using UnityEngine;

namespace AshenOath.EditorTools
{
    public static partial class ContentBuilder
    {
        const string HeroAssetsFolder = DataRoot + "/Heroes";
        const string HeroAbilityAssetsFolder = DataRoot + "/Abilities";

        /// <summary>
        /// The heroes. Names, titles and descriptions live in Localization/en.menu.json
        /// (hero.&lt;id&gt;.name / .title / .desc). Starting abilities are loaded from the ability assets,
        /// which other builders create before this one runs; a missing ability is skipped with a warning
        /// so a partial rebuild still produces playable heroes.
        ///
        /// Accent colours follow ART_BIBLE.md: Ash Knight = oath_400 (blue-grey), Court Alchemist =
        /// leather_400 (stone/leather), Eclipse Warden = violet_400.
        /// </summary>
        static partial void BuildHeroes()
        {
            BuildHeroAsset("ash_knight", new Color32(0x61, 0x75, 0x8C, 0xFF),
                      maxHealth: 100f, armor: 0f, speed: 1.00f, luck: 1f,
                      owned: true, price: 0,
                      "oathsteel_thrust");

            BuildHeroAsset("court_alchemist", new Color32(0x8E, 0x5E, 0x3B, 0xFF),
                      maxHealth: 50f, armor: 0f, speed: 0.87f, luck: 1f,
                      owned: true, price: 0,
                      "runic_siege_arbalest", "greek_fire_flask", "warding_grimoire", "serrated_dagger");

            BuildHeroAsset("eclipse_warden", new Color32(0x76, 0x56, 0x93, 0xFF),
                      maxHealth: 110f, armor: 0f, speed: 1.00f, luck: 2f,
                      owned: false, price: 799,
                      "iron_war_mace", "sunforged_blade", "alchemical_shatterflask");

            BuildHeroAsset("blood_berserker", new Color32(0xB0, 0x3E, 0x33, 0xFF),
                      maxHealth: 140f, armor: 0f, speed: 1.05f, luck: 1f,
                      owned: false, price: 350,
                      "crescent_falchion", "returning_hatchet");

            BuildHeroAsset("shadow_rogue", new Color32(0x5B, 0x4A, 0x8A, 0xFF),
                      maxHealth: 70f, armor: 0f, speed: 1.25f, luck: 2f,
                      owned: false, price: 450,
                      "serrated_dagger", "throwing_knives");

            BuildHeroAsset("dawn_cleric", new Color32(0xD6, 0xAC, 0x5E, 0xFF),
                      maxHealth: 120f, armor: 2f, speed: 0.95f, luck: 1f,
                      owned: false, price: 550,
                      "iron_war_mace", "blessing_of_renewal", "warding_grimoire");

            BuildHeroAsset("ember_pyromancer", new Color32(0xD0, 0x62, 0x2C, 0xFF),
                      maxHealth: 60f, armor: 0f, speed: 1.00f, luck: 1f,
                      owned: false, price: 650,
                      "greek_fire_flask", "alchemical_shatterflask", "ritual_lens");
        }

        static void BuildHeroAsset(string id, Color accent, float maxHealth, float armor, float speed, float luck,
                              bool owned, int price, params string[] abilityIds)
        {
            var hero = GetOrCreate<HeroDefinition>($"{HeroAssetsFolder}/{id}.asset");
            hero.id = id;
            hero.nameKey = $"hero.{id}.name";
            hero.titleKey = $"hero.{id}.title";
            hero.classKey = $"hero.{id}.class";
            hero.descriptionKey = $"hero.{id}.desc";
            hero.rig = Rig("hero_" + id);
            hero.portrait = Sprite("portrait_" + id, required: false);
            hero.accentColor = accent;
            hero.maxHealth = maxHealth;
            hero.armor = armor;
            hero.moveSpeedMultiplier = speed;
            hero.luck = luck;
            hero.ownedByDefault = owned;
            hero.unlockPrice = owned ? 0 : Mathf.Max(0, price);
            hero.visualScale = 1f;
            hero.strideScale = 1f;

            var abilities = new List<AbilityDefinition>(abilityIds.Length);
            foreach (var abilityId in abilityIds)
            {
                var def = AssetDatabase.LoadAssetAtPath<AbilityDefinition>($"{HeroAbilityAssetsFolder}/{abilityId}.asset");
                if (def == null) { Warn($"Hero {id}: starting ability '{abilityId}' not found (built yet?)"); continue; }
                abilities.Add(def);
            }
            hero.startingAbilities = abilities.ToArray();
            Save(hero);
        }
    }
}
