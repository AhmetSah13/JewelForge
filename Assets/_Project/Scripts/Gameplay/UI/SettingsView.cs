using System;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Modal settings card: music and sound switches and a close button. Shows values pushed to it and raises events.</summary>
    public sealed class SettingsView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private SwitchView musicSwitch;
        [SerializeField] private SwitchView soundSwitch;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        public event Action<bool> MusicToggled;
        public event Action<bool> SoundToggled;
        public event Action CloseRequested;

        public bool IsVisible => root != null && root.activeSelf;
        public SwitchView MusicSwitch => musicSwitch;
        public SwitchView SoundSwitch => soundSwitch;
        public UnityEngine.UI.Button CloseButton => closeButton;

        private void Awake()
        {
            if (musicSwitch != null) musicSwitch.Toggled += OnMusicToggled;
            if (soundSwitch != null) soundSwitch.Toggled += OnSoundToggled;
            if (closeButton != null) closeButton.onClick.AddListener(OnCloseClicked);
        }

        private void OnDestroy()
        {
            if (musicSwitch != null) musicSwitch.Toggled -= OnMusicToggled;
            if (soundSwitch != null) soundSwitch.Toggled -= OnSoundToggled;
            if (closeButton != null) closeButton.onClick.RemoveListener(OnCloseClicked);
        }

        public void Show(GameSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (root == null) return;

            root.SetActive(true);
            if (musicSwitch != null) musicSwitch.SetOn(settings.musicEnabled, animate: false);
            if (soundSwitch != null) soundSwitch.SetOn(settings.soundEnabled, animate: false);
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        private void OnMusicToggled(bool on) => MusicToggled?.Invoke(on);
        private void OnSoundToggled(bool on) => SoundToggled?.Invoke(on);
        private void OnCloseClicked() => CloseRequested?.Invoke();
    }
}
