using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 배경음 / 환경음 / 심장박동.
    /// 분위기 판단: 강제 요청(타이틀, 엔딩) > 전투(근처에서 나를 쫓는 적) > 밤 > 낮 탐험.
    /// 두 AudioSource 를 교차 페이드해서 곡을 바꾼다.
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        [SerializeField] private AudioLibrary library;
        [SerializeField] private PlayerContext player;

        [Header("판단")]
        [Tooltip("이 거리 안에서 나를 쫓는 적이 있으면 전투 음악")]
        [SerializeField, Min(5f)] private float combatRadius = 22f;
        [Tooltip("전투가 끝난 뒤 이 시간(초) 동안은 전투 음악 유지")]
        [SerializeField, Min(0f)] private float combatHold = 5f;
        [SerializeField, Min(0.1f)] private float fadeTime = 2f;

        [Header("심장박동")]
        [SerializeField, Range(0f, 1f)] private float heartbeatHealthRatio = 0.3f;

        private AudioSource a, b, ambience;
        private AudioSource active;
        private MusicMood current = MusicMood.None;
        private MusicMood forced = MusicMood.None;
        private float lastCombatTime = -100f;
        private float nextCheck;
        private float nextHeartbeat;
        private float targetVolume;

        private void Awake()
        {
            a = CreateSource("Music_A");
            b = CreateSource("Music_B");
            ambience = CreateSource("Ambience");
            active = a;
        }

        private AudioSource CreateSource(string n)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.ignoreListenerPause = true;
            return s;
        }

        private void OnEnable()
        {
            Fx.MusicRequested += HandleForced;
            GameEvents.GameEnded += HandleEnded;
        }

        private void OnDisable()
        {
            Fx.MusicRequested -= HandleForced;
            GameEvents.GameEnded -= HandleEnded;
        }

        private void Start()
        {
            if (library != null && library.Ambience != null)
            {
                ambience.clip = library.Ambience;
                ambience.Play();
            }
        }

        private void HandleForced(MusicMood mood) => forced = mood;
        private void HandleEnded(GameResult r) => forced = MusicMood.Ending;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float musicVol = GameSettings.MusicVolume;

            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.5f;
                var mood = Decide();
                if (mood != current) Switch(mood);
            }

            // 교차 페이드
            var other = active == a ? b : a;
            float step = dt / fadeTime;
            active.volume = Mathf.MoveTowards(active.volume, targetVolume * musicVol, step);
            other.volume = Mathf.MoveTowards(other.volume, 0f, step);
            if (other.volume <= 0f && other.isPlaying) other.Stop();

            if (library != null)
            {
                bool quiet = forced == MusicMood.Title || forced == MusicMood.Ending;
                ambience.volume = quiet ? 0f : library.AmbienceVolume * GameSettings.SfxVolume;
            }

            UpdateHeartbeat();
        }

        private MusicMood Decide()
        {
            if (forced != MusicMood.None) return forced;
            if (player != null && IsInCombat()) lastCombatTime = Time.time;
            if (Time.time - lastCombatTime < combatHold) return MusicMood.Combat;
            return WorldState.IsNight ? MusicMood.Night : MusicMood.Explore;
        }

        private bool IsInCombat()
        {
            float sqr = combatRadius * combatRadius;
            Vector3 p = player.transform.position;
            var list = EnemyController.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e.IsDead || !e.IsChasing || !e.TargetIsPlayer || !e.IsHostile) continue;
                if ((e.transform.position - p).sqrMagnitude <= sqr) return true;
            }
            return false;
        }

        private void Switch(MusicMood mood)
        {
            current = mood;
            var entry = library != null ? library.GetMusic(mood) : null;
            active = active == a ? b : a;
            if (entry == null || entry.clip == null)
            {
                targetVolume = 0f;
                return;
            }
            active.clip = entry.clip;
            active.loop = mood != MusicMood.Ending;
            active.volume = 0f;
            active.Play();
            targetVolume = entry.volume;
        }

        /// <summary>타이틀 화면이 끝나면 강제 분위기를 해제 (TitleMenuUI 호출)</summary>
        public void ClearForced() => forced = MusicMood.None;

        private void UpdateHeartbeat()
        {
            if (player == null || Time.timeScale <= 0f || player.Stats.IsDead) return;
            float ratio = player.Stats.Health / player.Stats.MaxHealth;
            bool fear = player.Conditions.IsFeared;
            if (ratio > heartbeatHealthRatio && !fear) return;
            if (Time.time < nextHeartbeat) return;
            // 체력이 낮을수록 빠르게
            nextHeartbeat = Time.time + Mathf.Lerp(0.55f, 1.1f, ratio / Mathf.Max(0.01f, heartbeatHealthRatio));
            Fx.Play2D(SoundId.Heartbeat, fear && ratio > heartbeatHealthRatio ? 0.5f : 0.9f);
        }
    }
}
