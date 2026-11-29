using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 타이틀 화면: 새 게임(난이도 선택) / 이어하기 / 설정 / 종료.
    /// 타이틀이 떠 있는 동안 시간 정지. 새 게임을 고르면 CharacterCreation 이 이어서 진행한다.
    /// 불러오기로 씬이 다시 로드된 경우(SaveSystem.HasPendingLoad)에는 바로 건너뛴다.
    /// 키보드: [Enter] 새 게임 -> [1][2][3] 난이도, [Esc] 뒤로
    /// 타이틀 화면 오브젝트를 꺼 두면 타이틀 없이 바로 시작한다.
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

        private bool blockPushed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => SkipOnce = false;

        private void Awake()
        {
            EnsureUIInput();
            if (newGameButton != null) newGameButton.onClick.AddListener(() => ShowDifficulty(true));
            if (continueButton != null) continueButton.onClick.AddListener(Continue);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            if (easyButton != null) easyButton.onClick.AddListener(() => Begin(DifficultyLevel.Easy));
            if (normalButton != null) normalButton.onClick.AddListener(() => Begin(DifficultyLevel.Normal));
            if (hardButton != null) hardButton.onClick.AddListener(() => Begin(DifficultyLevel.Hard));
            if (backButton != null) backButton.onClick.AddListener(() => ShowDifficulty(false));
        }

        /// <summary>마우스 클릭에 필요한 GraphicRaycaster / EventSystem 이 없으면 만든다 (예전 씬 호환)</summary>
        private void EnsureUIInput()
        {
            var canvas = root != null ? root.GetComponentInParent<Canvas>() : GetComponentInParent<Canvas>();
            if (canvas != null && canvas.GetComponent<GraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        private void Start()
        {
            // 불러오기 / 다시 하기 / 타이틀 화면을 꺼 둔 경우 -> 바로 시작
            if (SaveSystem.HasPendingLoad || SkipOnce || root == null || !root.gameObject.activeSelf)
            {
                SkipOnce = false;
                Started = true;
                if (root != null) root.gameObject.SetActive(false);
                return;
            }

            root.alpha = 1f;
            root.interactable = true;
            root.blocksRaycasts = true;
            ShowDifficulty(false);
            Time.timeScale = 0f;
            if (player != null)
            {
                player.PushUIBlock();
                blockPushed = true;
            }
            Fx.RequestMusic(MusicMood.Title);

            bool has = SaveSystem.HasSave;
            if (continueButton != null) continueButton.interactable = has;
            if (continueInfo != null)
            {
                var data = has ? SaveSystem.ReadFile() : null;
                continueInfo.text = data != null ? $"저장: {data.savedAt}  ({Difficulty.Korean((DifficultyLevel)data.difficulty)})" : "저장 파일 없음";
            }
        }

        private void Update()
        {
            if (Started) return;

            // 플레이 중에 타이틀 오브젝트를 꺼 버린 경우에도 게임이 멈춘 채로 남지 않게
            if (root == null || !root.gameObject.activeInHierarchy)
            {
                Finish();
                return;
            }

            var kb = Keyboard.current;
            if (kb == null || (settings != null && settings.IsOpen)) return;
            bool diff = difficultyPanel != null && difficultyPanel.activeSelf;
            if (!diff)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) ShowDifficulty(true);
                return;
            }
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Begin(DifficultyLevel.Easy);
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Begin(DifficultyLevel.Normal);
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Begin(DifficultyLevel.Hard);
            else if (kb.escapeKey.wasPressedThisFrame) ShowDifficulty(false);
        }

        // 타이틀 종료: 입력 차단 해제 (시간 정지 해제는 이어지는 CharacterCreation 이 담당)
        private void Finish()
        {
            if (Started) return;
            Started = true;
            if (blockPushed && player != null) player.PopUIBlock();
            blockPushed = false;
            Fx.RequestMusic(MusicMood.None);
        }

        private void ShowDifficulty(bool show)
        {
            if (mainPanel != null) mainPanel.SetActive(!show);
            if (difficultyPanel != null) difficultyPanel.SetActive(show);
        }

        private bool beginning;

        private void Begin(DifficultyLevel level)
        {
            if (Started || beginning) return;
            beginning = true;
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
            Finish(); // CharacterCreation 이 이어서 시간 정지 + 직업 선택을 띄운다
            root.gameObject.SetActive(false);
        }

        private void Continue()
        {
            if (!SaveSystem.HasSave) return;
            Finish();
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
