using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Projectiles;
using AshenOath.Utilities;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Abilities.Weapons
{
    /// <summary>Statistic keys introduced by the first weapon set (strings live in en.weapons1.json).</summary>
    public static class Set1StatKeys
    {
        public const string FireRate = "stat.fire_rate";
        public const string BleedInterval = "stat.bleed_interval";
        public const string BleedDuration = "stat.bleed_duration";
        public const string OrbitRadius = "stat.orbit_radius";
        public const string ExplosionRadius = "stat.explosion_radius";
        public const string RehitInterval = "stat.rehit_interval";
    }

    /// <summary>
    /// Shared helpers for the first weapon set: targeting, simple geometric hit tests and the
    /// persistent sprite renderers (turret, books, mace arc) those weapons own. All hit tests run on
    /// the ground plane (unit feet), like the projectile system; sprites are only drawn higher.
    /// </summary>
    internal static class Set1Fx
    {
        /// <summary>Extra query radius so large hurt circles (bosses) at the edge of an area are not missed.</summary>
        public const float QueryMargin = 1.5f;

        public static ArtCatalog Art(RunContext ctx) => ctx?.Config != null ? ctx.Config.art : null;

        /// <summary>A sprite renderer drawn with the combat sprites (Actors layer, above bodies).</summary>
        public static SpriteRenderer CreateRenderer(RunContext ctx, string name, int orderOffset = 0)
        {
            var art = Art(ctx);
            return CombatRender.Create(ctx.WorldRoot, name, SortingLayers.Actors, ProjectileSystem.SortingOrder + orderOffset,
                                       art != null ? art.spriteMaterial : null);
        }

        public static void Destroy(SpriteRenderer sr)
        {
            if (sr == null) return;
            if (Application.isPlaying) Object.Destroy(sr.gameObject);
            else Object.DestroyImmediate(sr.gameObject);
        }

        public static void DestroyAll(List<SpriteRenderer> list)
        {
            for (int i = 0; i < list.Count; i++) Destroy(list[i]);
            list.Clear();
        }

        /// <summary>Direction from <paramref name="from"/> to the nearest living enemy within range, else the hero's facing.</summary>
        public static Vector2 AimDirection(RunContext ctx, Vector2 from, float range, out EnemyUnit target)
        {
            target = range > 0f ? ctx.Enemies.Nearest(from, range) : null;
            Vector2 facing = CombatMath.Direction(ctx.Player.FacingDirection, new Vector2(ctx.Player.FacingSign, 0f));
            if (target == null) return facing;
            return CombatMath.Direction(target.Position - from, facing);
        }

        /// <summary>
        /// Spawns a short effect whose sprite runs from <paramref name="origin"/> along <paramref name="dir"/>
        /// for <paramref name="length"/> units, whatever the sprite's pivot (left-anchored art or a centred placeholder).
        /// </summary>
        public static void SpawnAlong(VfxService vfx, Sprite sprite, Vector2 origin, Vector2 dir, float length,
                                      float life, Color color, float startFraction = 0.6f)
        {
            if (vfx == null || sprite == null) return;
            var b = sprite.bounds;
            float scale = length / Mathf.Max(0.01f, b.size.x);
            Vector2 pivot = origin - dir * (b.min.x * scale);
            vfx.Spawn(sprite, pivot, CombatMath.Angle(dir), scale * startFraction, scale, life, color,
                      SortingLayers.AirFX, false, VfxService.FadeCurve.LateFade);
        }

        /// <summary>True if the handle list already contains this checkout of the enemy.</summary>
        public static bool Contains(List<PoolHandle<EnemyUnit>> hits, EnemyUnit e)
        {
            for (int i = 0; i < hits.Count; i++)
            {
                var h = hits[i];
                if (h.Target == e && h.Generation == e.Generation) return true;
            }
            return false;
        }
    }
}
