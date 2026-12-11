using UnityEngine;

namespace AshenOath.Core
{
    /// <summary>
    /// Simulation time for one run. The run controller feeds it the scaled frame delta; hit-stop
    /// briefly slows simulation without touching Time.timeScale (which belongs to PauseService).
    /// Long frame stalls are split into bounded steps so timers and spawns stay consistent.
    /// </summary>
    public sealed class SimClock
    {
        public const float MaxStep = 1f / 30f;
        public const float MaxFrameDelta = 0.25f;

        float _hitStopRemaining;   // unscaled seconds
        float _hitStopScale = 1f;

        /// <summary>Elapsed simulated seconds since the run started.</summary>
        public float Time { get; private set; }
        public float LastStep { get; private set; }

        public void Reset()
        {
            Time = 0f;
            LastStep = 0f;
            _hitStopRemaining = 0f;
            _hitStopScale = 1f;
        }

        /// <summary>Requests a short slow-down; overlapping requests keep the strongest one.</summary>
        public void HitStop(float durationSeconds, float timeScale)
        {
            if (durationSeconds <= 0f) return;
            if (_hitStopRemaining <= 0f || timeScale < _hitStopScale) _hitStopScale = Mathf.Clamp01(timeScale);
            _hitStopRemaining = Mathf.Max(_hitStopRemaining, durationSeconds);
        }

        /// <summary>
        /// Converts one frame into simulation steps. Returns the number of steps written into
        /// <paramref name="steps"/> (at most steps.Length).
        /// </summary>
        public int BuildSteps(float scaledDelta, float unscaledDelta, float[] steps)
        {
            float scale = 1f;
            if (_hitStopRemaining > 0f)
            {
                _hitStopRemaining -= unscaledDelta;
                scale = _hitStopScale;
                if (_hitStopRemaining <= 0f) _hitStopScale = 1f;
            }

            float total = Mathf.Min(scaledDelta, MaxFrameDelta) * scale;
            if (total <= 0f) return 0;
            int count = Mathf.Clamp(Mathf.CeilToInt(total / MaxStep), 1, steps.Length);
            float step = total / count;
            for (int i = 0; i < count; i++) steps[i] = step;
            return count;
        }

        public void Advance(float step)
        {
            Time += step;
            LastStep = step;
        }
    }
}
