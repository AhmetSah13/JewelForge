using System;
using JewelForge.Gameplay;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace JewelForge.Editor
{
    /// <summary>Audio clips, the audio library, particle systems and floating text of the generated scene.</summary>
    public static partial class GameContentBuilder
    {
        private const string ParticleShaderName = "Sprites/Default";

        /// <summary>Synthesises every sound and the music loop and (re)writes the generated audio library.</summary>
        private static AudioLibrary GenerateAudio()
        {
            EnsureFolder($"{AudioFolder}/Sfx");
            EnsureFolder($"{AudioFolder}/Music");
            AudioClip music = ProceduralAudio.CreateMusic($"{AudioFolder}/Music/ForgeLoop.wav");

            AudioLibrary library = LoadOrCreate<AudioLibrary>($"{ConfigFolder}/AudioLibrary.asset");
            var serialized = new SerializedObject(library);
            SerializedProperty sounds = serialized.FindProperty("sounds");
            Array ids = Enum.GetValues(typeof(SoundId));
            sounds.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++)
            {
                var id = (SoundId)ids.GetValue(i);
                AudioClip clip = ProceduralAudio.CreateSound($"{AudioFolder}/Sfx/{id}.wav", id);
                SerializedProperty entry = sounds.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("id").enumValueIndex = i;
                entry.FindPropertyRelative("clip").objectReferenceValue = clip;
                entry.FindPropertyRelative("volume").floatValue = SoundVolume(id);
            }

            serialized.FindProperty("music").objectReferenceValue = music;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
            return library;
        }

        /// <summary>Mix levels: frequent sounds sit lower so they never tire, rewards sit on top.</summary>
        private static float SoundVolume(SoundId id)
        {
            switch (id)
            {
                case SoundId.Click: return 0.5f;
                case SoundId.Swap: return 0.45f;
                case SoundId.InvalidSwap: return 0.6f;
                case SoundId.Match: return 0.55f;
                case SoundId.IceCrack: return 0.55f;
                case SoundId.Shuffle: return 0.5f;
                case SoundId.Bomb: return 0.85f;
                case SoundId.Win: return 0.9f;
                case SoundId.Lose: return 0.75f;
                default: return 0.7f;
            }
        }

        private static BoardFeedback BuildFeedback(GeneratedArt art, CameraShake shake)
        {
            var root = new GameObject("BoardFeedback");
            var feedback = root.AddComponent<BoardFeedback>();

            ParticleSystem sparks = CreateBurstSystem(root.transform, "Sparks", art.Particles[ProceduralSprites.ParticleShape.Sparkle],
                gravity: 0.3f, spin: false, growth: false);
            ParticleSystem shards = CreateBurstSystem(root.transform, "Shards", art.Particles[ProceduralSprites.ParticleShape.Shard],
                gravity: 1.6f, spin: true, growth: false);
            ParticleSystem rings = CreateBurstSystem(root.transform, "Rings", art.Particles[ProceduralSprites.ParticleShape.Ring],
                gravity: 0f, spin: false, growth: true);

            var textObject = new GameObject("FloatingTextTemplate");
            textObject.transform.SetParent(root.transform, false);
            textObject.transform.localPosition = new Vector3(0f, 0f, -1f);
            var text = textObject.AddComponent<TextMeshPro>();
            text.text = "+100";
            text.fontSize = 5.5f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.fontSharedMaterial = art.HeadingText;
            text.rectTransform.sizeDelta = new Vector2(8f, 2f);
            text.GetComponent<MeshRenderer>().sortingOrder = FloatingTextSortingOrder;
            textObject.SetActive(false);

            SetReferences(feedback, ("sparks", sparks), ("shards", shards), ("rings", rings), ("textTemplate", text), ("cameraShake", shake));
            return feedback;
        }

        /// <summary>
        /// A world-space particle system that never emits on its own: effects call Emit with explicit
        /// parameters, so one system serves every burst without instantiating anything.
        /// </summary>
        private static ParticleSystem CreateBurstSystem(Transform parent, string name, Sprite sprite, float gravity, bool spin, bool growth)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = true;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = 0.5f;
            main.gravityModifier = gravity;
            main.maxParticles = 1500;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = growth
                ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 3f))
                : new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.8f), new Keyframe(1f, 0f)));

            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;

            if (spin)
            {
                ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            }

            ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.5f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = CreateParticleMaterial(name, sprite);
            renderer.sortingOrder = ParticleSortingOrder;
            return system;
        }

        /// <summary>Slow drifting motes around the board: the forge's ambient air. Loops on purpose; it is mood, not feedback.</summary>
        private static void CreateAmbientMotes(Transform parent, GeneratedArt art)
        {
            var go = new GameObject("AmbientMotes");
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = true;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startColor = Palette.Motes;
            main.maxParticles = 80;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 4f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 16f, 0.1f);

            // Slow upward drift; all three axes use the same curve mode, as the module requires.
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;

            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.3f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = CreateParticleMaterial("Motes", art.Particles[ProceduralSprites.ParticleShape.SoftDot]);
            renderer.sortingOrder = AmbientSortingOrder;
        }

        private static Material CreateParticleMaterial(string name, Sprite sprite)
        {
            Shader shader = Shader.Find(ParticleShaderName);
            if (shader == null) throw new InvalidOperationException($"Shader '{ParticleShaderName}' not found.");

            string path = $"{MaterialFolder}/Particle{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.mainTexture = sprite.texture;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
