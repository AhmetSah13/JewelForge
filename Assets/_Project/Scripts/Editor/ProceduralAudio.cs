using System;
using System.IO;
using JewelForge.Gameplay;
using UnityEditor;
using UnityEngine;

namespace JewelForge.Editor
{
    /// <summary>
    /// Synthesises every sound effect and the background music loop as 16-bit mono WAV files, so
    /// the game ships original audio with no external assets. Each recipe is a few oscillators with
    /// envelopes: bell partials for gems, filtered noise for whooshes and cracks, a sine drop for booms.
    /// </summary>
    internal static class ProceduralAudio
    {
        public const int SampleRate = 44100;
        private const float FadeSeconds = 0.005f;
        private const float SfxPeak = 0.8f;
        private const float MusicPeak = 0.55f;

        private const float MusicBeatsPerMinute = 96f;
        private const int MusicBars = 8;
        private const int BeatsPerBar = 4;

        /// <summary>Writes the clip for <paramref name="sound"/> and imports it as a decompressed-on-load clip.</summary>
        public static AudioClip CreateSound(string assetPath, SoundId sound)
        {
            float[] samples = Synthesize(sound);
            Normalize(samples, SfxPeak);
            ApplyEdgeFades(samples);
            return Save(assetPath, samples, AudioClipLoadType.DecompressOnLoad);
        }

        /// <summary>Writes a seamless 8-bar loop: soft pad chords, a bell arpeggio and a sub bass (A minor, Am-F-C-G).</summary>
        public static AudioClip CreateMusic(string assetPath)
        {
            float beat = 60f / MusicBeatsPerMinute;
            int length = Mathf.RoundToInt(MusicBars * BeatsPerBar * beat * SampleRate);
            var buffer = new float[length];

            // Chord roots per two bars, with the chord tones as MIDI notes.
            int[][] chords =
            {
                new[] { 57, 60, 64 }, // A minor
                new[] { 53, 57, 60 }, // F major
                new[] { 48, 52, 55 }, // C major
                new[] { 55, 59, 62 }, // G major
            };
            int[] arpeggio = { 0, 1, 2, 1, 2, 3, 2, 1 }; // indices into chord tones (+octave for 3)

            for (int chordIndex = 0; chordIndex < chords.Length; chordIndex++)
            {
                int[] chord = chords[chordIndex];
                float chordStart = chordIndex * 2 * BeatsPerBar * beat;
                float chordLength = 2 * BeatsPerBar * beat;

                // Pad: two slightly detuned sines per chord tone, slow attack and release (wraps around the loop end).
                foreach (int note in chord)
                {
                    float frequency = MidiToFrequency(note + 12);
                    AddTone(buffer, chordStart, chordLength + 0.8f, t =>
                    {
                        float envelope = Mathf.Clamp01(t / 0.9f) * Mathf.Clamp01((chordLength + 0.8f - t) / 1.2f);
                        return envelope * 0.12f * (Mathf.Sin(2f * Mathf.PI * frequency * t) + Mathf.Sin(2f * Mathf.PI * frequency * 1.004f * t));
                    });
                }

                // Sub bass on every second beat.
                for (int b = 0; b < 2 * BeatsPerBar; b += 2)
                {
                    float frequency = MidiToFrequency(chord[0] - 12);
                    AddTone(buffer, chordStart + b * beat, beat * 1.8f, t =>
                        Mathf.Sin(2f * Mathf.PI * frequency * t) * 0.22f * Mathf.Exp(-t * 2.2f) * Mathf.Clamp01(t / 0.01f));
                }

                // Bell arpeggio in eighth notes.
                for (int step = 0; step < 4 * BeatsPerBar; step++)
                {
                    int toneIndex = arpeggio[step % arpeggio.Length];
                    int note = toneIndex < chord.Length ? chord[toneIndex] : chord[0] + 12;
                    float frequency = MidiToFrequency(note + 24);
                    float velocity = step % 4 == 0 ? 0.11f : 0.07f;
                    AddTone(buffer, chordStart + step * beat * 0.5f, 1.2f, t => Bell(frequency, t, 3.2f) * velocity);
                }
            }

            Normalize(buffer, MusicPeak);
            return Save(assetPath, buffer, AudioClipLoadType.CompressedInMemory);
        }

        private static float[] Synthesize(SoundId sound)
        {
            var random = new System.Random((int)sound * 7919 + 17);
            switch (sound)
            {
                case SoundId.Click:
                    return Render(0.05f, t => Mathf.Sin(2f * Mathf.PI * 1900f * t) * Mathf.Exp(-t * 120f)
                                              + Noise(random) * 0.3f * Mathf.Exp(-t * 200f));
                case SoundId.Swap:
                {
                    var filter = new LowPass();
                    return Render(0.16f, t =>
                    {
                        float sweep = Mathf.Lerp(600f, 3200f, t / 0.16f);
                        float envelope = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.16f));
                        return filter.Next(Noise(random), sweep) * envelope * 0.9f
                               + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(380f, 620f, t / 0.16f) * t) * envelope * 0.25f;
                    });
                }
                case SoundId.InvalidSwap:
                    return Render(0.22f, t =>
                    {
                        float frequency = Mathf.Lerp(260f, 170f, t / 0.22f);
                        return Triangle(frequency * t) * Mathf.Exp(-t * 14f) * Mathf.Clamp01(t / 0.004f);
                    });
                case SoundId.Match:
                    return Render(0.5f, t => Bell(1046.5f, t, 7f) + Bell(1568f, Mathf.Max(0f, t - 0.025f), 9f) * 0.5f);
                case SoundId.SpecialCreated:
                    return Render(0.7f, t => Bell(1046.5f, t, 6f) + Bell(1318.5f, t - 0.07f, 6f) + Bell(1568f, t - 0.14f, 5f) + Bell(2093f, t - 0.21f, 5f) * 0.8f);
                case SoundId.Rocket:
                {
                    var filter = new LowPass();
                    return Render(0.45f, t =>
                    {
                        float u = t / 0.45f;
                        float envelope = Mathf.Clamp01(t / 0.02f) * Mathf.Pow(1f - u, 1.5f);
                        float zap = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(500f, 1900f, u) * t) * 0.35f;
                        return (filter.Next(Noise(random), Mathf.Lerp(1500f, 6000f, u)) + zap) * envelope;
                    });
                }
                case SoundId.Bomb:
                {
                    var filter = new LowPass();
                    return Render(0.8f, t =>
                    {
                        float frequency = Mathf.Lerp(110f, 38f, Mathf.Clamp01(t / 0.5f));
                        float body = Mathf.Sin(2f * Mathf.PI * frequency * t) * Mathf.Exp(-t * 5f);
                        float rumble = filter.Next(Noise(random), 900f) * Mathf.Exp(-t * 7f) * 1.4f;
                        return (body + rumble) * Mathf.Clamp01(t / 0.003f);
                    });
                }
                case SoundId.ColorBomb:
                    return Render(1f, t =>
                    {
                        float sum = 0f;
                        for (int i = 0; i < 6; i++)
                        {
                            float start = i * 0.06f;
                            sum += Bell(880f * Mathf.Pow(1.26f, i), t - start, 4f) * 0.6f;
                        }

                        float shimmer = 1f + 0.3f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                        return sum * shimmer;
                    });
                case SoundId.IceCrack:
                {
                    float[] clicks = { 0f, 0.035f, 0.06f, 0.11f };
                    var filter = new LowPass();
                    return Render(0.22f, t =>
                    {
                        float sum = 0f;
                        foreach (float start in clicks)
                        {
                            float local = t - start;
                            if (local >= 0f) sum += Mathf.Exp(-local * 90f);
                        }

                        float noise = Noise(random);
                        float high = noise - filter.Next(noise, 2500f); // high-passed noise
                        return high * sum * 1.2f + Bell(2637f, t, 25f) * 0.25f;
                    });
                }
                case SoundId.Shuffle:
                {
                    var filter = new LowPass();
                    return Render(0.5f, t =>
                    {
                        float flutter = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 22f * t);
                        float envelope = Mathf.Sin(Mathf.PI * t / 0.5f);
                        return filter.Next(Noise(random), 2400f) * flutter * envelope;
                    });
                }
                case SoundId.Star:
                    return Render(0.6f, t => Bell(1568f, t, 5f) + Bell(2349f, t - 0.02f, 6f) * 0.4f);
                case SoundId.Win:
                    return Render(1.8f, t =>
                    {
                        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                        float sum = 0f;
                        for (int i = 0; i < notes.Length; i++) sum += Bell(notes[i], t - i * 0.11f, 3.5f);
                        // Final chord swells under the last note.
                        float chord = (Mathf.Sin(2f * Mathf.PI * 523.25f * t) + Mathf.Sin(2f * Mathf.PI * 659.25f * t)
                                       + Mathf.Sin(2f * Mathf.PI * 783.99f * t)) * 0.12f
                                      * Mathf.Clamp01((t - 0.4f) / 0.2f) * Mathf.Exp(-Mathf.Max(0f, t - 0.6f) * 2.2f);
                        return sum + chord;
                    });
                case SoundId.Lose:
                    return Render(1.4f, t =>
                    {
                        float[] notes = { 392f, 329.63f, 261.63f };
                        float sum = 0f;
                        for (int i = 0; i < notes.Length; i++)
                        {
                            float local = t - i * 0.28f;
                            if (local < 0f) continue;
                            sum += Triangle(notes[i] * local) * Mathf.Exp(-local * 3f) * Mathf.Clamp01(local / 0.02f) * 0.6f;
                        }

                        return sum;
                    });
                default:
                    throw new ArgumentOutOfRangeException(nameof(sound), sound, null);
            }
        }

        // --- Oscillators and helpers

        /// <summary>Bell-like tone: inharmonic partials with faster decay for higher ones. Silent before t = 0.</summary>
        private static float Bell(float frequency, float t, float decay)
        {
            if (t < 0f) return 0f;

            float attack = Mathf.Clamp01(t / 0.003f);
            return attack * (Mathf.Sin(2f * Mathf.PI * frequency * t) * Mathf.Exp(-t * decay)
                             + Mathf.Sin(2f * Mathf.PI * frequency * 2.76f * t) * 0.35f * Mathf.Exp(-t * decay * 2.2f)
                             + Mathf.Sin(2f * Mathf.PI * frequency * 5.4f * t) * 0.15f * Mathf.Exp(-t * decay * 3.5f));
        }

        private static float Triangle(float phase)
        {
            float p = phase - Mathf.Floor(phase);
            return 4f * Mathf.Abs(p - 0.5f) - 1f;
        }

        private static float Noise(System.Random random) => (float)(random.NextDouble() * 2.0 - 1.0);

        private static float MidiToFrequency(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);

        /// <summary>One-pole low-pass filter with a per-sample cutoff.</summary>
        private sealed class LowPass
        {
            private float _state;

            public float Next(float input, float cutoff)
            {
                float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
                _state += alpha * (input - _state);
                return _state;
            }
        }

        private static float[] Render(float seconds, Func<float, float> sample)
        {
            var samples = new float[Mathf.CeilToInt(seconds * SampleRate)];
            for (int i = 0; i < samples.Length; i++) samples[i] = sample((float)i / SampleRate);
            return samples;
        }

        /// <summary>Adds a tone to a looping buffer; samples past the end wrap to the start so the loop is seamless.</summary>
        private static void AddTone(float[] buffer, float start, float seconds, Func<float, float> sample)
        {
            int first = Mathf.RoundToInt(start * SampleRate);
            int count = Mathf.CeilToInt(seconds * SampleRate);
            for (int i = 0; i < count; i++)
            {
                buffer[(first + i) % buffer.Length] += sample((float)i / SampleRate);
            }
        }

        private static void Normalize(float[] samples, float peak)
        {
            float max = 0f;
            foreach (float s in samples) max = Mathf.Max(max, Mathf.Abs(s));
            if (max <= 0f) return;

            float gain = peak / max;
            for (int i = 0; i < samples.Length; i++) samples[i] *= gain;
        }

        /// <summary>Short fade in and out so clip edges never click.</summary>
        private static void ApplyEdgeFades(float[] samples)
        {
            int fade = Mathf.Min(samples.Length / 2, Mathf.RoundToInt(FadeSeconds * SampleRate));
            for (int i = 0; i < fade; i++)
            {
                float gain = (float)i / fade;
                samples[i] *= gain;
                samples[samples.Length - 1 - i] *= gain;
            }
        }

        private static AudioClip Save(string assetPath, float[] samples, AudioClipLoadType loadType)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? throw new InvalidOperationException(assetPath));
            File.WriteAllBytes(fullPath, EncodeWav(samples));

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = (AudioImporter)AssetImporter.GetAtPath(assetPath);
            importer.forceToMono = true;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = loadType;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }

        /// <summary>16-bit PCM mono WAV.</summary>
        private static byte[] EncodeWav(float[] samples)
        {
            using var stream = new MemoryStream(44 + samples.Length * 2);
            using var writer = new BinaryWriter(stream);
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + samples.Length * 2);
            writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // mono
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(samples.Length * 2);
            foreach (float sample in samples)
            {
                writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
            }

            writer.Flush();
            return stream.ToArray();
        }
    }
}
