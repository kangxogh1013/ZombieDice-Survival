using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 바닥에 놓인 아이템. [E] 로 줍는다. 가방 공간이 모자라면 들어가는 만큼만 줍는다.
    /// </summary>
    public class ItemPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private ItemData item;
        [SerializeField, Min(1)] private int count = 1;
        [Tooltip("아이템 색을 입힐 렌더러 (그레이박스용)")]
        [SerializeField] private Renderer visual;

        public ItemData Item => item;

        private void Start() => ApplyVisual();

        public void Setup(ItemData newItem, int newCount)
        {
            item = newItem;
            count = Mathf.Max(1, newCount);
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            if (visual == null) visual = GetComponentInChildren<Renderer>();
            if (item != null) ColorUtil.SetColor(visual, item.WorldColor);
        }

        public string GetPrompt(PlayerContext ctx)
        {
            if (item == null) return null;
            return count > 1 ? $"[E] {item.DisplayName} x{count} 줍기" : $"[E] {item.DisplayName} 줍기";
        }

        public void Interact(PlayerContext ctx)
        {
            if (item == null) return;

            int added = ctx.Inventory.TryAdd(item, count);
            if (added <= 0)
            {
                GameEvents.Message("가방이 가득 찼다");
                return;
            }

            GameEvents.RaiseItemLooted(item, added);
            GameEvents.Message($"{item.DisplayName} x{added} 획득");
            count -= added;
            if (count <= 0) Destroy(gameObject);
        }
    }
}
