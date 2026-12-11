using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AshenOath.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AshenOath.EditorTools
{
    /// <summary>
    /// Generates and refreshes all design data from code: materials, rig definitions (from the art
    /// pipeline's rig JSON), heroes, abilities, enemies, bosses, stage, loot, UI assets, the
    /// GameConfig in Resources, and the two scenes. Domain-specific content lives in the other
    /// partial files (ContentBuilder.*.cs). Re-running is safe: assets are updated in place.
    ///
    /// Batch: Unity -batchmode -projectPath . -executeMethod AshenOath.EditorTools.ContentBuilder.BuildAllBatch -quit
    /// </summary>
    public static partial class ContentBuilder
    {
        public const string Root = "Assets/Game";
        public const string DataRoot = Root + "/Data";
        public const string ArtRoot = Root + "/Art/Generated";
        public const string MaterialsRoot = Root + "/Materials";
        public const string ScenesRoot = Root + "/Scenes";
        public const string ConfigPath = Root + "/Resources/GameConfig.asset";

        static readonly List<string> Problems = new List<string>();

        // Domain content, implemented in ContentBuilder.<Domain>.cs files (missing ones compile away).
        static partial void BuildAudioCues();
        static partial void BuildAudioCatalog(ref AudioCatalog catalog);
        static partial void BuildAbilities();
        static partial void BuildConsumables();
        static partial void BuildChests();
        static partial void BuildEnemies();
        static partial void BuildBosses();
        static partial void BuildStage();
        static partial void BuildHeroes();
        static partial void BuildPermanentUpgrades();
        static partial void BuildPolish();

        [MenuItem("Ashen Oath/Rebuild Content")]
        public static void BuildAll()
        {
            Problems.Clear();
            ProjectSetup.Apply();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var art = BuildMaterialsAndArt();
            BuildRigs();
            BuildAudioCues();
            BuildAbilities();
            BuildConsumables();
            BuildChests();
            BuildEnemies();
            BuildBosses();
            BuildStage();
            BuildHeroes();
            BuildPermanentUpgrades();
            var ui = BuildUi();
            BuildConfig(art, ui);
            BuildPolish();
            // Save before creating scenes: switching scenes unloads unreferenced assets.
            AssetDatabase.SaveAssets();
            BuildScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            foreach (var p in Problems) Debug.LogWarning("[ContentBuilder] " + p);
            Debug.Log($"[ContentBuilder] Done with {Problems.Count} warnings.");
        }

        public static void BuildAllBatch()
        {
            try
            {
                BuildAll();
                SyncIdeProjects();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Regenerates the .csproj/.sln files (lets tools compile scripts with dotnet build).</summary>
        public static void SyncIdeProjects()
        {
            var type = Type.GetType("Packages.Rider.Editor.RiderScriptEditor, Unity.Rider.Editor");
            var method = type?.GetMethod("SyncSolution", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (method != null) method.Invoke(null, null);
            else Warn("Rider package not found; IDE projects were not regenerated.");
        }

        // ------------------------------------------------------------------------------------
        // Helpers

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            EnsureFolder(Path.GetDirectoryName(path));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        public static void Save(UnityEngine.Object asset) => EditorUtility.SetDirty(asset);

        /// <summary>Loads a generated sprite by asset id (searches all categories). Logs once if missing.</summary>
        public static Sprite Sprite(string assetId, bool required = true)
        {
            var guids = AssetDatabase.FindAssets(assetId + " t:Sprite", new[] { ArtRoot });
            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(path) == assetId) return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            if (required) Problems.Add($"Missing sprite '{assetId}' (not exported yet?)");
            return null;
        }

        public static RigDefinition Rig(string assetId)
        {
            var rig = AssetDatabase.LoadAssetAtPath<RigDefinition>($"{DataRoot}/Rigs/{assetId}.asset");
            if (rig == null) Problems.Add($"Missing rig '{assetId}' (not exported yet?)");
            return rig;
        }

        public static T[] All<T>(string folder) where T : UnityEngine.Object
        {
            if (!AssetDatabase.IsValidFolder(folder)) return Array.Empty<T>();
            return AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder })
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a => a != null)
                .OrderBy(a => a.name)
                .ToArray();
        }

        public static void Warn(string message) => Problems.Add(message);

        // ------------------------------------------------------------------------------------
        // Materials and shared art

        static ArtCatalog BuildMaterialsAndArt()
        {
            EnsureFolder(MaterialsRoot);
            var art = new ArtCatalog
            {
                spriteMaterial = Material(MaterialsRoot + "/Sprite.mat", "Universal Render Pipeline/2D/Sprite-Unlit-Default"),
                flashMaterial = Material(MaterialsRoot + "/SpriteFlash.mat", "AshenOath/SpriteFlash"),
                additiveMaterial = Material(MaterialsRoot + "/SpriteAdditive.mat", "AshenOath/SpriteAdditive"),
            };
            art.groundMaterial = art.spriteMaterial;
            art.shadow = Sprite("fx_shadow");
            var ground = Sprite("ground_earth_a");
            art.groundTiles = ground != null ? new[] { ground } : Array.Empty<Sprite>();
            art.directionArrow = Sprite("fx_direction_arrow", required: false);
            art.impactSpark = Sprite("vfx_impact_shard", required: false);
            art.slashArc = Sprite("vfx_slash_arc", required: false);
            art.glow = Sprite("vfx_glow", required: false);
            art.explosionRing = Sprite("vfx_explosion_ring", required: false);
            art.levelUpBurst = Sprite("vfx_levelup_burst", required: false);
            art.telegraphCircle = Sprite("vfx_telegraph_circle", required: false);
            art.telegraphRect = Sprite("vfx_telegraph_rect", required: false);
            art.telegraphCone = Sprite("vfx_telegraph_cone", required: false);
            art.telegraphCircleFill = Sprite("vfx_telegraph_circle_fill", required: false);
            art.telegraphRectFill = Sprite("vfx_telegraph_rect_fill", required: false);
            art.telegraphConeFill = Sprite("vfx_telegraph_cone_fill", required: false);
            art.gemSprites = new[] { "pickup_gem_1", "pickup_gem_2", "pickup_gem_10", "pickup_gem_50" }
                .Select(id => Sprite(id, required: false)).ToArray();
            art.coinSprites = new[] { "pickup_coin_1", "pickup_coin_2", "pickup_coin_5", "pickup_coin_30", "pickup_coin_50" }
                .Select(id => Sprite(id, required: false)).ToArray();
            art.groundDecor = All<Sprite>(ArtRoot + "/terrain").Where(s => s.name.StartsWith("decor_")).ToArray();
            art.props = All<Sprite>(ArtRoot + "/terrain").Where(s => s.name.StartsWith("prop_")).ToArray();
            return art;
        }

        static Material Material(string path, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) { Warn($"Shader '{shaderName}' not found"); return null; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;
            return mat;
        }

        // ------------------------------------------------------------------------------------
        // Rigs from the art pipeline

        [Serializable] class RigJsonPart { public string name; public string parent; public int z; public string sprite; public float[] pivotCanvas; public float[] hand; public float[] grip; }
        [Serializable] class RigJson { public string asset; public string rig; public float[] canvas; public float[] anchor; public float ppu; public RigJsonPart[] parts; }

        static void BuildRigs()
        {
            EnsureFolder(DataRoot + "/Rigs");
            foreach (var file in Directory.GetFiles(ArtRoot, "*.rig.json", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (path.Contains("/_")) continue;   // skip scratch folders such as _variants
                var json = JsonUtility.FromJson<RigJson>(File.ReadAllText(path));
                if (json == null || string.IsNullOrEmpty(json.asset)) continue;
                var rig = GetOrCreate<RigDefinition>($"{DataRoot}/Rigs/{json.asset}.asset");
                rig.assetId = json.asset;
                rig.rigType = json.rig;
                rig.pixelsPerUnit = json.ppu > 0 ? json.ppu : 128f;
                rig.canvasSize = new Vector2(json.canvas[0], json.canvas[1]);
                rig.anchorCanvas = new Vector2(json.anchor[0], json.anchor[1]);
                string dir = Path.GetDirectoryName(path).Replace('\\', '/');
                rig.parts = json.parts.Select(p => new RigDefinition.Part
                {
                    name = p.name,
                    parent = string.IsNullOrEmpty(p.parent) ? "root" : p.parent,
                    z = p.z,
                    sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{dir}/{p.sprite}"),
                    pivotCanvas = new Vector2(p.pivotCanvas[0], p.pivotCanvas[1]),
                    hasHand = p.hand != null && p.hand.Length == 2,
                    handCanvas = p.hand != null && p.hand.Length == 2 ? new Vector2(p.hand[0], p.hand[1]) : Vector2.zero,
                    hasGrip = p.grip != null && p.grip.Length == 2,
                    gripCanvas = p.grip != null && p.grip.Length == 2 ? new Vector2(p.grip[0], p.grip[1]) : Vector2.zero,
                }).ToArray();
                foreach (var part in rig.parts)
                    if (part.sprite == null) Warn($"Rig {json.asset}: sprite for part '{part.name}' not imported");
                Save(rig);
            }
        }

        // ------------------------------------------------------------------------------------
        // UI assets

        static UiCatalog BuildUi()
        {
            EnsureFolder(Root + "/UI");
            string themePath = Root + "/UI/AshenTheme.tss";
            if (!File.Exists(themePath))
            {
                File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(themePath, ImportAssetOptions.ForceSynchronousImport);
            }
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Root + "/UI/PanelSettings.asset");
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, Root + "/UI/PanelSettings.asset");
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            Save(panel);
            var styles = new List<StyleSheet>();
            var game = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "/UI/game.uss");
            if (game != null) styles.Add(game); else Warn("game.uss missing");
            return new UiCatalog { panelSettings = panel, styleSheets = styles.ToArray() };
        }

        // ------------------------------------------------------------------------------------
        // Config

        static GameConfig BuildConfig(ArtCatalog art, UiCatalog ui)
        {
            var config = GetOrCreate<GameConfig>(ConfigPath);
            config.heroes = All<HeroDefinition>(DataRoot + "/Heroes");
            config.defaultHero = config.heroes.FirstOrDefault(h => h.id == "ash_knight") ?? config.heroes.FirstOrDefault();
            config.abilities = All<AbilityDefinition>(DataRoot + "/Abilities");
            config.consumables = All<ConsumableDefinition>(DataRoot + "/Consumables").OrderBy(c => c.slot).ToArray();
            config.permanentUpgrades = All<PermanentUpgradeDefinition>(DataRoot + "/Upgrades");
            config.chests = All<ChestDefinition>(DataRoot + "/Chests");
            config.stage = AssetDatabase.LoadAssetAtPath<StageDefinition>(DataRoot + "/Stages/fallen_watch.asset");
            config.art = art;
            config.ui = ui;
            var audio = new AudioCatalog();
            BuildAudioCatalog(ref audio);
            config.audio = audio;
            config.localization = new LocalizationCatalog
            {
                tables = Directory.GetFiles(Root + "/Localization", "*.json")
                    .Select(f => AssetDatabase.LoadAssetAtPath<TextAsset>(f.Replace('\\', '/')))
                    .Where(t => t != null).ToArray(),
                fallbackLocale = "en",
            };
            config.input = AssetDatabase.LoadAssetAtPath<InputActionAsset>(Root + "/Input/AshenOathControls.inputactions");
            if (config.input == null) Warn("Input actions asset missing");
            Save(config);
            return config;
        }

        // ------------------------------------------------------------------------------------
        // Scenes

        static void BuildScenes()
        {
            EnsureFolder(ScenesRoot);
            string menuPath = ScenesRoot + "/MainMenu.unity";
            string arenaPath = ScenesRoot + "/Arena.unity";
            CreateScene(menuPath, typeof(UI.MainMenuController), "Main Menu");
            CreateScene(arenaPath, typeof(Gameplay.RunController), "Run");
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(menuPath, true),
                new EditorBuildSettingsScene(arenaPath, true),
            };
        }

        static void CreateScene(string path, Type controller, string controllerName)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(30, 24, 19, 255);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            if (controller == typeof(Gameplay.RunController)) camGo.AddComponent<World.CameraRig>();
            camGo.AddComponent<AudioListener>();
            var ctl = new GameObject(controllerName);
            ctl.AddComponent(controller);
            EditorSceneManager.SaveScene(scene, path);
        }
    }
}
