using AshenOath.Core;
using AshenOath.World;
using UnityEngine;

namespace AshenOath.Spawning
{
    /// <summary>
    /// Chooses spawn points just outside the camera's visible rectangle (recomputed from the
    /// current aspect ratio every call). With probability = bias the direction is taken from a
    /// ±70° cone around the player's movement; otherwise it is uniform around the view, so every
    /// direction keeps a meaningful share. Points are never inside the view or on the player.
    /// </summary>
    public sealed class SpawnPlacer
    {
        public const float ConeHalfAngle = 70f;

        readonly CameraRig _camera;
        readonly Rng _rng;
        readonly float _buffer;
        readonly System.Func<Vector2> _center;

        public SpawnPlacer(CameraRig camera, Rng rng, float buffer, System.Func<Vector2> center)
        {
            _camera = camera;
            _rng = rng;
            _buffer = buffer;
            _center = center;
        }

        public Vector2 PointOutsideView(Vector2 movement, float bias, float extraBuffer = 0f)
        {
            Vector2 center = _camera != null ? _camera.ViewCenter : _center();
            Vector2 half = _camera != null ? _camera.HalfExtents : new Vector2(12f, 7f);
            float angle;
            if (movement.sqrMagnitude > 0.04f && _rng.Value < bias)
            {
                float baseAngle = Mathf.Atan2(movement.y, movement.x) * Mathf.Rad2Deg;
                angle = baseAngle + _rng.Range(-ConeHalfAngle, ConeHalfAngle);
            }
            else
            {
                angle = _rng.Range(0f, 360f);
            }
            return PointOnExpandedRect(center, half, angle, _buffer + extraBuffer);
        }

        /// <summary>Point where a ray from the centre at the given angle leaves the view, pushed out by buffer.</summary>
        public static Vector2 PointOnExpandedRect(Vector2 center, Vector2 half, float angleDegrees, float buffer)
        {
            float r = angleDegrees * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(r), Mathf.Sin(r));
            float tx = Mathf.Abs(dir.x) > 1e-4f ? half.x / Mathf.Abs(dir.x) : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 1e-4f ? half.y / Mathf.Abs(dir.y) : float.MaxValue;
            float t = Mathf.Min(tx, ty);
            return center + dir * (t + buffer);
        }
    }
}
