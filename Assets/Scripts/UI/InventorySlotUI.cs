using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 인벤토리 칸 하나. 왼쪽 클릭 = 선택, 더블 클릭 = 사용/장착, 오른쪽 클릭 = 버리기.
    /// </summary>
    public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler
    {
        [SerializeField] private Image background;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private GameObject equippedMark;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite selectedSprite;

        private int index;
        private float lastClickTime = -1f;
        private Action<int> onSelect, onUse, onDrop, onHover;

        public void Init(Action<int> select, Action<int> use, Action<int> drop, Action<int> hover)
        {
            onSelect = select;
            onUse = use;
            onDrop = drop;
            onHover = hover;
        }

        public void Bind(int slotIndex, ItemStack stack, bool selected, bool equipped)
        {
            index = slotIndex;
            if (icon != null)
            {
                icon.sprite = stack.item.Icon;
                icon.enabled = stack.item.Icon != null;
            }
            if (nameText != null)
            {
                // 아이콘이 없으면 이름으로 대신 표시
                nameText.text = stack.item.Icon == null ? stack.item.DisplayName : string.Empty;
            }
            if (countText != null) countText.text = stack.count > 1 ? stack.count.ToString() : string.Empty;
            if (equippedMark != null) equippedMark.SetActive(equipped);
            if (background != null && normalSprite != null) background.sprite = selected ? selectedSprite : normalSprite;
            else if (background != null) background.color = selected ? new Color(0.5f, 0.4f, 0.15f, 0.95f) : new Color(0.15f, 0.16f, 0.18f, 0.9f);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Right)
            {
                onSelect?.Invoke(index);
                onDrop?.Invoke(index);
                return;
            }
            if (e.button != PointerEventData.InputButton.Left) return;

            bool doubleClick = Time.unscaledTime - lastClickTime < 0.3f;
            lastClickTime = Time.unscaledTime;
            onSelect?.Invoke(index);
            if (doubleClick) onUse?.Invoke(index);
        }

        public void OnPointerEnter(PointerEventData e) => onHover?.Invoke(index);
    }
}
