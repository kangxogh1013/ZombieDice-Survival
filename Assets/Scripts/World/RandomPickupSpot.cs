using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 반복 플레이용 랜덤 아이템 위치. 시작할 때 확률적으로 루트 테이블에서 아이템을 생성한다.
    /// </summary>
    public class RandomPickupSpot : MonoBehaviour
    {
        [SerializeField] private LootTable table;
        [SerializeField] private ItemPickup pickupPrefab;
        [SerializeField, Range(0f, 1f)] private float spawnChance = 0.6f;
        [SerializeField, Range(1, 5)] private int maxItems = 1;

        private static readonly List<ItemStack> Buffer = new List<ItemStack>();

        private void Start()
        {
            // 불러오기 중이면 저장된 바닥 아이템을 쓰므로 새로 만들지 않는다
            if (SaveSystem.HasPendingLoad) return;
            if (table == null || pickupPrefab == null || Random.value > spawnChance) return;

            Buffer.Clear();
            table.Roll(Buffer);
            for (int i = 0; i < Buffer.Count && i < maxItems; i++)
            {
                // 같은 결과만 나오지 않도록 섞어서 선택
                int pick = Random.Range(i, Buffer.Count);
                (Buffer[i], Buffer[pick]) = (Buffer[pick], Buffer[i]);

                Vector3 pos = transform.position + new Vector3(Random.Range(-0.4f, 0.4f), 0.15f, Random.Range(-0.4f, 0.4f));
                var p = Instantiate(pickupPrefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                p.Setup(Buffer[i].item, Buffer[i].count);
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.9f, 0.3f, 0.6f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.15f, Vector3.one * 0.35f);
        }
    }
}
