using UnityEngine;

namespace ZombieDice
{
    public enum DifficultyLevel { Easy, Normal, Hard }

    /// <summary>
    /// 난이도 배율. 타이틀에서 고르고 저장 파일에도 기록된다.
    /// 밸런스 수치는 여기 한 곳에서만 조정한다.
    /// </summary>
    public static class Difficulty
    {
        public static DifficultyLevel Current { get; set; } = DifficultyLevel.Normal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = DifficultyLevel.Normal;

        //                                                쉬움   보통   어려움
        public static float EnemyDamage => Pick(0.7f, 1f, 1.3f);       // 적 공격 피해
        public static float BiteChance => Pick(0.6f, 1f, 1.25f);       // 물림 확률
        public static float HungerRate => Pick(0.75f, 1f, 1.25f);      // 배고픔 감소 속도
        public static float ThreatInterval => Pick(1.5f, 1f, 0.75f);   // 위협 단계 상승 간격 (클수록 느림)
        public static float SpawnInterval => Pick(1.4f, 1f, 0.75f);    // 좀비 스폰 간격
        public static float LootChance => Pick(1.25f, 1f, 0.85f);      // 루트 확률
        public static float EnemySpeed => Pick(0.9f, 1f, 1.1f);        // 좀비 이동속도
        public static int DiceBonus => Current == DifficultyLevel.Easy ? 1 : 0; // 쉬움: 모든 판정 +1

        public static string Korean(DifficultyLevel d)
        {
            switch (d)
            {
                case DifficultyLevel.Easy: return "쉬움";
                case DifficultyLevel.Hard: return "어려움";
                default: return "보통";
            }
        }

        public static string Description(DifficultyLevel d)
        {
            switch (d)
            {
                case DifficultyLevel.Easy: return "적 피해 -30%, 물림 -40%, 루트 +25%, 주사위 +1";
                case DifficultyLevel.Hard: return "적 피해 +30%, 위협 상승 빠름, 루트 -15%";
                default: return "기획 기준 수치";
            }
        }

        private static float Pick(float easy, float normal, float hard)
        {
            switch (Current)
            {
                case DifficultyLevel.Easy: return easy;
                case DifficultyLevel.Hard: return hard;
                default: return normal;
            }
        }
    }
}
