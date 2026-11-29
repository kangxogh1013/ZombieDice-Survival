using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ZombieDice
{
    /// <summary>
    /// 시간 경과(위협 단계)에 따라 좀비를 스폰. 초반엔 기본 좀비만, 10분마다 강한 좀비가 섞인다.
    /// 오브젝트 풀을 사용해 Instantiate/Destroy 를 줄인다.
    /// </summary>
    public class WaveDirector : MonoBehaviour
    {
        [Serializable]
        public class SpawnEntry
        {
            public EnemyData data;
            [Tooltip("0 이면 EnemyData 의 spawnWeight 사용")]
            [Min(0f)] public float weightOverride;
        }

        [Header("참조")]
        [SerializeField] private GameSession session;
        [SerializeField] private Transform player;
        [SerializeField] private EnemyController enemyPrefab;

        [Header("스폰 테이블 (EnemyData.minThreatLevel 로 등장 시점 결정)")]
        [SerializeField] private List<SpawnEntry> entries = new List<SpawnEntry>();

        [Header("스폰 규칙")]
        [SerializeField, Min(0.5f)] private float spawnInterval = 6f;
        [Tooltip("위협 0단계 최대 동시 좀비 수")]
        [SerializeField, Min(0)] private int baseMaxAlive = 8;
        [Tooltip("위협 단계당 추가되는 최대 수")]
        [SerializeField, Min(0)] private int maxAlivePerThreat = 4;
        [SerializeField, Min(5f)] private float minSpawnDistance = 25f;
        [SerializeField, Min(10f)] private float maxSpawnDistance = 55f;
        [Tooltip("플레이어와 이 거리 이상 떨어진 비추적 좀비는 회수")]
        [SerializeField, Min(30f)] private float despawnDistance = 110f;
        [SerializeField, Min(0)] private int prewarmCount = 12;

        [Header("시체")]
        [SerializeField, Min(1f)] private float corpseLifetime = 12f;

        private readonly List<EnemyController> pool = new List<EnemyController>();    // 비활성 대기
        private readonly List<EnemyController> active = new List<EnemyController>();  // 활성 (시체 포함)
        private float nextSpawnTime;
        private float nextDespawnCheck;

        private int MaxAlive => baseMaxAlive + (session != null ? session.ThreatLevel : 0) * maxAlivePerThreat;

        private void Start()
        {
            if (player == null)
            {
                var go = GameObject.FindWithTag("Player");
                if (go != null) player = go.transform;
            }

            for (int i = 0; i < prewarmCount; i++) pool.Add(CreateInstance());
            nextSpawnTime = Time.time + spawnInterval * Difficulty.SpawnInterval;
        }

        private void Update()
        {
            if (session != null && session.IsOver) return;
            if (enemyPrefab == null || player == null) return;

            if (Time.time >= nextSpawnTime)
            {
                nextSpawnTime = Time.time + spawnInterval * Difficulty.SpawnInterval;
                if (CountAlive() < MaxAlive) TrySpawn();
            }

            if (Time.time >= nextDespawnCheck)
            {
                nextDespawnCheck = Time.time + 5f;
                DespawnFarEnemies();
            }
        }

        private int CountAlive()
        {
            int n = 0;
            for (int i = 0; i < active.Count; i++) if (!active[i].IsDead) n++;
            return n;
        }

        private EnemyController CreateInstance()
        {
            var e = Instantiate(enemyPrefab, transform);
            e.gameObject.SetActive(false);
            e.Died += HandleEnemyDied;
            return e;
        }

        public bool TrySpawn()
        {
            var data = PickEnemy(session != null ? session.ThreatLevel : 0);
            if (data == null || !TryFindSpawnPoint(out var pos)) return false;

            EnemyController e;
            if (pool.Count > 0)
            {
                e = pool[pool.Count - 1];
                pool.RemoveAt(pool.Count - 1);
            }
            else e = CreateInstance();

            // 위치를 먼저 옮긴 뒤 활성화해야 NavMeshAgent 가 올바른 위치에 붙는다
            e.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            e.gameObject.SetActive(true);
            e.Initialize(data, player, true);
            active.Add(e);
            return true;
        }

        private EnemyData PickEnemy(int threat)
        {
            float total = 0f;
            foreach (var en in entries)
                if (en.data != null && en.data.MinThreatLevel <= threat) total += Weight(en);
            if (total <= 0f) return null;

            float r = UnityEngine.Random.value * total;
            foreach (var en in entries)
            {
                if (en.data == null || en.data.MinThreatLevel > threat) continue;
                r -= Weight(en);
                if (r <= 0f) return en.data;
            }
            return null;
        }

        private static float Weight(SpawnEntry e) => e.weightOverride > 0f ? e.weightOverride : e.data.SpawnWeight;

        private bool TryFindSpawnPoint(out Vector3 position)
        {
            for (int i = 0; i < 10; i++)
            {
                Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized;
                float dist = UnityEngine.Random.Range(minSpawnDistance, maxSpawnDistance);
                Vector3 candidate = player.position + new Vector3(dir.x, 0f, dir.y) * dist;

                if (NavMesh.SamplePosition(candidate, out var hit, 4f, NavMesh.AllAreas)
                    && (hit.position - player.position).sqrMagnitude >= minSpawnDistance * minSpawnDistance)
                {
                    position = hit.position;
                    return true;
                }
            }
            position = Vector3.zero;
            return false;
        }

        private void HandleEnemyDied(EnemyController e)
        {
            StartCoroutine(ReturnAfter(e, corpseLifetime));
        }

        private IEnumerator ReturnAfter(EnemyController e, float delay)
        {
            yield return new WaitForSeconds(delay);
            Recycle(e);
        }

        private void Recycle(EnemyController e)
        {
            if (!active.Remove(e)) return;
            e.gameObject.SetActive(false);
            pool.Add(e);
        }

        private void DespawnFarEnemies()
        {
            float sqr = despawnDistance * despawnDistance;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var e = active[i];
                if (e.IsDead || e.CurrentState == EnemyController.State.Chase) continue;
                if ((e.transform.position - player.position).sqrMagnitude > sqr) Recycle(e);
            }
        }

        [ContextMenu("디버그: 즉시 1마리 스폰")]
        private void DebugSpawn()
        {
            if (Application.isPlaying) TrySpawn();
        }

        private void OnDrawGizmosSelected()
        {
            var center = player != null ? player.position : transform.position;
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.7f);
            Gizmos.DrawWireSphere(center, minSpawnDistance);
            Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.7f);
            Gizmos.DrawWireSphere(center, maxSpawnDistance);
        }
    }
}
