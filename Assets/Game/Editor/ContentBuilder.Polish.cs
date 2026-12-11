using System.Linq;
using AshenOath.Data;
using UnityEditor;
using UnityEngine;

namespace AshenOath.EditorTools
{
    /// <summary>
    /// Presentation polish run after the GameConfig is built: the blended ground material and the
    /// full ground tile set (ART_BIBLE section 10), and import settings for the UI fonts in
    /// Assets/Game/Fonts (applied through game.uss).
    /// </summary>
    public static partial class ContentBuilder
    {
        public const string FontsRoot = Root + "/Fonts";
        static readonly string[] GroundTileIds = { "ground_earth_a", "ground_earth_b", "ground_grass_a" };
        static readonly string[] UiFonts =
        {
            "Almarai-Regular.ttf", "Almarai-Bold.ttf", "Almarai-ExtraBold.ttf", "BodoniModa.ttf",
        };

        static partial void BuildPolish()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config == null || config.art == null) { Warn("Polish: GameConfig missing"); return; }

            // Ground: every exported seamless tile (missing ones are skipped until exported).
            var tiles = GroundTileIds.Select(id => Sprite(id, required: false)).Where(s => s != null).ToArray();
            if (tiles.Length > 0) config.art.groundTiles = tiles;
            if (tiles.Length < GroundTileIds.Length)
                Warn($"Polish: {tiles.Length}/{GroundTileIds.Length} ground tiles exported; the blend shader reuses what exists.");

            var ground = Material(MaterialsRoot + "/GroundBlend.mat", "AshenOath/GroundBlend");
            if (ground != null)
            {
                if (tiles.Length > 0) ground.SetTexture("_TexA", tiles[0].texture);
                config.art.groundMaterial = ground;
                Save(ground);
            }
            Save(config);

            // Fonts: dynamic, full font data embedded (UI Toolkit builds its font assets at runtime).
            foreach (var file in UiFonts)
            {
                string path = FontsRoot + "/" + file;
                if (!(AssetImporter.GetAtPath(path) is TrueTypeFontImporter importer)) { Warn($"Polish: font '{path}' missing"); continue; }
                if (importer.fontTextureCase == FontTextureCase.Dynamic && importer.includeFontData) continue;
                importer.fontTextureCase = FontTextureCase.Dynamic;
                importer.includeFontData = true;
                importer.SaveAndReimport();
            }
        }
    }
}
