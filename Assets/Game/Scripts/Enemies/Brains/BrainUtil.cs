using UnityEngine;

namespace AshenOath.Enemies.Brains
{
    /// <summary>Movement and facing helpers shared by enemy and boss brains.</summary>
    public static class BrainMotion
    {
        /// <summary>Walks along <paramref name="direction"/> at the unit's speed (statuses such as slows apply).</summary>
        public static void Move(EnemyUnit e, Vector2 direction, float speedScale)
        {
            e.MoveVelocity = direction * (e.MoveSpeed * e.SlowFactor * speedScale);
        }

        public static void Stop(EnemyUnit e) => e.MoveVelocity = Vector2.zero;

        /// <summary>Walks toward <paramref name="target"/>, stopping at <paramref name="stopDistance"/>.</summary>
        public static void Pursue(EnemyUnit e, Vector2 target, float speedScale, float stopDistance)
        {
            Vector2 to = target - e.Position;
            float dist = to.magnitude;
            if (dist <= stopDistance || dist < 1e-4f) { e.MoveVelocity = Vector2.zero; return; }
            Move(e, to / dist, speedScale);
        }

        /// <summary>Turns the rig toward a point (used while standing: aiming, winding up).</summary>
        public static void Face(EnemyUnit e, Vector2 point)
        {
            float dx = point.x - e.Position.x;
            if (Mathf.Abs(dx) > 0.05f) e.FacingSign = Mathf.Sign(dx);
        }

        public static void FaceDirection(EnemyUnit e, Vector2 direction)
        {
            if (Mathf.Abs(direction.x) > 0.01f) e.FacingSign = Mathf.Sign(direction.x);
        }
    }

    /// <summary>
    /// Drives the humanoid attack animation (HumanoidAnimator) from gameplay phases by writing
    /// EnemyUnit.AttackAnimTimer / AttackAnimDuration. Animation progress is
    /// 1 - timer / duration; its phases are anticipation 0-0.27, contact 0.27-0.38,
    /// follow-through 0.38-0.65 and recovery 0.65-1.
    /// </summary>
    public static class AttackPose
    {
        public const float Anticipation = 0.27f;
        /// <summary>Middle of the contact phase: the moment a shot or throw is released.</summary>
        public const float Contact = 0.32f;
        public const float FollowThrough = 0.5f;
        public const float RecoveryStart = 0.65f;

        /// <summary>Holds the pose at <paramref name="progress01"/> (call every tick while it should hold).</summary>
        public static void Hold(EnemyUnit e, float progress01)
        {
            e.AttackAnimDuration = 1f;
            e.AttackAnimTimer = Mathf.Clamp(1f - progress01, 0.0001f, 1f);
        }

        /// <summary>Lets the animation run on from <paramref name="from01"/> to the end over <paramref name="seconds"/>.</summary>
        public static void Continue(EnemyUnit e, float from01, float seconds)
        {
            from01 = Mathf.Clamp(from01, 0f, 0.99f);
            seconds = Mathf.Max(0.05f, seconds);
            e.AttackAnimDuration = seconds / (1f - from01);
            e.AttackAnimTimer = seconds;
        }

        public static void Clear(EnemyUnit e)
        {
            e.AttackAnimTimer = 0f;
        }
    }
}
