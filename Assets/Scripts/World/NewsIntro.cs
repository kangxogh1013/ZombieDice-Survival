using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ZombieDice
{
    /// <summary>
    /// 시작 연출: 캐릭터 생성 후 TV 뉴스 자막 + 바깥 소리 -> 공포 판정.
    /// 끝까지 본 줄만 수첩에 기록된다 ([Enter] 로 건너뛰면 이후 내용은 기록되지 않음).
    /// 대피소 위치(도로 이름)와 개방 시간은 뉴스로만 알려 준다.
    /// </summary>
    public class NewsIntro : MonoBehaviour
    {
        [Serializable]
        public class IntroLine
        {
            [TextArea] public string text;
            [Min(0.5f)] public float duration = 3f;
            [Tooltip("끝까지 보면 수첩에 기록할 내용 (비우면 기록 안 함)")]
            [TextArea] public string journalNote;
            public AudioClip clip;
        }

        [SerializeField] private PlayerContext player;
        [SerializeField] private CharacterCreation characterCreation;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private bool lockMovement = true;
        [SerializeField] private List<IntroLine> lines = new List<IntroLine>();
        [SerializeField, TextArea] private string objectiveAfterIntro = "목표: 집 안을 뒤져 무기와 물자를 챙겨라 [Tab] 인벤토리 [B] 제작";

        private IEnumerator Start()
        {
            if (player == null || SaveSystem.HasPendingLoad) yield break;
            yield return null;

            // 캐릭터 생성이 끝날 때까지 대기
            while (characterCreation != null && !characterCreation.IsDone) yield return null;

            if (lockMovement) player.Motor.InputLocked = true;
            Fx.Play2D(SoundId.NewsJingle, 0.7f);
            Fx.Play2D(SoundId.TvStatic, 0.25f);

            bool skipped = false;
            for (int i = 0; i < lines.Count && !skipped; i++)
            {
                var line = lines[i];
                GameEvents.RaiseSubtitle(line.text + "\n<size=60%>[Enter] 건너뛰기</size>");
                if (audioSource != null && line.clip != null) audioSource.PlayOneShot(line.clip);
                else if (i > 0) Fx.Play2D(SoundId.RadioStatic, 0.15f);

                float end = Time.time + line.duration;
                while (Time.time < end)
                {
                    var kb = Keyboard.current;
                    if (kb != null && kb.enterKey.wasPressedThisFrame)
                    {
                        skipped = true;
                        break;
                    }
                    yield return null;
                }

                // 끝까지 본 줄만 기록
                if (!skipped && !string.IsNullOrEmpty(line.journalNote) && player.Journal != null)
                    player.Journal.AddNote($"[뉴스] {line.journalNote}", false);
            }

            GameEvents.RaiseSubtitle(null);
            player.Motor.InputLocked = false;
            if (!skipped) GameEvents.Message("뉴스 내용을 수첩에 적어 두었다 [J]");

            // 바깥에서 비명과 사이렌 -> 공포
            Fx.Play2D(SoundId.DistantScream, 0.9f);
            Fx.Play2D(SoundId.Siren, 0.6f);
            Fx.Shake(0.3f, 0.5f);
            player.Conditions.TriggerFear("갑작스러운 아비규환");
            GameEvents.RaiseObjective(objectiveAfterIntro);
        }
    }
}
