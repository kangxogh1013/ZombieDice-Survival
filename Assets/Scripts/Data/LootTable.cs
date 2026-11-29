using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    [Serializable]
    public class LootEntry
    {
        public ItemData item;
        [Min(1)] public int minCount = 1;
        [Min(1)] public int maxCount = 1;
        [Range(0f, 1f)] public float chance = 1f;
    }

    /// <summary>
    /// 확률 기반 파밍 테이블 (집, 마트, 병원, 사람 드랍 등).
    /// </summary>
    [CreateAssetMenu(menuName = "ZombieDice/Loot Table", fileName = "Loot_")]
    public class LootTable : ScriptableObject
    {
        [SerializeField] private List<LootEntry> entries = new List<LootEntry>();

        public IReadOnlyList<LootEntry> Entries => entries;

        // 결과를 외부 리스트에 채워 넣는다 (호출부에서 리스트 재사용 가능)
        public void Roll(List<ItemStack> results)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.item == null) continue;
                if (UnityEngine.Random.value > Mathf.Clamp01(e.chance * Difficulty.LootChance)) continue;

                int count = UnityEngine.Random.Range(e.minCount, Mathf.Max(e.minCount, e.maxCount) + 1);
                results.Add(new ItemStack(e.item, count));
            }
        }
    }
}
