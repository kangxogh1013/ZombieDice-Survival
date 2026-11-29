using System.Text;
using UnityEngine;

namespace ZombieDice
{
    // 판정 보정 하나 (예: 정신력 +1, 무기 소지 +1)
    public struct DiceModifier
    {
        public string label;
        public int value;

        public DiceModifier(string label, int value)
        {
            this.label = label;
            this.value = value;
        }
    }

    // 주사위 판정 결과
    public struct DiceResult
    {
        public string reason;        // 판정 이름
        public int roll;             // 실제 눈 (1~6)
        public int modifier;         // 적용된 보정 합계 (-2 ~ +2)
        public int total;            // roll + modifier
        public int threshold;        // 성공 기준
        public bool success;
        public bool natural;         // 1(자동 실패) 또는 6(자동 성공)으로 결정됨
        public bool isValueRoll;     // 성공/실패 없는 수치 굴림 (시작 스탯)
        public string modifierText;  // UI 표시용 보정 내역
    }

    /// <summary>
    /// 6면체 주사위. 기본 4 이상 성공.
    /// 보정 합계는 -2 ~ +2 로 제한. 1 은 무조건 실패, 6 은 무조건 성공.
    /// </summary>
    public static class DiceSystem
    {
        public const int DefaultThreshold = 4;
        public const int MaxModifier = 2;

        private static readonly StringBuilder Sb = new StringBuilder(64);

        public static DiceResult Roll(string reason, params DiceModifier[] mods)
        {
            return RollAgainst(reason, DefaultThreshold, mods);
        }

        public static DiceResult RollAgainst(string reason, int threshold, params DiceModifier[] mods)
        {
            int roll = Random.Range(1, 7);
            int sum = 0;
            Sb.Clear();

            if (mods != null)
            {
                for (int i = 0; i < mods.Length; i++)
                {
                    if (mods[i].value == 0) continue;
                    sum += mods[i].value;
                    if (Sb.Length > 0) Sb.Append(", ");
                    Sb.Append(mods[i].label).Append(mods[i].value > 0 ? " +" : " ").Append(mods[i].value);
                }
            }

            // 난이도 보정 (쉬움 +1)
            int diff = Difficulty.DiceBonus;
            if (diff != 0)
            {
                sum += diff;
                if (Sb.Length > 0) Sb.Append(", ");
                Sb.Append("난이도 +").Append(diff);
            }

            int mod = Mathf.Clamp(sum, -MaxModifier, MaxModifier);
            if (mod != sum) Sb.Append(" (보정 한도 ").Append(mod > 0 ? "+" : "").Append(mod).Append(')');

            bool natural = roll == 1 || roll == 6;
            bool success = roll == 6 || (roll != 1 && roll + mod >= threshold);

            var result = new DiceResult
            {
                reason = reason,
                roll = roll,
                modifier = mod,
                total = roll + mod,
                threshold = threshold,
                success = success,
                natural = natural,
                modifierText = Sb.ToString()
            };

            GameEvents.RaiseDiceRolled(result);
            return result;
        }

        /// <summary>성공/실패 없이 눈만 필요한 굴림 (시작 스탯 결정)</summary>
        public static int RollValue(string reason)
        {
            int roll = Random.Range(1, 7);
            GameEvents.RaiseDiceRolled(new DiceResult
            {
                reason = reason,
                roll = roll,
                total = roll,
                isValueRoll = true,
                modifierText = string.Empty
            });
            return roll;
        }
    }
}
