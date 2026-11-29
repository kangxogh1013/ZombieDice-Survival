using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 타이틀 화면: 새 게임(난이도 선택) / 이어하기 / 설정 / 종료.
    /// 타이틀이 떠 있는 동안 시간 정지. 새 게임을 고르면 CharacterCreation 이 이어서 진행한다.
    /// 불러오기로 씬이 다시 로드된 경우(SaveSystem.HasPendingLoad)에는 바로 건너뛴다.
    /// </summary>
    public class TitleMenuUI : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext player;
        [SerializeField] private SettingsUI settings;

        [Header("화면")]
        [SerializeField] private CanvasGroup root;
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject difficultyPanel;
        [SerializeField] private TMP_Text continueInfo;

        [Header("버튼")]
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button easyButton;
        [SerializeField] private Button normalButton;
        [SerializeField] private Button hardButton;
        [SerializeField] private Button backButton;

        [Header("연출")]
        [SerializeField, Min(0.1f)] private float fadeOutTime = 1.2f;

        // 결과창 "다시 하기" 는 타이틀을 건너뛴다
        public static bool SkipOnce;

        public bool Started { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => SkipOnce = false;

        private void Awake()
        {
            if (newGameButton != null) newGameButton.onClick.AddListener(() => ShowDifficulty(true));
            if (continueButton != null) continueButton.onClick.AddListener(Continue);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            if (easyButton != null) easyButton.onClick.AddListener(() => Begin(DifficultyLevel.Easy));
            if (normalButton != null) normalButton.onClick.AddListener(() => Begin(DifficultyLevel.Normal));
            if (hardButton != null) hardButton.onClick.AddListener(() => Begin(DifficultyLevel.Hard));
            if (backButton != null) backButton.onClick.AddListener(() => ShowDifficulty(false));
        }

        private void Start()
        {
            if (SaveSystem.HasPendingLoad || SkipOnce)
            {
                SkipOnce = false;
                Started = true;
                root.gameObject.SetActive(false);
                return;
            }

            root.gameObject.SetActive(true);
            root.alpha = 1f;
            ShowDifficulty(false);
            Time.timeScale = 0f;
            if (player != null) player.PushUIBlock();
            Fx.RequestMusic(MusicMood.Title);

            bool has = SaveSystem.HasSave;
            if (continueButton != null) continueButton.interactable = has;
            if (continueInfo != null)
            {
                var data = has ? SaveSystem.ReadFile() : null;
                continueInfo.text = data != null ? $"저장: {data.savedAt}  ({Difficulty.Korean((DifficultyLevel)data.difficulty)})" : "저장 파일 없음";
            }
        }

        private void ShowDifficulty(bool show)
        {
            if (mainPanel != null) mainPanel.SetActive(!show);
            if (difficultyPanel != null) difficultyPanel.SetActive(show);
        }

        private void Begin(DifficultyLevel level)
        {
            if (Started) return;
            Difficulty.Current = level;
            GameEvents.Message($"난이도: {Difficulty.Korean(level)} - {Difficulty.Description(level)}");
            StartCoroutine(FadeOutRoutine());
        }

        private IEnumerator FadeOutRoutine()
        {
            root.interactable = false;
            Fx.RequestMusic(MusicMood.None);
            for (float t = 0f; t < fadeOutTime; t += Time.unscaledDeltaTime)
            {
                root.alpha = 1f - t / fadeOutTime;
                yield return null;
            }
            root.gameObject.SetActive(false);
            if (player != null) player.PopUIBlock();
            Started = true; // CharacterCreation 이 이어서 시간 정지 + 직업 선택을 띄운다
        }

        private void Continue()
        {
            if (!SaveSystem.HasSave) return;
            if (player != null) player.PopUIBlock();
            SaveSystem.LoadAndReload();
        }

        private void OpenSettings()
        {
            if (settings == null) return;
            if (mainPanel != null) mainPanel.SetActive(false);
            settings.Open(() => { if (mainPanel != null) mainPanel.SetActive(true); });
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
