using UnityEngine;

namespace AshenOath.Projectiles
{
    /// <summary>Small allocation-free geometry helpers shared by projectiles, hazards, brains and bosses.</summary>
    public static class CombatMath
    {
        /// <summary>Squared distance from point p to the segment a-b (a == b is a point test).</summary>
        public static float SegmentPointDistanceSq(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float len = ab.sqrMagnitude;
            float t = len > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0f;
            return (a + ab * t - p).sqrMagnitude;
        }

        /// <summary>Normalised position (0..1) of the point on segment a-b closest to p.</summary>
        public static float SegmentParam(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float len = ab.sqrMagnitude;
            return len > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0f;
        }

        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        public static Vector2 FromAngle(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        }

        public static float Angle(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        /// <summary>Normalised direction, or <paramref name="fallback"/> when the vector is (almost) zero.</summary>
        public static Vector2 Direction(Vector2 v, Vector2 fallback)
        {
            float sq = v.sqrMagnitude;
            if (sq > 1e-8f) return v / Mathf.Sqrt(sq);
            return fallback.sqrMagnitude > 1e-8f ? fallback.normalized : Vector2.right;
        }

        public static float EaseOutQuad(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
        public static float EaseInQuad(float t) { t = Mathf.Clamp01(t); return t * t; }
    }
}
