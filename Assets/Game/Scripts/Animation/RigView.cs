using System.Collections.Generic;
using AshenOath.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace AshenOath.Animation
{
    /// <summary>
    /// Builds an articulated character from a RigDefinition: one SpriteRenderer per vector part,
    /// parented by the rig hierarchy with each part's pivot on its joint, all inside a SortingGroup
    /// so the character sorts against the world by its feet. Facing is a mirror of the rig root.
    /// </summary>
    public sealed class RigView : MonoBehaviour
    {
        public RigDefinition Rig { get; private set; }
        public Transform MirrorRoot { get; private set; }
        public SortingGroup Group { get; private set; }

        readonly Dictionary<string, Transform> _parts = new Dictionary<string, Transform>();
        readonly Dictionary<string, Vector3> _restPositions = new Dictionary<string, Vector3>();
        readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>();
        Material _normalMaterial;
        Material _flashMaterial;
        bool _flashing;
        bool _tinted;
        bool _flashRequested;
        float _flashStart;
        Color _color = Color.white;

        /// <summary>Accessibility (settings.reducedFlashes): hits tint the rig briefly instead of a white silhouette.</summary>
        public static bool ReducedFlashes;
        /// <summary>Upper bound for one flash in real seconds, however long the caller keeps it on.</summary>
        public static float MaxFlashSeconds = 0.1f;
        static readonly Color ReducedFlashTint = new Color(1f, 0.74f, 0.66f, 1f);
        float _scale = 1f;

        public IReadOnlyList<SpriteRenderer> Renderers => _renderers;

        public void Build(RigDefinition rig, Material normal, Material flash, string sortingLayer, float scale)
        {
            Rig = rig;
            _normalMaterial = normal;
            _flashMaterial = flash;
            _scale = scale;
            if (!TryGetComponent(out SortingGroup group)) group = gameObject.AddComponent<SortingGroup>();
            Group = group;
            Group.sortingLayerName = sortingLayer;

            var mirror = new GameObject("Rig").transform;
            mirror.SetParent(transform, false);
            mirror.localScale = new Vector3(scale, scale, 1f);
            MirrorRoot = mirror;

            if (rig == null || rig.parts == null) return;

            foreach (var part in rig.parts)
            {
                var go = new GameObject(part.name);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = part.sprite;
                sr.sortingOrder = part.z;
                if (normal != null) sr.sharedMaterial = normal;
                _renderers.Add(sr);
                _parts[part.name] = go.transform;
            }

            foreach (var part in rig.parts)
            {
                var t = _parts[part.name];
                Vector3 local;
                if (part.parent == "root" || !_parts.ContainsKey(part.parent))
                {
                    t.SetParent(mirror, false);
                    local = rig.CanvasToLocal(part.pivotCanvas);
                }
                else
                {
                    var parent = rig.Find(part.parent);
                    t.SetParent(_parts[part.parent], false);
                    Vector2 d = part.pivotCanvas - parent.pivotCanvas;
                    local = new Vector3(d.x, -d.y, 0f) / rig.pixelsPerUnit;
                }
                t.localPosition = local;
                _restPositions[part.name] = local;
            }
        }

        public Transform Part(string name) => _parts.TryGetValue(name, out var t) ? t : null;

        public Vector3 RestPosition(string name) => _restPositions.TryGetValue(name, out var p) ? p : Vector3.zero;

        public void SetFacing(float sign)
        {
            if (MirrorRoot == null) return;
            float s = sign < 0f ? -_scale : _scale;
            var ls = MirrorRoot.localScale;
            if (!Mathf.Approximately(ls.x, s)) MirrorRoot.localScale = new Vector3(s, _scale, 1f);
        }

        public void SetFlash(bool on)
        {
            if (on)
            {
                float now = Time.unscaledTime;
                if (!_flashRequested) { _flashRequested = true; _flashStart = now; }
                // Keep the flash brief even if the caller's timer is long (late-game readability).
                if (now - _flashStart > MaxFlashSeconds) on = false;
            }
            else _flashRequested = false;

            bool material = on && !ReducedFlashes && _flashMaterial != null;
            bool tint = on && !material;
            if (material != _flashing)
            {
                _flashing = material;
                var mat = material ? _flashMaterial : _normalMaterial;
                for (int i = 0; i < _renderers.Count; i++) _renderers[i].sharedMaterial = mat;
            }
            if (tint != _tinted)
            {
                _tinted = tint;
                ApplyColor();
            }
        }

        public void SetColor(Color c)
        {
            if (c == _color) return;
            _color = c;
            ApplyColor();
        }

        void ApplyColor()
        {
            var c = _tinted ? _color * ReducedFlashTint : _color;
            for (int i = 0; i < _renderers.Count; i++) _renderers[i].color = c;
        }

        public void ResetPose()
        {
            foreach (var kv in _parts)
            {
                kv.Value.localRotation = Quaternion.identity;
                kv.Value.localPosition = _restPositions[kv.Key];
                kv.Value.localScale = Vector3.one;
            }
            if (MirrorRoot != null) MirrorRoot.localRotation = Quaternion.identity;
            SetFlash(false);
            SetColor(Color.white);
        }
    }
}
