using System;
using UnityEngine;

namespace ZombieDice
{
    public enum BodyPart { Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg }

    // 부위별 상태 (부상 / 절단 / 물림)
    [Serializable]
    public class BodyPartState
    {
        public BodyPart part;
        public float damage;           // 이 부위에 누적된 피해
        public float injuryThreshold;  // 이 값을 넘으면 부상 (움직일 수 없음)
        public bool injured;
        public bool amputated;
        public bool bitten;
    }

    public static class BodyPartUtil
    {
        public static string Korean(BodyPart p)
        {
            switch (p)
            {
                case BodyPart.Head: return "머리";
                case BodyPart.Torso: return "몸통";
                case BodyPart.LeftArm: return "왼팔";
                case BodyPart.RightArm: return "오른팔";
                case BodyPart.LeftLeg: return "왼다리";
                case BodyPart.RightLeg: return "오른다리";
                default: return p.ToString();
            }
        }

        public static bool IsLimb(BodyPart p) => p >= BodyPart.LeftArm;
        public static bool IsArm(BodyPart p) => p == BodyPart.LeftArm || p == BodyPart.RightArm;
        public static bool IsLeg(BodyPart p) => p == BodyPart.LeftLeg || p == BodyPart.RightLeg;

        // 적에게 맞는 부위 확률: 머리 10%, 몸통 35%, 팔 각 15%, 다리 각 12.5%
        public static BodyPart RandomHitPart()
        {
            float r = UnityEngine.Random.value;
            if (r < 0.10f) return BodyPart.Head;
            if (r < 0.45f) return BodyPart.Torso;
            if (r < 0.60f) return BodyPart.LeftArm;
            if (r < 0.75f) return BodyPart.RightArm;
            if (r < 0.875f) return BodyPart.LeftLeg;
            return BodyPart.RightLeg;
        }
    }
}
