using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 결과창: 등급(탈출 시), 점수 내역, 클리어 시간, 처치 수, 파밍 수, 백신 여부. [R] 재시작.
    /// </summary>
    public class ResultsUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button titleButton;
        [SerializeField] private Button loadButton;
        [Tooltip("결과창이 뜨기까지 대기 (사망 화면 연출 시간, 실제 초)")]
        [SerializeField, Range(0f, 5f)] private float showDelay = 1.5f;

        private bool shown;

        private void Awake()
        {
            if (panel != null) panel.SetActive(false);
            if (retryButton != null) retryButton.onClick.AddListener(Retry);
            if (titleButton != null) titleButton.onClick.AddListener(ToTitle);
            if (loadButton != null) loadButton.onClick.AddListener(() => SaveSystem.LoadAndReload());
        }

        private void OnEnable() => GameEvents.GameEnded += Show;
        private void OnDisable() => GameEvents.GameEnded -= Show;

        private void Show(GameResult r) => StartCoroutine(ShowRoutine(r));

        private System.Collections.IEnumerator ShowRoutine(GameResult r)
        {
            float end = Time.unscaledTime + showDelay;
            while (Time.unscaledTime < end) yield return null;
            shown = true;
            panel.SetActive(true);
            if (loadButton != null) loadButton.interactable = SaveSystem.HasSave;

            bool escaped = r.reason == GameEndReason.Escaped;
            titleText.text = escaped
                ? (r.hasVaccine ? $"백신과 함께 탈출 - 인류의 희망   등급 {r.grade}" : $"대피소 도착 - 탈출 성공   등급 {r.grade}")
                : (r.reason == GameEndReason.Infected ? "감염되어 좀비가 되었다" : "사망");
            titleText.color = escaped ? new Color(0.5f, 1f, 0.55f) : new Color(1f, 0.4f, 0.35f);

            int t = Mathf.FloorToInt(r.clearTime);
            string body =
                $"{(escaped ? "클리어 시간" : "생존 시간")}   {t / 60:00}:{t % 60:00}   (게임 내 {r.gameTimeText})\n" +
                $"레벨   {r.level}\n" +
                $"좀비 처치   {r.zombieKills}     사람 처치   {r.humanKills}\n" +
                $"파밍한 아이템   {r.itemsLooted}\n";

            if (escaped)
            {
                body +=
                    $"\n<size=80%>시간 {r.timeScore:0} (개방 {r.windowIndex + 1}번째에 탈출) x 40%\n" +
                    $"아이템 {r.itemScore:0} (가치 {r.carriedValue}) x 20%\n" +
                    $"백신 {r.vaccineScore:0} ({(r.hasVaccine ? "보유" : "없음")}) x 25%\n" +
                    $"처치 {r.killScore:0} x 15%\n" +
                    $"총점 {r.totalScore:0}</size>\n";
            }

            body += "\n<size=70%>[R] 다시 시작</size>";
            bodyText.text = body;
        }

        private void Update()
        {
            if (!shown) return;
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame) Retry();
        }

        private static void Retry()
        {
            TitleMenuUI.SkipOnce = true; // 타이틀 없이 바로 캐릭터 생성
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private static void ToTitle()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
