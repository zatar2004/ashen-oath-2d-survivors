using System.Collections.Generic;
using AshenOath.Abilities;
using AshenOath.Data;
using AshenOath.Save;
using UnityEngine;

namespace AshenOath.Audio
{
    /// <summary>
    /// Pooled 2D audio with per-cue concurrency limits and minimum intervals (so a hundred gem
    /// pickups never become a hundred voices), random pitch variation, and crossfading music.
    /// Volumes come from the saved settings (master × bus).
    /// </summary>
    public sealed class AudioService : MonoBehaviour, IRunAudio
    {
        const int VoiceCount = 28;

        readonly List<AudioSource> _voices = new List<AudioSource>(VoiceCount);
        readonly Dictionary<AudioCue, int> _playing = new Dictionary<AudioCue, int>();
        readonly Dictionary<AudioCue, float> _lastStart = new Dictionary<AudioCue, float>();
        readonly AudioCue[] _voiceCue = new AudioCue[VoiceCount];
        AudioSource _musicA, _musicB;
        AudioCue _currentMusic;
        float _musicFade = 1f;
        SettingsData _settings;
        System.Func<float> _panReference;

        public void Initialize(SettingsData settings)
        {
            _settings = settings;
            for (int i = 0; i < VoiceCount; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _voices.Add(src);
            }
            _musicA = gameObject.AddComponent<AudioSource>();
            _musicB = gameObject.AddComponent<AudioSource>();
            foreach (var m in new[] { _musicA, _musicB })
            {
                m.playOnAwake = false;
                m.loop = true;
                m.spatialBlend = 0f;
                m.ignoreListenerPause = true;
            }
        }

        public void SetSettings(SettingsData settings) => _settings = settings;

        /// <summary>World x of the listener, used for gentle stereo panning (null = centred).</summary>
        public void SetPanReference(System.Func<float> listenerX) => _panReference = listenerX;

        float BusVolume(AudioBus bus)
        {
            if (_settings == null) return 1f;
            float bv = bus == AudioBus.Music ? _settings.musicVolume : _settings.sfxVolume;
            return Mathf.Clamp01(_settings.masterVolume) * Mathf.Clamp01(bv);
        }

        public void Play(AudioCue cue) => PlayInternal(cue, null);

        public void Play(AudioCue cue, Vector2 worldPosition) => PlayInternal(cue, worldPosition);

        void PlayInternal(AudioCue cue, Vector2? world)
        {
            if (cue == null || cue.clips == null || cue.clips.Length == 0) return;
            float now = Time.unscaledTime;
            if (_lastStart.TryGetValue(cue, out float last) && now - last < cue.minInterval) return;
            _playing.TryGetValue(cue, out int count);
            if (count >= Mathf.Max(1, cue.maxConcurrent)) return;

            int voice = -1;
            for (int i = 0; i < _voices.Count; i++)
            {
                if (!_voices[i].isPlaying) { voice = i; break; }
            }
            if (voice < 0) return;
            if (_voiceCue[voice] != null) Release(voice);

            var clip = cue.clips[Random.Range(0, cue.clips.Length)];
            if (clip == null) return;
            var src = _voices[voice];
            src.clip = clip;
            src.volume = cue.volume * BusVolume(cue.bus);
            src.pitch = Random.Range(cue.pitchRange.x, cue.pitchRange.y);
            src.loop = false;
            src.panStereo = world.HasValue && _panReference != null
                ? Mathf.Clamp((world.Value.x - _panReference()) / 14f, -0.6f, 0.6f) : 0f;
            src.ignoreListenerPause = cue.bus != AudioBus.Sfx;
            src.Play();
            _voiceCue[voice] = cue;
            _playing[cue] = count + 1;
            _lastStart[cue] = now;
        }

        void Release(int voice)
        {
            var cue = _voiceCue[voice];
            if (cue != null && _playing.TryGetValue(cue, out int c)) _playing[cue] = Mathf.Max(0, c - 1);
            _voiceCue[voice] = null;
        }

        public void PlayMusic(AudioCue cue, float fadeSeconds = 1.2f)
        {
            if (cue == _currentMusic) return;
            _currentMusic = cue;
            (_musicA, _musicB) = (_musicB, _musicA);
            _musicBStartVolume = _musicB.volume;
            if (cue != null && cue.clips != null && cue.clips.Length > 0 && cue.clips[0] != null)
            {
                _musicA.clip = cue.clips[0];
                _musicA.volume = 0f;
                _musicA.Play();
            }
            else _musicA.Stop();
            _musicFade = fadeSeconds <= 0f ? 1f : 0f;
            _fadeDuration = Mathf.Max(0.01f, fadeSeconds);
        }

        float _fadeDuration = 1f;
        float _musicBStartVolume;

        public void StopAllSfx()
        {
            for (int i = 0; i < _voices.Count; i++)
            {
                _voices[i].Stop();
                Release(i);
            }
        }

        void Update()
        {
            for (int i = 0; i < _voices.Count; i++)
                if (_voiceCue[i] != null && !_voices[i].isPlaying) Release(i);

            _musicFade = Mathf.Min(1f, _musicFade + Time.unscaledDeltaTime / _fadeDuration);
            float mv = _currentMusic != null ? _currentMusic.volume * BusVolume(AudioBus.Music) : 0f;
            _musicA.volume = mv * _musicFade;
            _musicB.volume = _musicB.isPlaying ? _musicBStartVolume * (1f - _musicFade) : 0f;
            if (_musicFade >= 1f && _musicB.isPlaying) _musicB.Stop();
        }
    }
}
