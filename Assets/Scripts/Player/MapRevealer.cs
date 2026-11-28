using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 지도 탐험: 플레이어 주변 건물이 시야에 들어오면 지도에 이름이 공개된다.
    /// 처음 발견한 건물마다 경험치.
    /// </summary>
    public class MapRevealer : MonoBehaviour
    {
        [SerializeField] private PlayerContext ctx;
        [Tooltip("이 거리 안이고 시야가 트여 있으면 공개")]
        [SerializeField, Min(1f)] private float revealRadius = 25f;
        [Tooltip("이 거리 안이면 시야와 관계없이 공개")]
        [SerializeField, Min(0f)] private float closeRevealRadius = 8f;
        [SerializeField, Range(0.1f, 2f)] private float checkInterval = 0.4f;

        private float nextCheck;

        private void Awake()
        {
            if (ctx == null) ctx = GetComponent<PlayerContext>();
        }

        private void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + checkInterval;

            Vector3 pos = transform.position;
            var list = MapBuilding.All;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (b.Revealed) continue;

                float d = b.DistanceXZ(pos);
                if (d > revealRadius) continue;
                if (d > closeRevealRadius && !HasLineOfSight(b)) continue;

                b.Reveal();
                GameEvents.Message($"지도 갱신: {b.DisplayName}");
                ctx.Progression.AddXp(ctx.Progression.BuildingRevealXp, "새 건물 발견");
            }
        }

        // 건물 중심을 향해 레이를 쏴서 처음 맞는 것이 그 건물(또는 아무것도 없음)이면 보인다
        private bool HasLineOfSight(MapBuilding b)
        {
            var cam = ctx.Camera;
            Vector3 from = cam != null ? cam.transform.position : transform.position + Vector3.up * 1.6f;
            Vector3 to = b.transform.position + Vector3.up * 1.5f;
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.01f) return true;

            if (Physics.Raycast(from, dir / dist, out var hit, dist, ~0, QueryTriggerInteraction.Ignore))
                return hit.transform.IsChildOf(b.transform);
            return true;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, revealRadius);
        }
    }
}
