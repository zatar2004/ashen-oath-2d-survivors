using UnityEngine;

namespace AshenOath.Animation
{
    public enum AttackStyle
    {
        Thrust,   // arm drives straight forward (spear, longsword thrust)
        Swing,    // overhead-to-low arc (mace, falchion)
        Throw,    // arm cocks back and snaps forward at release
        Shoot,    // brace and recoil (crossbow)
    }

    /// <summary>
    /// Procedural cutout animation for the shared humanoid rig (ART_BIBLE section 9): idle breathing,
    /// a walk cycle with planted contacts and passing bob, hit recoil, four attack styles with
    /// anticipation / contact / follow-through / recovery, and a collapse for death.
    /// All angles are degrees, positive = counter-clockwise for a right-facing rig (the rig mirrors).
    /// </summary>
    public sealed class HumanoidAnimator
    {
        public float WalkCycleSeconds = 0.55f;
        public float LegSwing = 24f;
        public float ArmSwing = 16f;
        public float BobUnits = 3f / 128f;
        public float StrideScale = 1f;
        public float ReferenceSpeed = 4f;
        public AttackStyle Style = AttackStyle.Thrust;

        float _walkPhase;
        float _idlePhase;
        float _walkBlend;
        float _capeLag;

        public void Reset()
        {
            _walkPhase = 0f;
            _idlePhase = Random.value * 10f;
            _walkBlend = 0f;
            _capeLag = 0f;
        }

        /// <param name="attack01">Normalised attack progress 0..1, or negative when not attacking.</param>
        /// <param name="hit01">Hit reaction strength 1 → 0, or 0 when not hit.</param>
        /// <param name="death01">Death progress 0..1, or negative when alive.</param>
        public void Apply(RigView rig, float dt, float speed, float attack01, float hit01, float death01)
        {
            if (rig == null || rig.MirrorRoot == null) return;
            float targetBlend = Mathf.Clamp01(speed / Mathf.Max(0.1f, ReferenceSpeed * 0.35f));
            _walkBlend = Mathf.MoveTowards(_walkBlend, death01 >= 0f ? 0f : targetBlend, dt * 6f);
            float cycle = WalkCycleSeconds * StrideScale;
            _walkPhase += dt / Mathf.Max(0.1f, cycle) * Mathf.Clamp(speed / Mathf.Max(0.1f, ReferenceSpeed), 0.6f, 1.6f);
            _idlePhase += dt * (Mathf.PI * 2f / 1.6f);
            if (_walkPhase > 1000f) _walkPhase -= 1000f;

            float s = Mathf.Sin(_walkPhase * Mathf.PI * 2f);
            float w = _walkBlend;

            float legFront = s * LegSwing * w;
            float legBack = -legFront;
            float armFront = -s * ArmSwing * w;
            float armBack = s * ArmSwing * w;
            float torsoRot = 0f;
            float headRot = 0f;
            float bob = BobUnits * w * (Mathf.Cos(_walkPhase * Mathf.PI * 4f) + 1f) * 0.5f;
            float breathe = 1f + 0.02f * Mathf.Sin(_idlePhase) * (1f - w);
            float headBob = (1f / 128f) * Mathf.Sin(_idlePhase - 0.6f) * (1f - w);
            _capeLag = Mathf.Lerp(_capeLag, -legFront * 0.35f, 1f - Mathf.Exp(-dt * 10f));
            float cape = _capeLag + 3f * Mathf.Sin(_idlePhase * 0.7f) - w * 6f;
            float weaponRot = 0f;

            if (attack01 >= 0f && attack01 <= 1f)
            {
                ApplyAttack(attack01, ref armFront, ref armBack, ref torsoRot, ref headRot, ref weaponRot);
            }

            if (hit01 > 0f)
            {
                float k = Mathf.Sin(hit01 * Mathf.PI * 0.5f);
                torsoRot += 8f * k;
                headRot += 6f * k;
                armFront += 14f * k;
                armBack += 10f * k;
            }

            float sink = 0f;
            float fall = 0f;
            if (death01 >= 0f)
            {
                float d = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(death01 / 0.75f));
                fall = 82f * d;
                sink = (6f / 128f) * d;
                legFront = Mathf.Lerp(legFront, 30f, d);
                legBack = Mathf.Lerp(legBack, -10f, d);
                armFront = Mathf.Lerp(armFront, 60f, d);
                armBack = Mathf.Lerp(armBack, 40f, d);
                headRot += 20f * d;
            }

            Set(rig, "leg-front", legFront);
            Set(rig, "leg-back", legBack);
            Set(rig, "arm-front", armFront);
            Set(rig, "arm-back", armBack);
            Set(rig, "head", headRot, new Vector3(0f, headBob, 0f));
            Set(rig, "cape", cape);
            Set(rig, "weapon", weaponRot);

            var torso = rig.Part("torso");
            if (torso != null)
            {
                torso.localRotation = Quaternion.Euler(0f, 0f, torsoRot);
                torso.localPosition = rig.RestPosition("torso") + new Vector3(0f, bob, 0f);
                torso.localScale = new Vector3(1f, breathe, 1f);
            }
            rig.MirrorRoot.localRotation = Quaternion.Euler(0f, 0f, fall);
            var mp = rig.MirrorRoot.localPosition;
            rig.MirrorRoot.localPosition = new Vector3(mp.x, -sink, mp.z);
        }

        void ApplyAttack(float t, ref float armFront, ref float armBack, ref float torso, ref float head, ref float weapon)
        {
            // Phases (normalised): anticipation 0-0.27, contact 0.27-0.38, follow-through 0.38-0.65, recovery 0.65-1.
            float wind, strike, follow;
            switch (Style)
            {
                case AttackStyle.Swing:  wind = 110f; strike = -70f; follow = -95f; break;
                case AttackStyle.Throw:  wind = -120f; strike = 80f; follow = 95f; break;
                case AttackStyle.Shoot:  wind = 70f; strike = 82f; follow = 76f; break;
                default:                 wind = -22f; strike = 72f; follow = 84f; break;   // thrust
            }
            float leanWind = Style == AttackStyle.Throw ? 8f : 5f;
            float leanStrike = Style == AttackStyle.Shoot ? 3f : -9f;

            float pose, lean;
            if (t < 0.27f)
            {
                float k = EaseOut(t / 0.27f);
                pose = Mathf.Lerp(0f, wind, k);
                lean = Mathf.Lerp(0f, leanWind, k);
            }
            else if (t < 0.38f)
            {
                float k = EaseIn((t - 0.27f) / 0.11f);
                pose = Mathf.Lerp(wind, strike, k);
                lean = Mathf.Lerp(leanWind, leanStrike, k);
            }
            else if (t < 0.65f)
            {
                float k = EaseOut((t - 0.38f) / 0.27f);
                pose = Mathf.Lerp(strike, follow, k);
                lean = Mathf.Lerp(leanStrike, leanStrike * 1.2f, k);
            }
            else
            {
                float k = EaseInOut((t - 0.65f) / 0.35f);
                pose = Mathf.Lerp(follow, 0f, k);
                lean = Mathf.Lerp(leanStrike * 1.2f, 0f, k);
            }
            armFront = pose;
            armBack = Style == AttackStyle.Shoot ? pose * 0.85f : -pose * 0.25f;
            torso += lean;
            head += -lean * 0.5f;
            weapon += Style == AttackStyle.Swing ? pose * 0.15f : 0f;
        }

        static void Set(RigView rig, string part, float degrees)
        {
            var t = rig.Part(part);
            if (t != null) t.localRotation = Quaternion.Euler(0f, 0f, degrees);
        }

        static void Set(RigView rig, string part, float degrees, Vector3 offset)
        {
            var t = rig.Part(part);
            if (t == null) return;
            t.localRotation = Quaternion.Euler(0f, 0f, degrees);
            t.localPosition = rig.RestPosition(part) + offset;
        }

        static float EaseOut(float x) => 1f - (1f - x) * (1f - x);
        static float EaseIn(float x) => x * x;
        static float EaseInOut(float x) => x < 0.5f ? 2f * x * x : 1f - Mathf.Pow(-2f * x + 2f, 2f) * 0.5f;
    }
}
