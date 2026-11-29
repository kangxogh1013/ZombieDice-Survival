using System;
using UnityEngine;

namespace ZombieDice
{
    public enum StatType { Strength, Endurance, Agility, Willpower, Dexterity }

    /// <summary>
    /// 5가지 스탯 (1~10), 경험치, 레벨업 (1레벨당 스탯 포인트 3개).
    /// 스탯은 수치 배율과 주사위 보정치(1~3: -1, 4~6: 0, 7~9: +1, 10: +2)에 쓰인다.
    /// </summary>
    public class PlayerProgression : MonoBehaviour
    {
        public const int StatCount = 5;

        [Header("참조")]
        [SerializeField] private PlayerContext ctx;

        [Header("스탯 (힘, 지구력, 민첩, 정신력, 손재주)")]
        [SerializeField] private int[] stats = { 5, 5, 5, 5, 5 };
        [SerializeField, Range(5, 20)] private int maxStat = 10;

        [Header("레벨")]
        [Tooltip("필요 경험치 = base + perLevel x (레벨 - 1)")]
        [SerializeField, Min(1)] private int baseXpToLevel = 40;
        [SerializeField, Min(0)] private int xpPerLevel = 30;
        [SerializeField, Range(1, 5)] private int pointsPerLevel = 3;

        [Header("경험치 (처치 외)")]
        [SerializeField, Min(0)] private int buildingRevealXp = 5;
        [SerializeField, Min(0)] private int craftXp = 3;

        private PlayerInputHandler input;

        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int UnspentPoints { get; private set; }
        public int XpToNext => baseXpToLevel + xpPerLevel * (Level - 1);
        public int BuildingRevealXp => buildingRevealXp;
        public int CraftXp => craftXp;

        public event Action Changed;

        #region 스탯 조회 / 배율

        public int Get(StatType t) => stats[(int)t];

        public static string Korean(StatType t)
        {
            switch (t)
            {
                case StatType.Strength: return "힘";
                case StatType.Endurance: return "지구력";
                case StatType.Agility: return "민첩";
                case StatType.Willpower: return "정신력";
                default: return "손재주";
            }
        }

        public static int ModifierFor(int value)
        {
            if (value <= 3) return -1;
            if (value <= 6) return 0;
            if (value <= 9) return 1;
            return 2;
        }

        // 주사위 보정 (예: 정신력 +1)
        public DiceModifier Mod(StatType t) => new DiceModifier(Korean(t), ModifierFor(Get(t)));

        private int Delta(StatType t) => Get(t) - 5;

        public float MeleeDamageMultiplier => 1f + Delta(StatType.Strength) * 0.06f;
        public float CarryBonusKg => Delta(StatType.Strength) * 1.5f;
        public float StaminaBonus => Delta(StatType.Endurance) * 8f;
        public float StaminaRegenMultiplier => 1f + Delta(StatType.Endurance) * 0.05f;
        public float MoveSpeedMultiplier => 1f + Delta(StatType.Agility) * 0.03f;
        public float ReloadMultiplier => Mathf.Max(0.5f, 1f - Delta(StatType.Agility) * 0.04f);
        public float FearIntervalMultiplier => Mathf.Max(0.4f, 1f - Delta(StatType.Willpower) * 0.06f);
        public float HealMultiplier => 1f + Delta(StatType.Dexterity) * 0.08f;

        #endregion

        private void Awake()
        {
            if (ctx == null) ctx = GetComponent<PlayerContext>();
            input = ctx.Input;
            if (stats == null || stats.Length != StatCount) stats = new[] { 5, 5, 5, 5, 5 };
        }

        private void OnEnable()
        {
            GameEvents.EnemyKilled += HandleEnemyKilled;
            input.StatsMenuPressed += OpenAllocationMenu;
        }

        private void OnDisable()
        {
            GameEvents.EnemyKilled -= HandleEnemyKilled;
            input.StatsMenuPressed -= OpenAllocationMenu;
        }

        private void HandleEnemyKilled(EnemyData data, bool byPlayer)
        {
            if (byPlayer && data != null) AddXp(data.XpReward, $"{data.DisplayName} 처치");
        }

        public void AddXp(int amount, string reason)
        {
            if (amount <= 0) return;
            Xp += amount;

            while (Xp >= XpToNext)
            {
                Xp -= XpToNext;
                Level++;
                UnspentPoints += pointsPerLevel;
                GameEvents.Message($"레벨 업! Lv.{Level} - 스탯 포인트 {pointsPerLevel}개 [P] 분배");
                Fx.Play2D(SoundId.LevelUp);
            }
            Changed?.Invoke();
        }

        /// <summary>시작 직업 / 주사위 결과 적용</summary>
        public void SetStats(int[] values)
        {
            for (int i = 0; i < StatCount && i < values.Length; i++)
                stats[i] = Mathf.Clamp(values[i], 1, maxStat);
            Changed?.Invoke();
        }

        public bool TryIncrease(StatType t)
        {
            if (UnspentPoints <= 0 || Get(t) >= maxStat) return false;
            stats[(int)t]++;
            UnspentPoints--;
            Changed?.Invoke();
            return true;
        }

        /// <summary>[P] 스탯 분배 메뉴 (포인트가 남아 있으면 계속 다시 연다)</summary>
        public void OpenAllocationMenu()
        {
            if (!ctx.CanAct) return;
            if (UnspentPoints <= 0)
            {
                GameEvents.Message($"남은 스탯 포인트가 없다 (Lv.{Level}, 경험치 {Xp}/{XpToNext})");
                return;
            }
            ShowMenu();
        }

        private void ShowMenu()
        {
            var req = new ChoiceRequest
            {
                title = $"스탯 분배 - 남은 포인트 {UnspentPoints}",
                body = "7 이상이면 주사위 +1, 10 이면 +2 / 3 이하면 -1",
                allowCancel = true
            };

            for (int i = 0; i < StatCount; i++)
            {
                var t = (StatType)i;
                int v = Get(t);
                string label = v >= maxStat ? $"{Korean(t)} {v} (최대)" : $"{Korean(t)} {v} > {v + 1}   {Describe(t)}";
                req.options.Add(new ChoiceOption(label, () =>
                {
                    if (!TryIncrease(t)) GameEvents.Message("더 올릴 수 없다");
                    if (UnspentPoints > 0) ShowMenu();
                }));
            }
            GameEvents.RequestChoice(req);
        }

        private static string Describe(StatType t)
        {
            switch (t)
            {
                case StatType.Strength: return "근접 피해, 무게, 문 부수기";
                case StatType.Endurance: return "스태미나, 보행 피로, 근육통";
                case StatType.Agility: return "이동속도, 재장전, 회피";
                case StatType.Willpower: return "공포 판정";
                default: return "제작, 치료량, 협상";
            }
        }

        [ContextMenu("디버그: 경험치 +100")]
        private void DebugXp() => AddXp(100, "디버그");

        #region 저장

        public void Capture(ProgressionSave s)
        {
            s.level = Level;
            s.xp = Xp;
            s.points = UnspentPoints;
            s.stats = (int[])stats.Clone();
        }

        public void Restore(ProgressionSave s)
        {
            if (s == null) return;
            Level = Mathf.Max(1, s.level);
            Xp = Mathf.Max(0, s.xp);
            UnspentPoints = Mathf.Max(0, s.points);
            if (s.stats != null) SetStats(s.stats);
            Changed?.Invoke();
        }

        #endregion
    }
}
