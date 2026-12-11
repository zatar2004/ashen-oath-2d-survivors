using AshenOath.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace AshenOath.UI.RunExtras
{
    /// <summary>
    /// Locates the run HUD's screen and adds the loot/progression stylesheet
    /// (Resources/UI/loot.uss) to its document once.
    /// </summary>
    public static class RunUiStyles
    {
        public const string ResourcePath = "UI/loot";
        static StyleSheet _sheet;
        static bool _warned;

        public static StyleSheet Sheet
        {
            get
            {
                if (_sheet == null) _sheet = Resources.Load<StyleSheet>(ResourcePath);
                if (_sheet == null && !_warned)
                {
                    _warned = true;
                    Debug.LogWarning($"[UI] Stylesheet Resources/{ResourcePath}.uss not found; loot UI will be unstyled.");
                }
                return _sheet;
            }
        }

        /// <summary>The active run HUD's screen element, with the stylesheet applied; null until the HUD exists.</summary>
        public static VisualElement TryGetHudScreen(out RunHud hud)
        {
            hud = null;
            var run = RunController.Active;
            if (run == null) return null;
            hud = run.GetComponent<RunHud>();
            if (hud == null || hud.Screen == null || hud.Document == null) return null;
            var root = hud.Document.rootVisualElement;
            var sheet = Sheet;
            if (root != null && sheet != null && !root.styleSheets.Contains(sheet)) root.styleSheets.Add(sheet);
            return hud.Screen;
        }
    }
}
