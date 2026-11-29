using System.Collections;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 효과음 재생. Fx.Play / Fx.Play2D / Fx.PlayLoop 요청을 받아 AudioSource 풀로 재생한다 (런타임 할당 없음).
    /// 볼륨: 설정(주 음량 x 효과음) x 라이브러리 볼륨 x 요청 볼륨
    /// 게임 이벤트(주사위, 위협 단계, 선택지 등)에도 직접 반응한다.
    /// </summary>
    public class AudioService : MonoBehaviour
    {
        [SerializeField] private AudioLibrary library;
        [SerializeField, Range(4, 64)] private int poolSize = 24;
        [Tooltip("같은 소리를 이 간격(초)보다 자주 재생하지 않음")]
        [SerializeField, Range(0f, 0.2f)] private float sameSoundInterval = 0.04f;

        private AudioSource[] pool;
        private AudioSource source2D;
        private float[] lastPlay;
        private int next;

        private void Awake()
        {
            pool = new AudioSource[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject("SFX_" + i);
                go.transform.SetParent(transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 1f;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 1.5f;
                a.dopplerLevel = 0f;
                pool[i] = a;
            }
            source2D = gameObject.AddComponent<AudioSource>();
            source2D.playOnAwake = false;
            source2D.spatialBlend = 0f;
            source2D.ignoreListenerPause = true; // 일시정지 메뉴에서도 버튼 소리는 들리게
            lastPlay = new float[System.Enum.GetValues(typeof(SoundId)).Length];
            ApplyMaster();
        }

        private void OnEnable()
        {
            Fx.SoundAt += PlayAt;
            Fx.Sound2D += Play2D;
            Fx.LoopAt += PlayLoop;
            GameSettings.Changed += ApplyMaster;
            GameEvents.DiceRolled += HandleDice;
            GameEvents.ThreatLevelChanged += HandleThreat;
            GameEvents.ChoiceRequested += HandleChoice;
            GameEvents.NightChanged += HandleNight;
        }

        private void OnDisable()
        {
            Fx.SoundAt -= PlayAt;
            Fx.Sound2D -= Play2D;
            Fx.LoopAt -= PlayLoop;
            GameSettings.Changed -= ApplyMaster;
            GameEvents.DiceRolled -= HandleDice;
            GameEvents.ThreatLevelChanged -= HandleThreat;
            GameEvents.ChoiceRequested -= HandleChoice;
            GameEvents.NightChanged -= HandleNight;
        }

        private static void ApplyMaster() => AudioListener.volume = GameSettings.MasterVolume;

        private bool Throttled(SoundId id)
        {
            int i = (int)id;
            if (i < 0 || i >= lastPlay.Length) return false;
            if (Time.unscaledTime - lastPlay[i] < sameSoundInterval) return true;
            lastPlay[i] = Time.unscaledTime;
            return false;
        }

        private AudioClip Pick(SoundEntry e) =>
            e.clips == null || e.clips.Length == 0 ? null : e.clips[Random.Range(0, e.clips.Length)];

        private void PlayAt(SoundId id, Vector3 position, float volume)
        {
            if (library == null || Throttled(id)) return;
            var e = library.Get(id);
            var clip = e != null ? Pick(e) : null;
            if (clip == null) return;

            var a = pool[next];
            next = (next + 1) % pool.Length;
            a.Stop();
            a.loop = false;
            a.transform.position = position;
            a.clip = clip;
            a.maxDistance = e.maxDistance;
            a.pitch = Random.Range(e.pitch.x, e.pitch.y);
            a.volume = e.volume * volume * GameSettings.SfxVolume;
            a.Play();
        }

        private void Play2D(SoundId id, float volume)
        {
            if (library == null || Throttled(id)) return;
            var e = library.Get(id);
            var clip = e != null ? Pick(e) : null;
            if (clip == null) return;
            source2D.pitch = 1f;
            source2D.PlayOneShot(clip, e.volume * volume * GameSettings.SfxVolume);
        }

        private void PlayLoop(SoundId id, Vector3 position, float duration)
        {
            if (library == null) return;
            var e = library.Get(id);
            var clip = e != null ? Pick(e) : null;
            if (clip == null) return;

            var a = pool[next];
            next = (next + 1) % pool.Length;
            a.Stop();
            a.transform.position = position;
            a.clip = clip;
            a.loop = true;
            a.maxDistance = e.maxDistance;
            a.pitch = 1f;
            float vol = e.volume * GameSettings.SfxVolume;
            a.volume = vol;
            a.Play();
            StartCoroutine(StopLoopAfter(a, clip, duration, vol));
        }

        private static IEnumerator StopLoopAfter(AudioSource a, AudioClip clip, float duration, float vol)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, duration - 0.5f));
            // 같은 소스가 다른 소리로 재사용되었으면 건드리지 않는다
            for (float t = 0f; t < 0.5f && a.clip == clip; t += Time.deltaTime)
            {
                a.volume = vol * (1f - t / 0.5f);
                yield return null;
            }
            if (a.clip == clip)
            {
                a.Stop();
                a.loop = false;
            }
        }

        #region 게임 이벤트 반응

        private void HandleDice(DiceResult r) => Play2D(SoundId.DiceRoll, 0.8f);

        private void HandleThreat(int level)
        {
            if (level <= 0) return;
            Play2D(SoundId.Siren, 0.6f);
            Play2D(SoundId.DistantScream, 0.5f);
        }

        private void HandleChoice(ChoiceRequest req) => Play2D(SoundId.UIOpen, 0.6f);

        private void HandleNight(bool night)
        {
            if (night) Play2D(SoundId.DistantScream, 0.4f);
        }

        #endregion
    }
}
