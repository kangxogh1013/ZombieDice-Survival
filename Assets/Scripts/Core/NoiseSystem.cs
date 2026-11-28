using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    // 소리를 들을 수 있는 대상 (좀비, 사람)
    public interface INoiseListener
    {
        void OnNoiseHeard(Vector3 position, float radius);
    }

    /// <summary>
    /// 총소리, 문 부수는 소리 등을 주변 적에게 전달한다.
    /// OverlapSphereNonAlloc + 정적 버퍼로 GC 할당 없음.
    /// </summary>
    public static class NoiseSystem
    {
        // 청각 배율이 높은 적도 감지되도록 검색 반경을 넉넉히 잡는다
        private const float SearchRadiusMultiplier = 1.5f;

        private static readonly Collider[] Buffer = new Collider[256];
        private static readonly HashSet<INoiseListener> Notified = new HashSet<INoiseListener>();

        public static void Emit(Vector3 position, float radius)
        {
            if (radius <= 0f) return;

            int count = Physics.OverlapSphereNonAlloc(position, radius * SearchRadiusMultiplier, Buffer, ~0, QueryTriggerInteraction.Ignore);
            Notified.Clear();

            for (int i = 0; i < count; i++)
            {
                var listener = Buffer[i].GetComponentInParent<INoiseListener>();
                if (listener != null && Notified.Add(listener))
                    listener.OnNoiseHeard(position, radius); // 최종 거리 판정은 각 리스너가 한다
            }

            GameEvents.RaiseNoise(position, radius);
        }
    }
}
