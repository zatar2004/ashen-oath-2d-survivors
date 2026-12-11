using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Projectiles;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Abilities.Weapons.Set2
{
    /// <summary>Heal effect shared by the recovery abilities (pooled VfxService sprites only).</summary>
    public static class HealVisuals
    {
        public static readonly Color FallbackTint = new Color(0.55f, 1f, 0.6f, 0.9f);

        /// <summary>
        /// Plays the heal sprite over the hero (additive, rising). Without it, the shared glow is tinted
        /// green; without either, a small green burst. Never throws when art is missing.
        /// </summary>
        public static void Play(RunContext ctx, Sprite healSprite, float width, Color tint)
        {
            if (ctx == null || ctx.Player == null) return;
            var vfx = ctx.Get<VfxService>();
            if (vfx == null) return;
            Vector2 at = ctx.Player.AimPoint;
            Sprite sprite = healSprite;
            Color color = tint.a > 0f ? tint : Color.white;
            if (sprite == null)
            {
                sprite = ctx.Config != null && ctx.Config.art != null ? ctx.Config.art.glow : null;
                color = tint.a > 0f ? tint : FallbackTint;
            }
            if (sprite != null)
            {
                float s = CombatRender.ScaleForWidth(sprite, Mathf.Max(0.1f, width));
                vfx.Spawn(sprite, at, 0f, s * 0.7f, s * 1.15f, 0.55f, color, SortingLayers.AirFX,
                          additive: true, fade: VfxService.FadeCurve.Pulse, velocity: new Vector2(0f, 1.6f));
            }
            vfx.Burst(at, tint.a > 0f ? tint : FallbackTint, 4, 2f, 0.35f, 0.25f);
        }
    }
}
