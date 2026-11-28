using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 화염병이 만든 불타는 지역. 범위 안의 적(좀비 포함)과 플레이어에게 주기적으로 피해.
    /// </summary>
    public class FireArea : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float tickInterval = 0.5f;

        private static readonly Collider[] Buffer = new Collider[64];
        private static readonly HashSet<EnemyController> Hit = new HashSet<EnemyController>();

        private float radius;
        private float endTime;
        private float damagePerSecond;
        private bool fromPlayer;
        private float nextTick;

        public void Setup(float fireRadius, float duration, float dps, bool byPlayer)
        {
            radius = fireRadius;
            endTime = Time.time + duration;
            damagePerSecond = dps;
            fromPlayer = byPlayer;
        }

        private void Update()
        {
            if (Time.time >= endTime)
            {
                Destroy(gameObject);
                return;
            }
            if (Time.time < nextTick) return;
            nextTick = Time.time + tickInterval;

            float dmg = damagePerSecond * tickInterval;
            Vector3 center = transform.position;
            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            Hit.Clear();
            bool playerBurned = false;

            for (int i = 0; i < count; i++)
            {
                var enemy = Buffer[i].GetComponentInParent<EnemyController>();
                if (enemy != null)
                {
                    if (Hit.Add(enemy)) enemy.TakeExplosion(dmg, Vector3.up, fromPlayer);
                    continue;
                }

                var stats = Buffer[i].GetComponentInParent<PlayerStats>();
                if (stats != null && !playerBurned)
                {
                    playerBurned = true;
                    stats.TakeEnvironmentDamage(dmg * 0.5f, "불길");
                }
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.4f, 0f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
