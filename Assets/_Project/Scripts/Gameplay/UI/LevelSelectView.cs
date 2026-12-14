using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>What the level selection screen shows for one level.</summary>
    public readonly struct LevelSelectEntry
    {
        public readonly int Index;
        public readonly string DisplayName;
        public readonly bool Unlocked;
        public readonly int Stars;
        public readonly int BestScore;

        public LevelSelectEntry(int index, string displayName, bool unlocked, int stars, int bestScore)
        {
            Index = index;
            DisplayName = displayName;
            Unlocked = unlocked;
            Stars = stars;
            BestScore = bestScore;
        }
    }

    /// <summary>
    /// Full-screen level selection panel. One button per level is created from a template at
    /// runtime, so the screen follows the configured level list. Purely presentational: it shows
    /// the entries pushed to it and raises <see cref="LevelChosen"/> for unlocked levels.
    /// </summary>
    public sealed class LevelSelectView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private LevelButtonView buttonTemplate;
        [SerializeField] private RectTransform buttonContainer;
        [SerializeField] private TMP_Text totalStarsText;
        [SerializeField] private UnityEngine.UI.Button settingsButton;

        private readonly List<LevelButtonView> _buttons = new List<LevelButtonView>();

        public event Action<int> LevelChosen;
        public event Action SettingsRequested;

        public bool IsVisible => root != null && root.activeSelf;
        public IReadOnlyList<LevelButtonView> Buttons => _buttons;
        public UnityEngine.UI.Button SettingsButton => settingsButton;

        private void Awake()
        {
            if (buttonTemplate != null) buttonTemplate.gameObject.SetActive(false);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
        }

        public void Show(IReadOnlyList<LevelSelectEntry> entries, int totalStars, int maxStars)
        {
            if (root == null || buttonTemplate == null || buttonContainer == null)
            {
                Debug.LogError($"{name}: level selection references are missing.", this);
                return;
            }

            while (_buttons.Count < entries.Count)
            {
                LevelButtonView button = Instantiate(buttonTemplate, buttonContainer);
                button.name = $"LevelButton{_buttons.Count + 1}";
                button.Clicked += OnButtonClicked;
                _buttons.Add(button);
            }

            for (int i = 0; i < _buttons.Count; i++)
            {
                bool used = i < entries.Count;
                _buttons[i].gameObject.SetActive(used);
                if (used) _buttons[i].Bind(entries[i]);
            }

            if (totalStarsText != null)
            {
                totalStarsText.text = $"{totalStars.ToString(CultureInfo.InvariantCulture)} / {maxStars.ToString(CultureInfo.InvariantCulture)}";
            }

            root.SetActive(true);
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        private void OnDestroy()
        {
            if (settingsButton != null) settingsButton.onClick.RemoveListener(OnSettingsClicked);
            foreach (LevelButtonView button in _buttons)
            {
                if (button != null) button.Clicked -= OnButtonClicked;
            }
        }

        private void OnButtonClicked(int index) => LevelChosen?.Invoke(index);
        private void OnSettingsClicked() => SettingsRequested?.Invoke();
    }
}
