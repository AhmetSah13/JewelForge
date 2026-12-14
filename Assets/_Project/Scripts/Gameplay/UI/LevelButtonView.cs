using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>One level on the selection screen: number, name, earned stars, best score, or a locked state.</summary>
    public sealed class LevelButtonView : MonoBehaviour
    {
        private const string LockedLabel = "Locked";

        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private UnityEngine.UI.Image background;
        [SerializeField] private TMP_Text numberText;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text detailText;
        [SerializeField] private UnityEngine.UI.Image[] stars = Array.Empty<UnityEngine.UI.Image>();
        [Tooltip("Shown instead of the number on a locked level.")]
        [SerializeField] private GameObject lockIcon;
        [Tooltip("Glow shown on the unlocked level that has not been won yet (the next one to play).")]
        [SerializeField] private GameObject currentHighlight;
        [SerializeField] private Color unlockedColor = Color.white;
        [SerializeField] private Color lockedColor = Color.gray;
        [SerializeField] private Color starEarnedColor = Color.white;
        [SerializeField] private Color starMissingColor = new Color(0.25f, 0.27f, 0.4f, 1f);

        private int _index;

        public event Action<int> Clicked;

        public int Index => _index;
        public bool IsUnlocked { get; private set; }
        public bool IsCurrent { get; private set; }
        public int ShownStars { get; private set; }
        public UnityEngine.UI.Button Button => button;

        private void Awake()
        {
            if (button != null) button.onClick.AddListener(OnClick);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(OnClick);
        }

        public void Bind(LevelSelectEntry entry)
        {
            _index = entry.Index;
            IsUnlocked = entry.Unlocked;
            ShownStars = entry.Unlocked ? entry.Stars : 0;

            if (numberText != null) numberText.text = (entry.Index + 1).ToString(CultureInfo.InvariantCulture);
            if (numberText != null) numberText.gameObject.SetActive(entry.Unlocked);
            if (lockIcon != null) lockIcon.SetActive(!entry.Unlocked);
            IsCurrent = entry.Unlocked && entry.Stars == 0;
            if (currentHighlight != null) currentHighlight.SetActive(IsCurrent);
            if (nameText != null) nameText.text = entry.Unlocked ? entry.DisplayName : LockedLabel;
            if (detailText != null)
            {
                detailText.text = entry.Unlocked && entry.BestScore > 0 ? "Best " + entry.BestScore.ToString("N0", CultureInfo.InvariantCulture) : string.Empty;
            }

            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] != null) stars[i].color = i < ShownStars ? starEarnedColor : starMissingColor;
            }

            if (background != null) background.color = entry.Unlocked ? unlockedColor : lockedColor;
            if (button != null) button.interactable = entry.Unlocked;
        }

        private void OnClick()
        {
            if (IsUnlocked) Clicked?.Invoke(_index);
        }
    }
}
