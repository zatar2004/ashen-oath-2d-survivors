using UnityEngine;

namespace AshenOath.Data
{
    public enum AudioBus { Sfx, Music, Ui }

    /// <summary>A playable sound with variation and concurrency limits.</summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Audio Cue")]
    public sealed class AudioCue : ScriptableObject
    {
        public string id;
        public AudioClip[] clips;
        public AudioBus bus = AudioBus.Sfx;
        [Range(0f, 1.5f)] public float volume = 1f;
        public Vector2 pitchRange = new Vector2(0.95f, 1.05f);
        [Tooltip("Maximum voices of this cue playing at once; extra requests are dropped.")]
        public int maxConcurrent = 4;
        [Tooltip("Minimum seconds between two starts of this cue (unscaled time).")]
        public float minInterval = 0.03f;
        public bool loop;
    }
}
