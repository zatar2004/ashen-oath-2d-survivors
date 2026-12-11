using System;
using System.Collections.Generic;
using UnityEngine;

namespace AshenOath.Core
{
    /// <summary>
    /// Single owner of Time.timeScale. Every system that needs the simulation frozen acquires
    /// its own token; the game resumes only when no token is held, so closing one panel can
    /// never resume gameplay while another panel (or the level-up choice) still needs it paused.
    /// </summary>
    public sealed class PauseService
    {
        readonly HashSet<object> _owners = new HashSet<object>();

        public bool IsPaused => _owners.Count > 0;
        public event Action<bool> PausedChanged;

        public bool IsHeldBy(object owner) => owner != null && _owners.Contains(owner);

        public void Acquire(object owner)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            bool wasPaused = IsPaused;
            if (_owners.Add(owner) && !wasPaused) Apply();
        }

        public void Release(object owner)
        {
            if (owner == null) return;
            if (_owners.Remove(owner) && !IsPaused) Apply();
        }

        /// <summary>Used on scene changes: nothing from the previous scene may keep the game frozen.</summary>
        public void ReleaseAll()
        {
            if (_owners.Count == 0) { Time.timeScale = 1f; return; }
            _owners.Clear();
            Apply();
        }

        void Apply()
        {
            Time.timeScale = IsPaused ? 0f : 1f;
            PausedChanged?.Invoke(IsPaused);
        }
    }
}
