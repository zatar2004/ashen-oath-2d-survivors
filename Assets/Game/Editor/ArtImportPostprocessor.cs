using System.IO;
using UnityEditor;
using UnityEngine;

namespace AshenOath.EditorTools
{
    /// <summary>
    /// Import settings for everything the art pipeline writes to Assets/Game/Art/Generated:
    /// single sprites at the exported pixels-per-unit, pivots and 9-slice borders read from the
    /// sidecar JSON (&lt;id&gt;.sprite.json, or the part entry in &lt;id&gt;.rig.json), bilinear filtering,
    /// mipmaps for world sprites, colour dilation into transparent pixels, no lossy compression
    /// for UI.
    /// </summary>
    public sealed class ArtImportPostprocessor : AssetPostprocessor
    {
        public const string GeneratedRoot = "Assets/Game/Art/Generated/";

        [System.Serializable]
        class SpriteMeta { public float ppu = 128; public float[] pivot; public float[] border; }

        [System.Serializable]
        class RigPart { public string name; public string sprite; public float[] pivot; }

        [System.Serializable]
        class RigMeta { public float ppu = 128; public RigPart[] parts; }

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(GeneratedRoot) || !path.EndsWith(".png")) return;
            var importer = (TextureImporter)assetImporter;
            string category = path.Substring(GeneratedRoot.Length).Split('/')[0];
            bool ui = category == "ui" || category == "icons";
            bool tile = category == "terrain" && Path.GetFileNameWithoutExtension(path).StartsWith("ground_");

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.sRGBTexture = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = !ui;
            importer.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.textureCompression = ui ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.npotScale = TextureImporterNPOTScale.None;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = tile || ui ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
            settings.spriteExtrude = 2;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;

            string dir = Path.GetDirectoryName(path);
            string file = Path.GetFileNameWithoutExtension(path);
            float ppu = 128f;
            Vector2 pivot = new Vector2(0.5f, 0.5f);
            Vector4 border = Vector4.zero;

            int split = file.IndexOf("__", System.StringComparison.Ordinal);
            if (split > 0)
            {
                string rigPath = Path.Combine(dir, file.Substring(0, split) + ".rig.json");
                if (File.Exists(rigPath))
                {
                    var rig = JsonUtility.FromJson<RigMeta>(File.ReadAllText(rigPath));
                    ppu = rig.ppu > 0 ? rig.ppu : 128f;
                    if (rig.parts != null)
                        foreach (var p in rig.parts)
                            if (p.sprite == file + ".png" && p.pivot != null && p.pivot.Length == 2)
                                pivot = new Vector2(p.pivot[0], p.pivot[1]);
                }
            }
            else
            {
                string metaPath = Path.Combine(dir, file + ".sprite.json");
                if (File.Exists(metaPath))
                {
                    var meta = JsonUtility.FromJson<SpriteMeta>(File.ReadAllText(metaPath));
                    if (meta.ppu > 0) ppu = meta.ppu;
                    if (meta.pivot != null && meta.pivot.Length == 2) pivot = new Vector2(meta.pivot[0], meta.pivot[1]);
                    if (meta.border != null && meta.border.Length == 4)
                        border = new Vector4(meta.border[0], meta.border[1], meta.border[2], meta.border[3]);
                }
            }
            settings.spritePixelsPerUnit = ppu;
            settings.spritePivot = pivot;
            settings.spriteBorder = border;
            importer.SetTextureSettings(settings);
        }
    }
}
