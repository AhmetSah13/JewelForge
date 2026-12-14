using System;
using System.Collections.Generic;
using System.Globalization;
using JewelForge.Core;
using TMPro;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Juice for the board: particles, floating score and combo text, camera shake and sound, timed
    /// to the moments <see cref="BoardView"/> reports while it replays a <see cref="SwapResult"/>.
    /// It only reacts to presentation events; it never touches rules or the board's tile views.
    /// Every effect is pooled: particles are emitted from a few long-lived systems and texts are reused.
    /// </summary>
    public sealed class BoardFeedback : MonoBehaviour
    {
        [Serializable]
        public struct Tuning
        {
            [Tooltip("Spark particles per cleared gem.")]
            [Range(0, 30)] public int sparksPerGem;
            [Tooltip("Shard particles per cleared gem.")]
            [Range(0, 20)] public int shardsPerGem;
            [Tooltip("Match sound pitch added per cascade step.")]
            [Range(0f, 0.2f)] public float pitchPerCascade;
            [Range(1f, 2f)] public float maxMatchPitch;
            [Range(0f, 1f)] public float bombShake;
            [Range(0f, 1f)] public float comboShake;
            [Range(0f, 1f)] public float cascadeShake;
            [Min(0.1f)] public float popupDuration;
            [Min(0f)] public float popupRise;
        }

        private sealed class FloatingText
        {
            public TextMeshPro Text;
            public Vector3 Start;
            public float Elapsed;
            public float Duration;
            public float Scale;
            public bool Active;
        }

        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private ParticleSystem shards;
        [SerializeField] private ParticleSystem rings;
        [Tooltip("Disabled template for score and combo texts.")]
        [SerializeField] private TextMeshPro textTemplate;
        [SerializeField] private CameraShake cameraShake;
        [SerializeField] private Color comboColor = new Color(1f, 0.8f, 0.25f);
        [SerializeField] private Color iceColor = new Color(0.8f, 0.95f, 1f);
        [SerializeField] private Tuning tuning = new Tuning
        {
            sparksPerGem = 6, shardsPerGem = 4, pitchPerCascade = 0.08f, maxMatchPitch = 1.5f,
            bombShake = 0.45f, comboShake = 0.65f, cascadeShake = 0.18f, popupDuration = 0.8f, popupRise = 0.9f
        };

        private readonly List<FloatingText> _texts = new List<FloatingText>();
        private BoardView _board;
        private AudioDirector _audio;
        private TileTheme _theme;

        public int ActiveTextCount { get; private set; }
        public int EmittedBursts { get; private set; }
        public string LastComboText { get; private set; }

        /// <summary>Connects to a board's playback events; call once from the composition root.</summary>
        public void Bind(BoardView board, AudioDirector audioDirector, TileTheme theme)
        {
            Unbind();
            _board = board != null ? board : throw new ArgumentNullException(nameof(board));
            _audio = audioDirector;
            _theme = theme;
            _board.SwapAnimating += OnSwapAnimating;
            _board.ActivationsPlaying += OnActivations;
            _board.StepClearing += OnStepClearing;
            _board.BlockersAndCreatedPlaying += OnBlockersAndCreated;
            _board.ShufflePlaying += OnShuffle;
            if (textTemplate != null) textTemplate.gameObject.SetActive(false);
        }

        private void OnDestroy() => Unbind();

        private void Unbind()
        {
            if (_board == null) return;

            _board.SwapAnimating -= OnSwapAnimating;
            _board.ActivationsPlaying -= OnActivations;
            _board.StepClearing -= OnStepClearing;
            _board.BlockersAndCreatedPlaying -= OnBlockersAndCreated;
            _board.ShufflePlaying -= OnShuffle;
            _board = null;
        }

        /// <summary>Win moment: confetti in every gem colour over the board.</summary>
        public void PlayWin()
        {
            if (_board == null || shards == null) return;

            Bounds bounds = _board.GetWorldBounds();
            int colours = _theme != null ? _theme.Count : 1;
            for (int i = 0; i < 70; i++)
            {
                var position = new Vector3(UnityEngine.Random.Range(bounds.min.x, bounds.max.x), bounds.max.y + 0.3f, 0f);
                Color colour = _theme != null ? _theme.GetAccent(i % colours) : comboColor;
                Emit(shards, position, new Vector2(UnityEngine.Random.Range(-1.5f, 1.5f), UnityEngine.Random.Range(1f, 5f)), colour,
                    UnityEngine.Random.Range(0.18f, 0.32f), UnityEngine.Random.Range(1.4f, 2.2f));
            }

            EmittedBursts++;
        }

        private void Update()
        {
            ActiveTextCount = 0;
            foreach (FloatingText text in _texts)
            {
                if (!text.Active) continue;

                text.Elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(text.Elapsed / text.Duration);
                text.Text.transform.position = text.Start + Vector3.up * (tuning.popupRise * Easing.OutCubic(t));
                text.Text.transform.localScale = Vector3.one * (text.Scale * Easing.OutBack(Mathf.Clamp01(t * 4f)));
                Color colour = text.Text.color;
                colour.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                text.Text.color = colour;
                if (t >= 1f)
                {
                    text.Active = false;
                    text.Text.gameObject.SetActive(false);
                    continue;
                }

                ActiveTextCount++;
            }
        }

        private void OnSwapAnimating(bool valid) => Play(valid ? SoundId.Swap : SoundId.InvalidSwap);

        private void OnActivations(IReadOnlyList<SpecialActivation> activations)
        {
            bool combo = false;
            bool bomb = false;
            foreach (SpecialActivation activation in activations)
            {
                combo |= activation.IsCombo;
                Vector3 origin = _board.GetCellWorldPosition(activation.Origin);
                Color colour = _theme != null ? _theme.GetAccent(activation.Source) : Color.white;
                switch (activation.Source.Special)
                {
                    case SpecialKind.RocketHorizontal:
                    case SpecialKind.RocketVertical:
                        Play(SoundId.Rocket);
                        foreach (GridPosition cell in activation.Area)
                        {
                            Vector3 position = _board.GetCellWorldPosition(cell);
                            Vector2 away = (Vector2)(position - origin);
                            Emit(sparks, position, away.normalized * 2.5f, colour, 0.45f, 0.35f);
                        }

                        break;
                    case SpecialKind.Bomb:
                        bomb = true;
                        Play(SoundId.Bomb);
                        Emit(rings, origin, Vector2.zero, colour, 0.6f, 0.45f);
                        break;
                    case SpecialKind.ColorBomb:
                        bomb = true;
                        Play(SoundId.ColorBomb);
                        Emit(rings, origin, Vector2.zero, Color.white, 0.6f, 0.5f);
                        break;
                }
            }

            if (combo) Shake(tuning.comboShake);
            else if (bomb) Shake(tuning.bombShake);
        }

        private void OnStepClearing(CascadeStep step)
        {
            if (step.Cleared.Count == 0) return;

            float pitch = Mathf.Min(tuning.maxMatchPitch, 1f + step.Index * tuning.pitchPerCascade);
            Play(SoundId.Match, pitch * UnityEngine.Random.Range(0.97f, 1.03f));

            Vector3 centre = Vector3.zero;
            foreach (TilePlacement cleared in step.Cleared)
            {
                Vector3 position = _board.GetCellWorldPosition(cleared.Position);
                centre += position;
                Color colour = _theme != null ? _theme.GetAccent(cleared.Tile) : Color.white;
                for (int i = 0; i < tuning.sparksPerGem; i++)
                {
                    Emit(sparks, position, UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(1.5f, 3.2f), colour,
                        UnityEngine.Random.Range(0.35f, 0.6f), UnityEngine.Random.Range(0.35f, 0.6f));
                }

                for (int i = 0; i < tuning.shardsPerGem; i++)
                {
                    Emit(shards, position, UnityEngine.Random.insideUnitCircle * 3f + Vector2.up * 1.5f, colour,
                        UnityEngine.Random.Range(0.12f, 0.22f), UnityEngine.Random.Range(0.45f, 0.7f));
                }
            }

            EmittedBursts++;
            centre /= step.Cleared.Count;
            if (step.Score > 0) ShowText("+" + step.Score.ToString("N0", CultureInfo.InvariantCulture), centre, Color.white, 1f);

            if (step.Index >= 1)
            {
                LastComboText = ComboWord(step.Index);
                Bounds bounds = _board.GetWorldBounds();
                ShowText(LastComboText, new Vector3(bounds.center.x, bounds.center.y + bounds.extents.y * 0.35f, 0f), comboColor,
                    1.5f + 0.15f * Mathf.Min(step.Index, 4));
                Shake(tuning.cascadeShake * Mathf.Min(step.Index, 3));
            }
        }

        private void OnBlockersAndCreated(IReadOnlyList<BlockerHit> hits, IReadOnlyList<TilePlacement> created)
        {
            if (hits.Count > 0) Play(SoundId.IceCrack);
            foreach (BlockerHit hit in hits)
            {
                Vector3 position = _board.GetCellWorldPosition(hit.Position);
                int count = hit.IsDestroyed ? 8 : 4;
                for (int i = 0; i < count; i++)
                {
                    Emit(shards, position, UnityEngine.Random.insideUnitCircle * 2.5f + Vector2.up, iceColor,
                        UnityEngine.Random.Range(0.12f, 0.24f), UnityEngine.Random.Range(0.4f, 0.65f));
                }
            }

            if (created.Count > 0) Play(SoundId.SpecialCreated);
            foreach (TilePlacement placement in created)
            {
                Vector3 position = _board.GetCellWorldPosition(placement.Position);
                Emit(rings, position, Vector2.zero, Color.white, 0.5f, 0.35f);
                for (int i = 0; i < 8; i++)
                {
                    Emit(sparks, position, UnityEngine.Random.insideUnitCircle.normalized * 2f, comboColor, 0.3f, 0.5f);
                }
            }
        }

        private void OnShuffle(ShuffleResult shuffle)
        {
            Play(SoundId.Shuffle);
            Bounds bounds = _board.GetWorldBounds();
            ShowText("Shuffle!", bounds.center, comboColor, 1.6f);
        }

        private void ShowText(string value, Vector3 position, Color colour, float scale)
        {
            if (textTemplate == null) return;

            FloatingText text = null;
            foreach (FloatingText candidate in _texts)
            {
                if (!candidate.Active)
                {
                    text = candidate;
                    break;
                }
            }

            if (text == null)
            {
                TextMeshPro created = Instantiate(textTemplate, transform);
                text = new FloatingText { Text = created };
                _texts.Add(text);
            }

            text.Text.gameObject.SetActive(true);
            text.Text.text = value;
            text.Text.color = colour;
            text.Start = new Vector3(position.x, position.y, textTemplate.transform.position.z);
            text.Elapsed = 0f;
            text.Duration = tuning.popupDuration * (scale > 1f ? 1.3f : 1f);
            text.Scale = scale;
            text.Active = true;
            text.Text.transform.position = text.Start;
            text.Text.transform.localScale = Vector3.zero;
        }

        private static void Emit(ParticleSystem system, Vector3 position, Vector2 velocity, Color colour, float size, float lifetime)
        {
            if (system == null) return;

            var parameters = new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, system.transform.position.z),
                velocity = velocity,
                startColor = colour,
                startSize = size,
                startLifetime = lifetime,
                rotation = UnityEngine.Random.Range(0f, 360f),
                applyShapeToPosition = false
            };
            system.Emit(parameters, 1);
        }

        /// <summary>Praise for a cascade step (1 = the first cascade after the player's own match).</summary>
        public static string ComboWord(int cascadeIndex)
        {
            switch (cascadeIndex)
            {
                case 1: return "Nice!";
                case 2: return "Great!";
                case 3: return "Amazing!";
                default: return cascadeIndex > 3 ? "Incredible!" : string.Empty;
            }
        }

        private void Play(SoundId id, float pitch = 1f)
        {
            if (_audio != null) _audio.Play(id, pitch);
        }

        private void Shake(float amount)
        {
            if (cameraShake != null && amount > 0f) cameraShake.Shake(amount);
        }
    }
}
