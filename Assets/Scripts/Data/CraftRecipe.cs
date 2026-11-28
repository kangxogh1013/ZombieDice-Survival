using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 제작 레시피. inputs 는 소모, tools 는 가지고만 있으면 됨 (라이터 등).
    /// 제작은 손재주 보정 주사위 판정. 실패 시 재료는 그대로, 잠시 후 재시도 가능.
    /// </summary>
    [CreateAssetMenu(menuName = "ZombieDice/Craft Recipe", fileName = "Recipe_")]
    public class CraftRecipe : ScriptableObject
    {
        [SerializeField] private string displayName = "레시피";
        [SerializeField] private List<ItemStack> inputs = new List<ItemStack>();
        [SerializeField] private List<ItemData> tools = new List<ItemData>();
        [SerializeField] private ItemData output;
        [SerializeField, Min(1)] private int outputCount = 1;

        public string DisplayName => displayName;
        public IReadOnlyList<ItemStack> Inputs => inputs;
        public IReadOnlyList<ItemData> Tools => tools;
        public ItemData Output => output;
        public int OutputCount => outputCount;

        public bool CanCraft(Inventory inv)
        {
            foreach (var s in inputs)
                if (s.item != null && inv.Count(s.item) < s.count) return false;
            foreach (var t in tools)
                if (t != null && inv.Count(t) <= 0) return false;
            return output != null;
        }
    }
}
