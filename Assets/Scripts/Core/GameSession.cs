using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 실제 경과 시간, 위협 단계(10분마다 상승), 통계, 종료 처리와 등급 계산.
    /// 다른 시스템은 GameEvents 로만 종료를 요청한다.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext player;
        [SerializeField] private GameClock clock;
        [Tooltip("대피소에 가져가면 점수가 붙는 백신 아이템")]
        [SerializeField] private ItemData vaccineItem;

        [Header("위협 단계")]
        [Tooltip("이 시간(초)마다 위협 단계가 1 오른다. 기획: 10분")]
        [SerializeField, Min(10f)] private float threatInterval = 600f;
        [SerializeField, Range(1, 10)] private int maxThreatLevel = 4;

        [Header("등급 가중치 (합 1)")]
        [SerializeField, Range(0f, 1f)] private float timeWeight = 0.4f;
        [SerializeField, Range(0f, 1f)] private float itemWeight = 0.2f;
        [SerializeField, Range(0f, 1f)] private float vaccineWeight = 0.25f;
        [SerializeField, Range(0f, 1f)] private float killWeight = 0.15f;

        [Header("등급 기준값")]
        [Tooltip("개방 시간이 한 번 지날 때마다 시간 점수 감소")]
        [SerializeField, Range(0f, 50f)] private float timePenaltyPerWindow = 20f;
        [Tooltip("이 아이템 가치 합계면 아이템 점수 100")]
        [SerializeField, Min(1)] private int itemValueForFullScore = 60;
        [Tooltip("이 처치 점수(적 xpReward 합계)면 처치 점수 100")]
        [SerializeField, Min(1)] private int killPointsForFullScore = 300;

        [Header("목표 안내")]
        [SerializeField, TextArea] private string defaultObjective = "목표: 대피소로 탈출하라. 백신을 가져가면 최고 등급";

        public float ElapsedTime { get; private set; }
        public float ElapsedMinutes => ElapsedTime / 60f;
        public int ThreatLevel { get; private set; }
        public bool IsOver { get; private set; }
        public GameClock Clock => clock;

        public int ZombieKills { get; private set; }
        public int HumanKills { get; private set; }
        public int ItemsLooted { get; private set; }
        public int KillPoints { get; private set; }

        private void OnEnable()
        {
            GameEvents.EnemyKilled += HandleEnemyKilled;
            GameEvents.ItemLooted += HandleItemLooted;
            GameEvents.GameEndRequested += EndGame;
        }

        private void OnDisable()
        {
            GameEvents.EnemyKilled -= HandleEnemyKilled;
            GameEvents.ItemLooted -= HandleItemLooted;
            GameEvents.GameEndRequested -= EndGame;
        }

        private void Start()
        {
            Time.timeScale = 1f;
            GameEvents.RaiseObjective(defaultObjective);
        }

        private void Update()
        {
            if (IsOver) return;
            ElapsedTime += Time.deltaTime; // 선택지 패널로 timeScale=0 이면 시간도 멈춘다

            int level = Mathf.Min(maxThreatLevel, Mathf.FloorToInt(ElapsedTime / (threatInterval * Difficulty.ThreatInterval)));
            if (level == ThreatLevel) return;
            ThreatLevel = level;
            GameEvents.RaiseThreatLevelChanged(level);
            GameEvents.Message($"위협 단계 {level} - 더 강한 좀비가 나타나기 시작했다");
        }

        // 플레이어가 직접 처치한 것만 통계에 넣는다
        private void HandleEnemyKilled(EnemyData data, bool byPlayer)
        {
            if (data == null || !byPlayer) return;
            if (data.IsHuman) HumanKills++;
            else ZombieKills++;
            KillPoints += data.XpReward;
        }

        private void HandleItemLooted(ItemData item, int count) => ItemsLooted += count;

        public void EndGame(GameEndReason reason)
        {
            if (IsOver) return;
            IsOver = true;

            var r = new GameResult
            {
                reason = reason,
                clearTime = ElapsedTime,
                gameTimeText = clock != null ? clock.TimeText : "",
                zombieKills = ZombieKills,
                humanKills = HumanKills,
                itemsLooted = ItemsLooted,
                level = player != null && player.Progression != null ? player.Progression.Level : 1,
                grade = "-"
            };

            if (reason == GameEndReason.Escaped) CalculateGrade(ref r);

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameEvents.RaiseGameEnded(r);
        }

        private void CalculateGrade(ref GameResult r)
        {
            var inv = player != null ? player.Inventory : null;

            r.windowIndex = clock != null ? clock.CurrentWindowIndex() : 0;
            r.hasVaccine = inv != null && vaccineItem != null && inv.Count(vaccineItem) > 0;
            r.carriedValue = inv != null ? inv.TotalScoreValue() : 0;

            r.timeScore = Mathf.Clamp(100f - r.windowIndex * timePenaltyPerWindow, 0f, 100f);
            r.itemScore = Mathf.Clamp01((float)r.carriedValue / itemValueForFullScore) * 100f;
            r.vaccineScore = r.hasVaccine ? 100f : 0f;
            r.killScore = Mathf.Clamp01((float)KillPoints / killPointsForFullScore) * 100f;

            r.totalScore = r.timeScore * timeWeight + r.itemScore * itemWeight
                         + r.vaccineScore * vaccineWeight + r.killScore * killWeight;

            r.grade = r.totalScore >= 90f ? "S"
                    : r.totalScore >= 75f ? "A"
                    : r.totalScore >= 60f ? "B"
                    : r.totalScore >= 40f ? "C" : "D";
        }

        [ContextMenu("디버그: 10분 경과 (위협 +1)")]
        private void DebugSkipThreat() => ElapsedTime += threatInterval;

        [ContextMenu("디버그: 탈출 성공 처리")]
        private void DebugEscape() => EndGame(GameEndReason.Escaped);

        #region 저장

        public void Capture(SessionSave s)
        {
            s.elapsed = ElapsedTime;
            s.zombieKills = ZombieKills;
            s.humanKills = HumanKills;
            s.itemsLooted = ItemsLooted;
            s.killPoints = KillPoints;
        }

        public void Restore(SessionSave s)
        {
            if (s == null) return;
            ElapsedTime = s.elapsed;
            ZombieKills = s.zombieKills;
            HumanKills = s.humanKills;
            ItemsLooted = s.itemsLooted;
            KillPoints = s.killPoints;
            // 단계 메시지가 다시 뜨지 않도록 현재 단계로 맞춘다
            ThreatLevel = Mathf.Min(maxThreatLevel, Mathf.FloorToInt(ElapsedTime / (threatInterval * Difficulty.ThreatInterval)));
            GameEvents.RaiseThreatLevelChanged(ThreatLevel);
        }

        #endregion
    }
}
