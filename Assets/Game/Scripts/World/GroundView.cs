using AshenOath.Core;
using AshenOath.Data;
using AshenOath.Enemies;
using UnityEngine;

namespace AshenOath.World
{
    /// <summary>
    /// Infinite ground. Preferred mode: a camera-following quad drawn with the GroundBlend shader,
    /// which samples the ground tiles in world space and blends two or three of them with
    /// large-scale noise so the repeat is not visible. Fallback (shader/material/tiles missing): a
    /// tiled sprite slightly larger than the view that follows the camera in whole-tile steps.
    /// Also hosts the chunked decoration scatter (DecorScatter).
    /// </summary>
    public sealed class GroundView : MonoBehaviour
    {
        public const string BlendShaderName = "AshenOath/GroundBlend";
        const float Margin = 2f;

        static readonly int TexA = Shader.PropertyToID("_TexA");
        static readonly int TexB = Shader.PropertyToID("_TexB");
        static readonly int TexC = Shader.PropertyToID("_TexC");
        static readonly int TileSizeId = Shader.PropertyToID("_TileSize");
        static readonly int UseC = Shader.PropertyToID("_UseC");

        SpriteRenderer _renderer;
        Transform _quad;
        Material _blendMaterial;
        Mesh _mesh;
        CameraRig _camera;
        float _tileSize = 4f;

        public void Build(Sprite tile, Material material, CameraRig camera)
        {
            _camera = camera;
            var art = GameRoot.Instance != null && GameRoot.Instance.Config != null ? GameRoot.Instance.Config.art : null;
            if (!TryBuildBlended(art, tile)) BuildTiled(tile, material);

            if (art != null)
            {
                var decorGo = new GameObject("Decor");
                decorGo.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
                decorGo.AddComponent<DecorScatter>().Init(art, camera);
            }
        }

        bool TryBuildBlended(ArtCatalog art, Sprite fallbackTile)
        {
            if (art == null) return false;
            var src = art.groundMaterial;
            if (src == null || src.shader == null || src.shader.name != BlendShaderName || !src.shader.isSupported) return false;

            Texture a = null, b = null, c = null;
            int count = 0;
            if (art.groundTiles != null)
            {
                foreach (var s in art.groundTiles)
                {
                    if (s == null || s.texture == null) continue;
                    if (count == 0) { a = s.texture; _tileSize = s.bounds.size.x; }
                    else if (count == 1) b = s.texture;
                    else if (count == 2) c = s.texture;
                    count++;
                }
            }
            if (count == 0 && fallbackTile != null && fallbackTile.texture != null)
            {
                a = fallbackTile.texture;
                _tileSize = fallbackTile.bounds.size.x;
                count = 1;
            }
            if (count == 0) return false;
            if (_tileSize <= 0.01f) _tileSize = 4f;

            _blendMaterial = new Material(src) { name = "GroundBlend (run)" };
            _blendMaterial.SetTexture(TexA, a);
            // With a single tile the shader still blends it against an offset copy of itself.
            _blendMaterial.SetTexture(TexB, b != null ? b : a);
            _blendMaterial.SetTexture(TexC, c != null ? c : a);
            _blendMaterial.SetFloat(UseC, c != null ? 1f : 0f);
            _blendMaterial.SetFloat(TileSizeId, _tileSize);

            _mesh = new Mesh { name = "GroundQuad" };
            _mesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
            _mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.1f));

            var quadGo = new GameObject("GroundQuad");
            quadGo.transform.SetParent(transform, false);
            quadGo.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = quadGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _blendMaterial;
            mr.sortingLayerName = SortingLayers.Ground;
            mr.sortingOrder = -100;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _quad = quadGo.transform;
            return true;
        }

        void BuildTiled(Sprite tile, Material material)
        {
            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sprite = tile;
            _renderer.drawMode = SpriteDrawMode.Tiled;
            _renderer.tileMode = SpriteTileMode.Continuous;
            _renderer.sortingLayerName = SortingLayers.Ground;
            if (material != null) _renderer.sharedMaterial = material;
            if (tile != null) _tileSize = tile.bounds.size.x;
        }

        void LateUpdate()
        {
            if (_camera == null) return;
            Vector2 half = _camera.HalfExtents;
            Vector2 c = _camera.ViewCenter;
            if (_quad != null)
            {
                // World-space UVs: the quad only has to cover the view, no snapping needed.
                _quad.position = new Vector3(c.x, c.y, 0f);
                _quad.localScale = new Vector3(half.x * 2f + Margin * 2f, half.y * 2f + Margin * 2f, 1f);
                return;
            }
            if (_renderer == null) return;
            float w = Mathf.Ceil((half.x * 2f + _tileSize * 2f) / _tileSize) * _tileSize;
            float h = Mathf.Ceil((half.y * 2f + _tileSize * 2f) / _tileSize) * _tileSize;
            _renderer.size = new Vector2(w, h);
            transform.position = new Vector3(Mathf.Round(c.x / _tileSize) * _tileSize, Mathf.Round(c.y / _tileSize) * _tileSize, 0f);
        }

        void OnDestroy()
        {
            if (_blendMaterial != null) Destroy(_blendMaterial);
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
