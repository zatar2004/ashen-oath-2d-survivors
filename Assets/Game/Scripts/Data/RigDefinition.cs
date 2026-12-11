using System;
using UnityEngine;

namespace AshenOath.Data
{
    /// <summary>
    /// Articulated vector rig generated from an ArtSource master SVG (see ART_BIBLE.md section 7).
    /// Created and refreshed by the editor importer from &lt;asset&gt;.rig.json; never edited by hand.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Rig Definition")]
    public sealed class RigDefinition : ScriptableObject
    {
        public string assetId;
        public string rigType = "humanoid";
        public float pixelsPerUnit = 128f;
        public Vector2 canvasSize = new Vector2(256, 256);
        /// <summary>Ground contact point in canvas pixels (y down).</summary>
        public Vector2 anchorCanvas = new Vector2(128, 224);
        public Part[] parts = Array.Empty<Part>();

        [Serializable]
        public sealed class Part
        {
            public string name;
            public string parent = "root";
            public int z;
            public Sprite sprite;
            /// <summary>Joint position in canvas pixels (y down).</summary>
            public Vector2 pivotCanvas;
            public bool hasHand;
            public Vector2 handCanvas;
            public bool hasGrip;
            public Vector2 gripCanvas;
        }

        /// <summary>Converts a canvas point to rig-local units relative to the ground anchor (y up).</summary>
        public Vector2 CanvasToLocal(Vector2 canvasPoint)
        {
            return new Vector2(canvasPoint.x - anchorCanvas.x, anchorCanvas.y - canvasPoint.y) / pixelsPerUnit;
        }

        public Part Find(string partName)
        {
            for (int i = 0; i < parts.Length; i++) if (parts[i].name == partName) return parts[i];
            return null;
        }

        /// <summary>Height of the drawn character in units (top of the highest part above the anchor).</summary>
        public float VisualHeight
        {
            get
            {
                float top = 0f;
                foreach (var p in parts)
                {
                    if (p.sprite == null) continue;
                    var b = p.sprite.bounds;
                    Vector2 local = CanvasToLocal(p.pivotCanvas);
                    top = Mathf.Max(top, local.y + b.max.y);
                }
                return top;
            }
        }
    }
}
