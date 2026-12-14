using System;
using System.Collections.Generic;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Plays music and sound effects. Sound effects round-robin over a small fixed set of 2D audio
    /// sources (no allocation per sound). Music and effects can be switched off independently; the
    /// two switches act as the gain layer the settings panel controls (no Audio Mixer asset is used,
    /// because mixers cannot be created from code).
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        [SerializeField] private AudioLibrary library;
        [Tooltip("Number of sound effects that can overlap.")]
        [SerializeField, Range(1, 16)] private int voices = 8;
        [Tooltip("A sound is not restarted when the same one started less than this many seconds ago.")]
        [SerializeField, Min(0f)] private float repeatGuard = 0.04f;
        [Tooltip("Music volume factor while a win or loss sting plays.")]
        [SerializeField, Range(0f, 1f)] private float duckedMusicFactor = 0.3f;
        [SerializeField, Min(0.01f)] private float duckRecoverySpeed = 0.5f;

        private readonly List<AudioSource> _voices = new List<AudioSource>();
        private readonly Dictionary<SoundId, float> _lastPlayed = new Dictionary<SoundId, float>();
        private AudioSource _music;
        private int _nextVoice;
        private float _duck = 1f;

        public bool MusicEnabled { get; private set; } = true;
        public bool SfxEnabled { get; private set; } = true;
        public bool IsMusicPlaying => _music != null && _music.isPlaying && MusicEnabled;
        public int PlayedSoundCount { get; private set; }
        public SoundId? LastSound { get; private set; }

        private void Awake()
        {
            _music = CreateSource("Music");
            _music.loop = true;
            for (int i = 0; i < voices; i++) _voices.Add(CreateSource($"Voice {i}"));
        }

        private void Update()
        {
            if (_duck >= 1f || _music == null) return;

            _duck = Mathf.MoveTowards(_duck, 1f, duckRecoverySpeed * Time.unscaledDeltaTime);
            ApplyMusicVolume();
        }

        public void SetMusicEnabled(bool enabled)
        {
            MusicEnabled = enabled;
            ApplyMusicVolume();
            if (enabled) PlayMusic();
            else if (_music != null) _music.Stop();
        }

        public void SetSfxEnabled(bool enabled)
        {
            SfxEnabled = enabled;
            if (enabled) return;
            foreach (AudioSource voice in _voices) voice.Stop();
        }

        public void PlayMusic()
        {
            if (library == null || library.Music == null || _music == null || !MusicEnabled || _music.isPlaying) return;

            _music.clip = library.Music;
            ApplyMusicVolume();
            _music.Play();
        }

        /// <summary>Lowers the music briefly so a sting stands out; it recovers on its own.</summary>
        public void DuckMusic()
        {
            _duck = duckedMusicFactor;
            ApplyMusicVolume();
        }

        public void Play(SoundId id, float pitch = 1f, float volumeScale = 1f)
        {
            if (!SfxEnabled || library == null || _voices.Count == 0) return;
            if (!library.TryGet(id, out AudioClip clip, out float volume)) return;

            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(id, out float last) && now - last < repeatGuard) return;
            _lastPlayed[id] = now;

            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Count;
            voice.Stop();
            voice.clip = clip;
            voice.pitch = pitch;
            voice.volume = volume * volumeScale;
            voice.Play();
            PlayedSoundCount++;
            LastSound = id;
        }

        private void ApplyMusicVolume()
        {
            if (_music != null && library != null) _music.volume = MusicEnabled ? library.MusicVolume * _duck : 0f;
        }

        private AudioSource CreateSource(string sourceName)
        {
            var child = new GameObject(sourceName);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
