using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// [Esc] 일시정지 메뉴: 계속하기 / 저장 / 불러오기 / 설정 / 타이틀로 / 종료.
    /// 다른 창(인벤토리, 지도, 선택지)이 열려 있으면 열리지 않는다 (그 창들은 각자 키로 닫는다).
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext player;
        [SerializeField] private GameSession session;
        [SerializeField] private SaveSystem saveSystem;
        [SerializeField] private SettingsUI settings;
        [SerializeField] private TitleMenuUI title;

        [Header("화면")]
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button saveButton;
        [SerializeField] private Button loadButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button titleButton;
        [SerializeField] private Button quitButton;

        private bool open;
        private float savedTimeScale = 1f;
        private bool blockedLastFrame; // 같은 Esc 로 선택지를 닫으면서 메뉴가 열리지 않도록

        public bool IsOpen => open;

        private void Awake()
        {
            if (panel != null) panel.SetActive(false);
            if (resumeButton != null) resumeButton.onClick.AddListener(Close);
            if (saveButton != null) saveButton.onClick.AddListener(SaveGame);
            if (loadButton != null) loadButton.onClick.AddListener(LoadGame);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            if (titleButton != null) titleButton.onClick.AddListener(GoTitle);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;

            if (open)
            {
                if (settings != null && settings.IsOpen) settings.Close();
                else Close();
                return;
            }

            bool blocked = (title != null && !title.Started) || (session != null && session.IsOver)
                           || player == null || player.IsUIBlocking || player.Stats.IsDead || blockedLastFrame;
            if (!blocked) Open();
        }

        private void LateUpdate() => blockedLastFrame = player != null && player.IsUIBlocking && !open;

        private void Open()
        {
            open = true;
            panel.SetActive(true);
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true; // 효과음 정지 (배경음은 계속)
            player.PushUIBlock();
            RefreshInfo();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            panel.SetActive(false);
            Time.timeScale = savedTimeScale;
            AudioListener.pause = false;
            player.PopUIBlock();
        }

        private void RefreshInfo()
        {
            if (infoText == null) return;
            string clock = session != null && session.Clock != null ? session.Clock.TimeText : "";
            infoText.text = $"{clock}   난이도 {Difficulty.Korean(Difficulty.Current)}\n" +
                            (SaveSystem.HasSave ? "저장 파일 있음 (F5 빠른 저장 / F9 빠른 불러오기)" : "저장 파일 없음 (F5 빠른 저장)");
            if (loadButton != null) loadButton.interactable = SaveSystem.HasSave;
        }

        private void SaveGame()
        {
            if (saveSystem != null && saveSystem.Save()) RefreshInfo();
        }

        private void LoadGame()
        {
            if (!SaveSystem.HasSave) return;
            AudioListener.pause = false;
            SaveSystem.LoadAndReload();
        }

        private void OpenSettings()
        {
            if (settings == null) return;
            panel.SetActive(false);
            settings.Open(() => { if (open) panel.SetActive(true); });
        }

        private void GoTitle()
        {
            AudioListener.pause = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
