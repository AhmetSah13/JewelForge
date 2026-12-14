using System;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Clips per <see cref="SoundId"/>, their mix volumes, and the background music.</summary>
    [CreateAssetMenu(menuName = "JewelForge/Audio Library", fileName = "AudioLibrary")]
    public sealed class AudioLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public SoundId id;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
        }

        [SerializeField] private Entry[] sounds = Array.Empty<Entry>();
        [SerializeField] private AudioClip music;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.35f;

        public AudioClip Music => music;
        public float MusicVolume => musicVolume;

        /// <summary>Finds the clip for a sound; false when the library has none (the sound is skipped).</summary>
        public bool TryGet(SoundId id, out AudioClip clip, out float volume)
        {
            foreach (Entry entry in sounds)
            {
                if (entry.id == id && entry.clip != null)
                {
                    clip = entry.clip;
                    volume = entry.volume;
                    return true;
                }
            }

            clip = null;
            volume = 0f;
            return false;
        }
    }
}
