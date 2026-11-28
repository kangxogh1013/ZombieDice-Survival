using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 적 AI 등 여러 시스템이 읽는 전역 월드 상태 (데이터만 보관, 로직 없음)
    /// </summary>
    public static class WorldState
    {
        public static bool IsNight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => IsNight = false;
    }

    /// <summary>
    /// 게임 내 시계. 기본: 게임 1시간 = 실제 60초 (하루 = 실제 24분).
    /// 낮/밤 전환, 태양 조명, 대피소 개방 시간(06시, 18시부터 3시간)을 관리.
    /// </summary>
    public class GameClock : MonoBehaviour
    {
        [Header("시간")]
        [Tooltip("게임 시작 시각 (0~23)")]
        [SerializeField, Range(0f, 23f)] private float startHour = 8f;
        [Tooltip("게임 1시간이 실제 몇 초인지")]
        [SerializeField, Min(1f)] private float realSecondsPerGameHour = 60f;

        [Header("낮 / 밤")]
        [SerializeField, Range(0f, 12f)] private float dawnHour = 6f;
        [SerializeField, Range(12f, 24f)] private float duskHour = 19f;

        [Header("대피소 개방")]
        [Tooltip("문이 열리는 시각들")]
        [SerializeField] private float[] shelterOpenHours = { 6f, 18f };
        [Tooltip("열려 있는 시간 (게임 시간). 3 = 실제 3분")]
        [SerializeField, Min(0.5f)] private float shelterOpenDuration = 3f;

        [Header("조명")]
        [SerializeField] private Light sun;
        [SerializeField, Range(0f, 2f)] private float dayIntensity = 1f;
        [SerializeField, Range(0f, 1f)] private float nightIntensity = 0.06f;
        [SerializeField] private Color dayAmbient = new Color(0.55f, 0.57f, 0.6f);
        [SerializeField] private Color nightAmbient = new Color(0.05f, 0.06f, 0.1f);

        private float elapsedHours;   // 시작 이후 흐른 게임 시간
        private bool lastNight;

        // 게임 시작 날 0시 기준 절대 시간
        public float AbsoluteHours => startHour + elapsedHours;
        public int Day => Mathf.FloorToInt(AbsoluteHours / 24f) + 1;
        public float HourOfDay => AbsoluteHours % 24f;
        public bool IsNight => HourOfDay < dawnHour || HourOfDay >= duskHour;
        public float ShelterOpenDuration => shelterOpenDuration;

        private void Start()
        {
            lastNight = IsNight;
            WorldState.IsNight = lastNight;
            ApplyLighting();
        }

        private void Update()
        {
            elapsedHours += Time.deltaTime / realSecondsPerGameHour;
            ApplyLighting();

            bool night = IsNight;
            if (night == lastNight) return;
            lastNight = night;
            WorldState.IsNight = night;
            GameEvents.RaiseNightChanged(night);
            GameEvents.Message(night ? "밤이 되었다. 좀비의 눈은 어두워지고 귀는 예민해진다" : "날이 밝았다");
        }

        private void ApplyLighting()
        {
            if (sun == null) return;

            float h = HourOfDay;
            float angle = (h / 24f) * 360f - 90f; // 6시 = 지평선, 12시 = 정오
            sun.transform.rotation = Quaternion.Euler(angle, -30f, 0f);

            // 해가 떠 있는 정도 0~1
            float daylight = Mathf.Clamp01(Mathf.Sin((h - dawnHour) / (duskHour - dawnHour) * Mathf.PI));
            if (IsNight) daylight = 0f;
            sun.intensity = Mathf.Lerp(nightIntensity, dayIntensity, daylight);
            RenderSettings.ambientLight = Color.Lerp(nightAmbient, dayAmbient, daylight);
        }

        public string TimeText
        {
            get
            {
                float h = HourOfDay;
                int hh = Mathf.FloorToInt(h);
                int mm = Mathf.FloorToInt((h - hh) * 60f);
                return $"{Day}일차 {hh:00}:{mm:00}";
            }
        }

        public bool IsShelterOpen
        {
            get
            {
                float h = HourOfDay;
                foreach (var open in shelterOpenHours)
                    if (h >= open && h < open + shelterOpenDuration) return true;
                return false;
            }
        }

        /// <summary>다음 개방 시각 문자열</summary>
        public string NextShelterOpenText()
        {
            float now = AbsoluteHours;
            float best = float.MaxValue;
            for (int day = Day - 1; day <= Day; day++)
                foreach (var open in shelterOpenHours)
                {
                    float t = day * 24f + open;
                    if (t > now && t < best) best = t;
                }
            if (best == float.MaxValue) return "알 수 없음";
            int d = Mathf.FloorToInt(best / 24f) + 1;
            return $"{d}일차 {Mathf.FloorToInt(best % 24f):00}:00";
        }

        /// <summary>시작 이후 지금 열려 있는(또는 마지막으로 열렸던) 개방 시간의 순번. 0 = 첫 개방</summary>
        public int CurrentWindowIndex()
        {
            float now = AbsoluteHours;
            int count = 0;
            for (int day = 0; day <= Day; day++)
                foreach (var open in shelterOpenHours)
                {
                    float t = day * 24f + open;
                    if (t >= startHour && t <= now) count++;
                }
            return Mathf.Max(0, count - 1);
        }

        [ContextMenu("디버그: 1시간 진행")]
        private void DebugAddHour() => elapsedHours += 1f;

        [ContextMenu("디버그: 다음 대피소 개방 직전으로")]
        private void DebugToShelter()
        {
            float now = AbsoluteHours;
            for (int day = Day - 1; day <= Day; day++)
                foreach (var open in shelterOpenHours)
                {
                    float t = day * 24f + open;
                    if (t > now)
                    {
                        elapsedHours += t - now - 0.05f;
                        return;
                    }
                }
        }
    }
}
