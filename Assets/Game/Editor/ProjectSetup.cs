using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace AshenOath.EditorTools
{
    /// <summary>
    /// One-time project configuration (idempotent): product identity, landscape orientation,
    /// sorting layers, Y-axis depth sorting for the 2D renderer, default render pipeline.
    /// Run from the menu or with -executeMethod AshenOath.EditorTools.ProjectSetup.Apply.
    /// </summary>
    public static class ProjectSetup
    {
        public const string CompanyName = "Ashen Oath Team";
        public const string ProductName = "Ashen Oath";
        public const string AppId = "com.ashenoath.lastvigil";

        public static readonly string[] SortingLayers =
        {
            "Ground", "GroundDecor", "GroundFX", "Telegraph", "Shadow", "Pickups", "Actors", "AirFX", "Overhead",
        };

        [MenuItem("Ashen Oath/Apply Project Setup")]
        public static void Apply()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, AppId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, AppId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;

            ApplySortingLayers();
            ApplyRendererSorting();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] Applied.");
        }

        static void ApplySortingLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("m_SortingLayers");
            foreach (var name in SortingLayers)
            {
                bool exists = false;
                for (int i = 0; i < layers.arraySize; i++)
                    if (layers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == name) { exists = true; break; }
                if (exists) continue;
                layers.InsertArrayElementAtIndex(layers.arraySize);
                var el = layers.GetArrayElementAtIndex(layers.arraySize - 1);
                el.FindPropertyRelative("name").stringValue = name;
                el.FindPropertyRelative("uniqueID").intValue = (int)((uint)name.GetHashCode() & 0x7FFFFFFF);
                var locked = el.FindPropertyRelative("locked");
                if (locked != null && locked.propertyType == SerializedPropertyType.Boolean) locked.boolValue = false;
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ApplyRendererSorting()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
            if (pipeline != null && GraphicsSettings.defaultRenderPipeline == null)
                GraphicsSettings.defaultRenderPipeline = pipeline;

            var renderer = AssetDatabase.LoadMainAssetAtPath("Assets/Settings/Renderer2D.asset");
            if (renderer == null) { Debug.LogWarning("[ProjectSetup] Renderer2D.asset not found."); return; }
            var so = new SerializedObject(renderer);
            var mode = so.FindProperty("m_TransparencySortMode");
            var axis = so.FindProperty("m_TransparencySortAxis");
            if (mode != null && axis != null)
            {
                mode.intValue = (int)TransparencySortMode.CustomAxis;
                axis.vector3Value = new Vector3(0f, 1f, 0f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning("[ProjectSetup] Could not find transparency sort fields on the 2D renderer.");
        }
    }
}
