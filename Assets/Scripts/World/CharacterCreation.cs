using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 게임 시작 시 스탯 결정.
    /// - 직업 선택: 스탯 합계 25 고정 + 시작 아이템
    /// - 주사위: 스탯마다 1d6 + 2 (3~8), 시작 아이템 없음. 합계가 minTotal 미만이면 자동 재굴림.
    ///           결과를 본 뒤 스탯 하나를 1회 다시 굴릴 수 있다.
    /// 진행하는 동안 게임 시간은 멈춘다.
    /// </summary>
    public class CharacterCreation : MonoBehaviour
    {
        [Serializable]
        public class JobDefinition
        {
            public string jobName = "회사원";
            [Tooltip("힘, 지구력, 민첩, 정신력, 손재주")]
            public int[] stats = { 5, 5, 5, 5, 5 };
            public List<ItemStack> startItems = new List<ItemStack>();
        }

        [SerializeField] private PlayerContext player;
        [Tooltip("타이틀 화면이 끝날 때까지 대기")]
        [SerializeField] private TitleMenuUI titleMenu;
        [SerializeField] private List<JobDefinition> jobs = new List<JobDefinition>();

        [Header("주사위 방식")]
        [SerializeField, Range(0, 4)] private int diceBonus = 2;
        [Tooltip("합계가 이 값 미만이면 전부 다시 굴림")]
        [SerializeField, Range(5, 30)] private int minTotal = 20;
        [Tooltip("스탯 하나 굴릴 때마다 보여 주는 시간(실제 초)")]
        [SerializeField, Range(0.3f, 3f)] private float rollShowTime = 1.4f;

        private readonly StringBuilder sb = new StringBuilder(128);
        private float savedTimeScale = 1f;

        public bool IsDone { get; private set; }

        private IEnumerator Start()
        {
            yield return null; // UI 초기화 대기
            if (player == null || SaveSystem.HasPendingLoad)
            {
                IsDone = true; // 불러오기: 저장된 스탯을 쓰므로 생략
                yield break;
            }
            while (titleMenu != null && titleMenu.isActiveAndEnabled && !titleMenu.Started) yield return null;

            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f; // 캐릭터 생성 동안 시간 정지
            player.Motor.InputLocked = true;
            ShowStartMenu();
        }

        private void ShowStartMenu()
        {
            var req = new ChoiceRequest
            {
                title = "생존자 선택",
                body = "직업: 스탯 합계 25 + 시작 아이템\n주사위: 스탯마다 1d6+2 (3~8), 아이템 없음, 한 번 다시 굴리기 가능\n(힘 / 지구력 / 민첩 / 정신력 / 손재주)"
            };

            foreach (var job in jobs)
            {
                var j = job; // 클로저 캡처용
                req.options.Add(new ChoiceOption($"{j.jobName}  {StatLine(j.stats)}{ItemLine(j.startItems)}", () => ApplyJob(j)));
            }
            req.options.Add(new ChoiceOption("주사위로 스탯 정하기", () => StartCoroutine(RollAllRoutine())));
            GameEvents.RequestChoice(req);
        }

        private string StatLine(int[] s)
        {
            sb.Clear();
            for (int i = 0; i < PlayerProgression.StatCount && i < s.Length; i++)
            {
                if (i > 0) sb.Append(" / ");
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        private static string ItemLine(List<ItemStack> items)
        {
            var s = new StringBuilder();
            foreach (var it in items)
            {
                if (it == null || it.item == null) continue;
                s.Append(s.Length == 0 ? "  - " : ", ").Append(it.item.DisplayName);
                if (it.count > 1) s.Append(" x").Append(it.count);
            }
            return s.ToString();
        }

        private void ApplyJob(JobDefinition job)
        {
            player.Progression.SetStats(job.stats);
            foreach (var it in job.startItems)
                if (it != null && it.item != null) player.Inventory.TryAdd(it.item, it.count);
            GameEvents.Message($"{job.jobName}(으)로 시작한다");
            Finish();
        }

        private IEnumerator RollAllRoutine()
        {
            var values = new int[PlayerProgression.StatCount];
            int total;
            do
            {
                total = 0;
                for (int i = 0; i < values.Length; i++)
                {
                    values[i] = DiceSystem.RollValue($"시작 스탯 - {PlayerProgression.Korean((StatType)i)}") + diceBonus;
                    total += values[i];
                    yield return new WaitForSecondsRealtime(rollShowTime);
                }
                if (total < minTotal) GameEvents.Message($"합계 {total} - 너무 낮아 다시 굴린다");
            } while (total < minTotal);

            ShowRollResult(values, true);
        }

        private void ShowRollResult(int[] values, bool canReroll)
        {
            int total = 0;
            foreach (var v in values) total += v;

            var req = new ChoiceRequest
            {
                title = $"주사위 결과 - 합계 {total}",
                body = $"{StatLine(values)}\n" + (canReroll ? "스탯 하나를 한 번 다시 굴릴 수 있다" : "다시 굴리기를 사용했다")
            };
            req.options.Add(new ChoiceOption("이대로 시작", () =>
            {
                player.Progression.SetStats(values);
                GameEvents.Message("주사위가 정한 몸으로 시작한다");
                Finish();
            }));

            if (canReroll)
            {
                for (int i = 0; i < values.Length; i++)
                {
                    int index = i;
                    var t = (StatType)i;
                    req.options.Add(new ChoiceOption($"{PlayerProgression.Korean(t)} 다시 굴리기 (현재 {values[i]})",
                        () => StartCoroutine(RerollRoutine(values, index))));
                }
            }
            GameEvents.RequestChoice(req);
        }

        private IEnumerator RerollRoutine(int[] values, int index)
        {
            values[index] = DiceSystem.RollValue($"다시 굴리기 - {PlayerProgression.Korean((StatType)index)}") + diceBonus;
            yield return new WaitForSecondsRealtime(rollShowTime);
            ShowRollResult(values, false);
        }

        private void Finish()
        {
            IsDone = true;
            player.Motor.InputLocked = false;
            Time.timeScale = savedTimeScale <= 0f ? 1f : savedTimeScale;
        }
    }
}
