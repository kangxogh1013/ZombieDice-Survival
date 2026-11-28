using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 수납장, 냉장고, 무기고 등. 처음 열 때 내용물 생성 (고정 아이템 + 루트 테이블).
    /// 시간 제한이 있으면 그 시간 이후엔 "누군가 털어간" 빈 상자가 된다 (경찰서, 사격장).
    /// </summary>
    public class LootContainer : MonoBehaviour, IInteractable
    {
        [Header("내용물")]
        [SerializeField] private string containerName = "수납장";
        [SerializeField] private List<ItemStack> fixedItems = new List<ItemStack>();
        [SerializeField] private LootTable lootTable;

        [Header("시간 제한")]
        [SerializeField] private GameSession session;
        [Tooltip("이 시간(분)이 지나면 비어 있음. 0 이하 = 제한 없음")]
        [SerializeField, Min(0f)] private float lootedByOthersAfterMinutes;
        [SerializeField] private string lootedMessage = "이미 누군가 싹 털어갔다...";

        [Header("연출")]
        [SerializeField] private Renderer visual;
        [SerializeField] private Color emptyColor = new Color(0.25f, 0.25f, 0.25f);

        private readonly List<ItemStack> contents = new List<ItemStack>();
        private bool generated;

        public bool IsEmpty => generated && contents.Count == 0;
        private bool IsExpired => lootedByOthersAfterMinutes > 0f && session != null && session.ElapsedMinutes >= lootedByOthersAfterMinutes;

        public string GetPrompt(PlayerContext ctx)
        {
            if (IsEmpty) return $"{containerName} (비어 있음)";
            return $"[E] {containerName} 뒤지기";
        }

        public void Interact(PlayerContext ctx)
        {
            if (!generated) Generate();

            if (contents.Count == 0)
            {
                MarkEmpty();
                return;
            }

            var inv = ctx.Inventory;
            for (int i = contents.Count - 1; i >= 0; i--)
            {
                var s = contents[i];
                int added = inv.TryAdd(s.item, s.count);
                if (added <= 0) continue;

                GameEvents.RaiseItemLooted(s.item, added);
                GameEvents.Message($"{s.item.DisplayName} x{added} 획득");
                s.count -= added;
                if (s.count <= 0) contents.RemoveAt(i);
            }

            if (contents.Count > 0) GameEvents.Message("가방이 가득 차서 일부를 남겼다");
            else MarkEmpty();
        }

        private void Generate()
        {
            generated = true;

            if (IsExpired)
            {
                GameEvents.Message(lootedMessage);
                return;
            }

            foreach (var s in fixedItems)
                if (s != null && s.item != null) contents.Add(new ItemStack(s.item, s.count));
            if (lootTable != null) lootTable.Roll(contents);

            if (contents.Count == 0) GameEvents.Message("쓸만한 게 없다");
        }

        private void MarkEmpty()
        {
            if (visual != null) ColorUtil.SetColor(visual, emptyColor);
        }
    }
}
