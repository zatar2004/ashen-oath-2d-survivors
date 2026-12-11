using UnityEngine;

namespace AshenOath.Player
{
    /// <summary>Simulation state of the hero for one run.</summary>
    public sealed class PlayerUnit
    {
        public Vector2 Position;
        public Vector2 Velocity;
        /// <summary>Last meaningful movement direction (normalised). Used for aiming facing-based weapons.</summary>
        public Vector2 FacingDirection = Vector2.right;
        /// <summary>+1 facing right, -1 facing left (the rig mirrors on this).</summary>
        public float FacingSign = 1f;
        public Vector2 MoveInput;
        public float Health;
        public bool Alive = true;
        public float GraceTimer;
        public float HitReactTimer;
        public float AttackAnimTimer;
        public float AttackAnimDuration;
        public float HurtRadius = 0.38f;
        public float BodyRadius = 0.32f;
        /// <summary>Height above the feet that enemies aim at.</summary>
        public float AimHeight = 0.65f;

        public Vector2 AimPoint => Position + new Vector2(0f, AimHeight);
        public bool IsMoving => Velocity.sqrMagnitude > 0.04f;

        /// <summary>Starts the hero's attack pose; the animator plays anticipation → contact → follow-through.</summary>
        public void TriggerAttackAnimation(float duration = 0.44f)
        {
            AttackAnimDuration = duration;
            AttackAnimTimer = duration;
        }
    }
}
