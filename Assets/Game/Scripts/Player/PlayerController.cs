using AshenOath.Gameplay;
using UnityEngine;

namespace AshenOath.Player
{
    /// <summary>
    /// Moves the hero from the input direction: normalised (equal cardinal and diagonal speed),
    /// with acceleration and braking, and keeps the last meaningful facing direction.
    /// </summary>
    public sealed class PlayerController : IRunSystem
    {
        readonly RunContext _ctx;

        public int Order => SystemOrder.Player;

        /// <summary>Set by the input layer every frame (keyboard, gamepad or touch).</summary>
        public Vector2 MoveInput;

        public PlayerController(RunContext ctx) { _ctx = ctx; }

        public void Tick(float dt)
        {
            var p = _ctx.Player;
            if (p.GraceTimer > 0f) p.GraceTimer -= dt;
            if (p.HitReactTimer > 0f) p.HitReactTimer -= dt;
            if (p.AttackAnimTimer > 0f) p.AttackAnimTimer -= dt;

            if (!p.Alive)
            {
                p.Velocity = Vector2.MoveTowards(p.Velocity, Vector2.zero, _ctx.Combat.playerDeceleration * dt);
                p.MoveInput = Vector2.zero;
                return;
            }

            Vector2 input = MoveInput;
            if (input.sqrMagnitude > 1f) input.Normalize();
            if (input.sqrMagnitude < 0.0025f) input = Vector2.zero;   // stick dead zone
            p.MoveInput = input;

            Vector2 desired = input * _ctx.PlayerStats.MoveSpeed;
            float rate = input == Vector2.zero ? _ctx.Combat.playerDeceleration : _ctx.Combat.playerAcceleration;
            p.Velocity = Vector2.MoveTowards(p.Velocity, desired, rate * dt);
            p.Position += p.Velocity * dt;

            if (input != Vector2.zero)
            {
                p.FacingDirection = input.normalized;
                if (Mathf.Abs(input.x) > 0.1f) p.FacingSign = Mathf.Sign(input.x);
            }

            float regen = _ctx.PlayerStats.Recovery;
            if (regen > 0f) _ctx.Damage.HealPlayer(regen * dt);
        }
    }
}
