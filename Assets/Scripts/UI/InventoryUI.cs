using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// [Tab] 인벤토리. 위/아래 화살표 또는 휠로 선택, [E] 사용/장착, [X] 버리기.
    /// 마우스: 칸 클릭 = 선택, 더블 클릭 = 사용/장착, 오른쪽 클릭 = 버리기, 아래 버튼 사용 가능.
    /// 열려 있어도 시간은 흐른다 (이동 가능, 시점/공격 불가).
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        [SerializeField] private PlayerContext player;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text listText;
        [SerializeField] private TMP_Text detailText;

        [Header("아이콘 격자 (비우면 글자 목록만)")]
        [SerializeField] private RectTransform grid;
        [SerializeField] private InventorySlotUI slotTemplate;
        [SerializeField] private Image detailIcon;
        [SerializeField] private Button useButton;
        [SerializeField] private Button dropButton;
        [SerializeField] private TMP_Text useButtonLabel;

        private readonly List<InventorySlotUI> slots = new List<InventorySlotUI>();

        private readonly StringBuilder sb = new StringBuilder(512);
        private PlayerInputHandler input;
        private Inventory inventory;
        private int selected;
        private bool open;

        private void Awake()
        {
            if (panel != null) panel.SetActive(false);
            input = player.Input;
            inventory = player.Inventory;
            if (slotTemplate != null) slotTemplate.gameObject.SetActive(false);
            if (useButton != null) useButton.onClick.AddListener(UseSelected);
            if (dropButton != null) dropButton.onClick.AddListener(DropSelected);
        }

        private void OnEnable()
        {
            input.InventoryToggled += Toggle;
            input.NavigatePressed += Navigate;
            input.InteractPressed += UseSelected;
            input.DropPressed += DropSelected;
            inventory.Changed += Redraw;
        }

        private void OnDisable()
        {
            input.InventoryToggled -= Toggle;
            input.NavigatePressed -= Navigate;
            input.InteractPressed -= UseSelected;
            input.DropPressed -= DropSelected;
            inventory.Changed -= Redraw;
        }

        private void Toggle()
        {
            if (Time.timeScale <= 0f && !open) return; // 선택지/결과창 중에는 열지 않음

            open = !open;
            panel.SetActive(open);
            Fx.Play2D(SoundId.UIOpen, 0.5f);
            if (open) player.PushUIBlock();
            else player.PopUIBlock();
            Redraw();
        }

        private void Navigate(int delta)
        {
            if (!open || inventory.Stacks.Count == 0) return;
            int n = inventory.Stacks.Count;
            selected = (selected + delta + n) % n;
            Redraw();
        }

        private void UseSelected()
        {
            if (!open || Time.timeScale <= 0f) return;
            inventory.UseStack(selected);
        }

        private void DropSelected()
        {
            if (!open || Time.timeScale <= 0f) return;
            inventory.DropStack(selected);
        }

        private void Redraw()
        {
            if (!open) return;

            var stacks = inventory.Stacks;
            selected = stacks.Count == 0 ? 0 : Mathf.Clamp(selected, 0, stacks.Count - 1);

            sb.Clear();
            sb.Append("<b>가방</b>   용량 ").Append(inventory.CurrentVolume.ToString("0.#")).Append(" / ").Append(inventory.Capacity.ToString("0"));
            sb.Append("   무게 ").Append(inventory.CurrentWeight.ToString("0.0")).Append(" kg\n\n");

            if (grid != null && slotTemplate != null)
            {
                RedrawGrid(stacks);
                sb.Append(stacks.Count == 0 ? "  (비어 있음)\n" : "");
                sb.Append("<size=75%>클릭 선택 / 더블 클릭 사용 / 오른쪽 클릭 버리기   [E] 사용  [X] 버리기  [Tab] 닫기</size>");
                listText.SetText(sb);
                DrawDetail(stacks.Count > 0 ? stacks[selected].item : null);
                return;
            }

            if (stacks.Count == 0) sb.Append("  (비어 있음)\n");
            for (int i = 0; i < stacks.Count; i++)
            {
                var s = stacks[i];
                sb.Append(i == selected ? "<color=#FFD966>> " : "  ");
                sb.Append(s.item.DisplayName);
                if (s.count > 1) sb.Append(" x").Append(s.count);
                if (IsEquipped(s.item)) sb.Append("  [장착]");
                if (i == selected) sb.Append("</color>");
                sb.Append('\n');
            }
            sb.Append("\n<size=75%>[위/아래, 휠] 선택   [E] 사용/장착   [X] 버리기   [Tab] 닫기</size>");
            listText.SetText(sb);

            DrawDetail(stacks.Count > 0 ? stacks[selected].item : null);
        }

        private void RedrawGrid(IReadOnlyList<ItemStack> stacks)
        {
            while (slots.Count < stacks.Count)
            {
                var slot = Instantiate(slotTemplate, grid);
                slot.Init(SelectIndex, UseIndex, DropIndex, null);
                slots.Add(slot);
            }
            for (int i = 0; i < slots.Count; i++)
            {
                bool active = i < stacks.Count;
                if (slots[i].gameObject.activeSelf != active) slots[i].gameObject.SetActive(active);
                if (active) slots[i].Bind(i, stacks[i], i == selected, IsEquipped(stacks[i].item));
            }
        }

        private void SelectIndex(int index)
        {
            if (selected == index) return;
            selected = index;
            Redraw();
        }

        private void UseIndex(int index)
        {
            selected = index;
            UseSelected();
        }

        private void DropIndex(int index)
        {
            selected = index;
            DropSelected();
        }

        private static string StyleText(AttackStyle s)
        {
            switch (s)
            {
                case AttackStyle.Stab: return "찌르기 (빠름, 머리 피해 보너스)";
                case AttackStyle.Overhead: return "내려치기 (느림, 맞으면 넘어뜨림)";
                case AttackStyle.Push: return "밀기";
                default: return "휘두르기";
            }
        }

        private static string MedicalText(ItemData item)
        {
            switch (item.MedicalType)
            {
                case MedicalType.Vaccine: return "감염 완치. 대피소에 가져가면 최고 등급";
                case MedicalType.Bandage: return $"회복 +{item.HealAmount:0}  부상 1곳 치료";
                case MedicalType.FirstAidKit: return $"회복 +{item.HealAmount:0}  모든 부상 치료";
                default: return $"회복 +{item.HealAmount:0}  근육통 해소";
            }
        }

        private string UseLabel(ItemData item)
        {
            switch (item.Category)
            {
                case ItemCategory.Food: return "먹기";
                case ItemCategory.Medical: return "치료";
                case ItemCategory.Weapon: return item == inventory.EquippedWeapon ? "장착 중" : "장착";
                case ItemCategory.Armor: return IsEquipped(item) ? "벗기" : "착용";
                case ItemCategory.Bag: return "메기";
                default: return "살펴보기";
            }
        }

        private bool IsEquipped(ItemData item)
        {
            return item == inventory.EquippedWeapon || item == inventory.EquippedBag
                || item == inventory.EquippedBodyArmor || item == inventory.EquippedShield;
        }

        private void DrawDetail(ItemData item)
        {
            if (detailIcon != null)
            {
                detailIcon.sprite = item != null ? item.Icon : null;
                detailIcon.enabled = item != null && item.Icon != null;
            }
            if (useButton != null) useButton.interactable = item != null;
            if (dropButton != null) dropButton.interactable = item != null;
            if (useButtonLabel != null) useButtonLabel.text = item == null ? "사용" : UseLabel(item);
            if (detailText == null) return;
            sb.Clear();
            if (item != null)
            {
                sb.Append("<b>").Append(item.DisplayName).Append("</b>\n");
                if (!string.IsNullOrEmpty(item.Description)) sb.Append(item.Description).Append('\n');
                sb.Append("\n무게 ").Append(item.Weight.ToString("0.##")).Append(" kg   부피 ").Append(item.Volume.ToString("0.##")).Append('\n');

                if (item is WeaponData w)
                {
                    sb.Append("피해 ").Append(w.Damage.ToString("0"));
                    if (w.PelletCount > 1) sb.Append(" x").Append(w.PelletCount);
                    sb.Append("   소음 ").Append(w.NoiseRadius.ToString("0")).Append("m\n");
                    if (w.WeaponType == WeaponType.Melee) sb.Append("동작: ").Append(StyleText(w.AttackStyle)).Append('\n');
                    if (w.DoorBreakPower > 0) sb.Append("문 부수기 가능 (파워 ").Append(w.DoorBreakPower).Append(")\n");
                    if (w.CanPry) sb.Append("철문 비틀어 열기 가능\n");
                    if (w.DoorNoiseBonus > 0) sb.Append("조용함 (문 소음 판정 +").Append(w.DoorNoiseBonus).Append(")\n");
                    if (w.IsSharp) sb.Append("날붙이 (물린 부위 절단 가능)\n");
                    if (w.IsGun)
                    {
                        sb.Append("장탄 ").Append(w.MagazineSize).Append(w.IsAutomatic ? "   연사" : "");
                        sb.Append(w.ReloadStyle == ReloadStyle.SingleRound ? "   한 발씩 장전" : "   탄창 교체").Append('\n');
                    }
                }
                if (item.Category == ItemCategory.Food) sb.Append("배고픔 +").Append(item.HungerRestore.ToString("0")).Append('\n');
                if (item.Category == ItemCategory.Medical) sb.Append(MedicalText(item)).Append('\n');
                if (item.Category == ItemCategory.Armor) sb.Append("피해 감소 ").Append((item.DamageReduction * 100f).ToString("0")).Append("%   물림 방지 ").Append((item.BiteProtection * 100f).ToString("0")).Append("%\n");
                if (item.Category == ItemCategory.Bag) sb.Append("용량 +").Append(item.BagCapacity.ToString("0")).Append('\n');
            }
            detailText.SetText(sb);
        }
    }
}
