using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 설정 화면: 마우스 감도, 음량(주/배경음/효과음), 시야각, 화면 흔들림, 머리 흔들림. 값은 즉시 저장된다.
    /// 타이틀과 일시정지 메뉴에서 연다.
    /// </summary>
    public class SettingsUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Slider sensitivity;
        [SerializeField] private Slider masterVolume;
        [SerializeField] private Slider musicVolume;
        [SerializeField] private Slider sfxVolume;
        [SerializeField] private Slider fov;
        [SerializeField] private Toggle screenShake;
        [SerializeField] private Toggle headBob;
        [SerializeField] private TMP_Text sensitivityLabel;
        [SerializeField] private TMP_Text masterLabel;
        [SerializeField] private TMP_Text musicLabel;
        [SerializeField] private TMP_Text sfxLabel;
        [SerializeField] private TMP_Text fovLabel;
        [SerializeField] private Button closeButton;

        private Action onClosed;
        private bool syncing;

        public bool IsOpen => panel != null && panel.activeSelf;

        private void Awake()
        {
            if (panel != null) panel.SetActive(false);
            Bind(sensitivity, v => GameSettings.Sensitivity = v);
            Bind(masterVolume, v => GameSettings.MasterVolume = v);
            Bind(musicVolume, v => GameSettings.MusicVolume = v);
            Bind(sfxVolume, v => GameSettings.SfxVolume = v);
            Bind(fov, v => GameSettings.Fov = v);
            if (screenShake != null) screenShake.onValueChanged.AddListener(v => { if (!syncing) GameSettings.ScreenShake = v; });
            if (headBob != null) headBob.onValueChanged.AddListener(v => { if (!syncing) GameSettings.HeadBob = v; });
            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        private void Bind(Slider s, Action<float> apply)
        {
            if (s == null) return;
            s.onValueChanged.AddListener(v =>
            {
                if (syncing) return;
                apply(v);
                RefreshLabels();
            });
        }

        public void Open(Action closed)
        {
            onClosed = closed;
            panel.SetActive(true);
            syncing = true;
            if (sensitivity != null) sensitivity.value = GameSettings.Sensitivity;
            if (masterVolume != null) masterVolume.value = GameSettings.MasterVolume;
            if (musicVolume != null) musicVolume.value = GameSettings.MusicVolume;
            if (sfxVolume != null) sfxVolume.value = GameSettings.SfxVolume;
            if (fov != null) fov.value = GameSettings.Fov;
            if (screenShake != null) screenShake.isOn = GameSettings.ScreenShake;
            if (headBob != null) headBob.isOn = GameSettings.HeadBob;
            syncing = false;
            RefreshLabels();
        }

        public void Close()
        {
            if (!IsOpen) return;
            panel.SetActive(false);
            var cb = onClosed;
            onClosed = null;
            cb?.Invoke();
        }

        private void RefreshLabels()
        {
            if (sensitivityLabel != null) sensitivityLabel.text = $"마우스 감도  {GameSettings.Sensitivity:0.00}";
            if (masterLabel != null) masterLabel.text = $"주 음량  {GameSettings.MasterVolume * 100f:0}%";
            if (musicLabel != null) musicLabel.text = $"배경음  {GameSettings.MusicVolume * 100f:0}%";
            if (sfxLabel != null) sfxLabel.text = $"효과음  {GameSettings.SfxVolume * 100f:0}%";
            if (fovLabel != null) fovLabel.text = $"시야각  {GameSettings.Fov:0}";
        }
    }
}
