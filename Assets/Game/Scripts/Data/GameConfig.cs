using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AshenOath.Data
{
    /// <summary>
    /// Root of all design data, loaded from Resources so that any scene can be opened directly
    /// in the Editor and still find its content.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        public const string ResourcePath = "GameConfig";

        [Header("Content")]
        public HeroDefinition[] heroes = Array.Empty<HeroDefinition>();
        public HeroDefinition defaultHero;
        public AbilityDefinition[] abilities = Array.Empty<AbilityDefinition>();
        public StageDefinition stage;
        public ConsumableDefinition[] consumables = Array.Empty<ConsumableDefinition>();
        public PermanentUpgradeDefinition[] permanentUpgrades = Array.Empty<PermanentUpgradeDefinition>();
        public ChestDefinition[] chests = Array.Empty<ChestDefinition>();
        public CombatSettings combat = new CombatSettings();

        [Header("Presentation")]
        public ArtCatalog art = new ArtCatalog();
        public AudioCatalog audio = new AudioCatalog();
        public UiCatalog ui = new UiCatalog();
        public LocalizationCatalog localization = new LocalizationCatalog();
        public InputActionAsset input;

        [Header("Scenes")]
        public string menuScene = "MainMenu";
        public string arenaScene = "Arena";

        public HeroDefinition FindHero(string heroId)
        {
            foreach (var h in heroes) if (h != null && h.id == heroId) return h;
            return null;
        }

        public AbilityDefinition FindAbility(string abilityId)
        {
            foreach (var a in abilities) if (a != null && a.id == abilityId) return a;
            return null;
        }

        public ConsumableDefinition FindConsumable(string consumableId)
        {
            foreach (var c in consumables) if (c != null && c.id == consumableId) return c;
            return null;
        }

        public PermanentUpgradeDefinition FindUpgrade(string upgradeId)
        {
            foreach (var u in permanentUpgrades) if (u != null && u.id == upgradeId) return u;
            return null;
        }
    }

    [Serializable]
    public sealed class ArtCatalog
    {
        [Header("Materials")]
        public Material spriteMaterial;
        public Material flashMaterial;
        public Material additiveMaterial;
        public Material groundMaterial;

        [Header("World")]
        public Sprite shadow;
        public Sprite[] groundTiles = Array.Empty<Sprite>();
        public Sprite[] groundDecor = Array.Empty<Sprite>();
        public Sprite[] props = Array.Empty<Sprite>();
        public Sprite directionArrow;

        [Header("Loot (index order matches the value tables)")]
        public Sprite[] gemSprites = Array.Empty<Sprite>();   // 1, 2, 10, 50
        public Sprite[] coinSprites = Array.Empty<Sprite>();  // 1, 2, 5, 30, 50

        [Header("Feedback")]
        public Sprite telegraphCircle;
        public Sprite telegraphCircleFill;
        public Sprite telegraphRect;
        public Sprite telegraphRectFill;
        public Sprite telegraphCone;
        public Sprite telegraphConeFill;
        [System.Obsolete("Use the per-shape fill sprites")] public Sprite telegraphFill;
        public Sprite impactSpark;
        public Sprite slashArc;
        public Sprite glow;
        public Sprite explosionRing;
        public Sprite levelUpBurst;
    }

    [Serializable]
    public sealed class AudioCatalog
    {
        [Header("Music")]
        public AudioCue menuMusic;
        public AudioCue arenaMusic;
        public AudioCue bossMusic;

        [Header("UI")]
        public AudioCue uiMove;
        public AudioCue uiConfirm;
        public AudioCue uiBack;
        public AudioCue uiDenied;
        public AudioCue purchase;
        public AudioCue runStart;

        [Header("Run")]
        public AudioCue levelUp;
        public AudioCue upgradeSelect;
        public AudioCue gemPickup;
        public AudioCue coinPickup;
        public AudioCue chestOpen;
        public AudioCue consumableUse;
        public AudioCue playerHurt;
        public AudioCue playerDeath;
        public AudioCue enemyHit;
        public AudioCue enemyDeath;
        public AudioCue bossArrival;
        public AudioCue victory;
        public AudioCue defeat;
    }

    [Serializable]
    public sealed class UiCatalog
    {
        public PanelSettings panelSettings;
        public VisualTreeAsset mainMenu;
        public VisualTreeAsset hud;
        public VisualTreeAsset overlays;
        public StyleSheet[] styleSheets = Array.Empty<StyleSheet>();
        public Sprite[] uiSprites = Array.Empty<Sprite>();
    }

    [Serializable]
    public sealed class LocalizationCatalog
    {
        [Tooltip("One JSON table per locale: { \"locale\": \"en\", \"strings\": { key: value } }.")]
        public TextAsset[] tables = Array.Empty<TextAsset>();
        public string fallbackLocale = "en";
    }
}
