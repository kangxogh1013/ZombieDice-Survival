using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 가방 (부피 용량 제한 + 무게 패널티), 장비 (무기, 방어구, 가방), 장전된 탄약.
    /// 장착 중인 방어구/가방은 부피를 차지하지 않고 무게만 계산한다.
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext ctx;
        [Tooltip("버린 아이템, 적 드랍에 사용하는 픽업 프리팹")]
        [SerializeField] private ItemPickup pickupPrefab;

        [Header("용량")]
        [Tooltip("가방 없이 주머니 용량")]
        [SerializeField, Min(0f)] private float pocketCapacity = 6f;

        [Header("무게 패널티")]
        [Tooltip("이 무게(kg)까지는 패널티 없음")]
        [SerializeField, Min(0f)] private float comfortableWeight = 12f;
        [Tooltip("이 무게에서 패널티 최대")]
        [SerializeField, Min(1f)] private float maxWeight = 30f;
        [SerializeField, Range(0.1f, 1f)] private float minSpeedMultiplier = 0.45f;
        [SerializeField, Range(1f, 5f)] private float maxStaminaDrainMultiplier = 2.5f;

        [Header("시작 아이템")]
        [SerializeField] private List<ItemStack> startingItems = new List<ItemStack>();

        private readonly List<ItemStack> stacks = new List<ItemStack>();
        private readonly Dictionary<WeaponData, int> loadedAmmo = new Dictionary<WeaponData, int>();

        public event Action Changed;
        public event Action<WeaponData> WeaponEquipped;

        public IReadOnlyList<ItemStack> Stacks => stacks;
        public WeaponData EquippedWeapon { get; private set; }
        public ItemData EquippedBag { get; private set; }
        public ItemData EquippedBodyArmor { get; private set; }
        public ItemData EquippedShield { get; private set; }
        public float CurrentWeight { get; private set; }
        public float CurrentVolume { get; private set; }
        public float Capacity => pocketCapacity + (EquippedBag != null ? EquippedBag.BagCapacity : 0f);
        // 힘이 높을수록 더 많이 들 수 있다
        private float CarryBonus => ctx.Progression != null ? ctx.Progression.CarryBonusKg : 0f;
        public float ComfortableWeight => comfortableWeight + CarryBonus;
        public float MaxWeight => maxWeight + CarryBonus;

        private float OverloadRatio => Mathf.Clamp01((CurrentWeight - ComfortableWeight) / Mathf.Max(0.01f, MaxWeight - ComfortableWeight));
        public bool IsOverloaded => CurrentWeight > ComfortableWeight;
        public float SpeedMultiplier => Mathf.Lerp(1f, minSpeedMultiplier, OverloadRatio);
        public float StaminaDrainMultiplier => Mathf.Lerp(1f, maxStaminaDrainMultiplier, OverloadRatio);

        public float DamageReduction =>
            Mathf.Min(0.8f, (EquippedBodyArmor != null ? EquippedBodyArmor.DamageReduction : 0f)
                          + (EquippedShield != null ? EquippedShield.DamageReduction : 0f));

        public float BiteProtection =>
            Mathf.Min(0.9f, (EquippedBodyArmor != null ? EquippedBodyArmor.BiteProtection : 0f)
                          + (EquippedShield != null ? EquippedShield.BiteProtection : 0f));

        private void Awake()
        {
            if (ctx == null) ctx = GetComponent<PlayerContext>();
        }

        private void Start()
        {
            foreach (var s in startingItems)
                if (s != null && s.item != null) TryAdd(s.item, s.count);
        }

        #region 추가 / 제거

        // 장착 중이면 부피 계산에서 1개 제외
        private bool IsWornItem(ItemData item) => item == EquippedBag || item == EquippedBodyArmor || item == EquippedShield;

        public int MaxFitCount(ItemData item)
        {
            if (item.Category == ItemCategory.Bag && EquippedBag == null) return 1; // 첫 가방은 바로 멘다
            if (item.Volume <= 0f) return int.MaxValue;
            return Mathf.FloorToInt((Capacity - CurrentVolume + 0.0001f) / item.Volume);
        }

        public bool CanFit(ItemData item, int count) => MaxFitCount(item) >= count;

        /// <summary>가능한 만큼 넣고 실제로 넣은 개수를 반환</summary>
        public int TryAdd(ItemData item, int count)
        {
            if (item == null || count <= 0) return 0;

            int added = Mathf.Min(count, MaxFitCount(item));
            if (added <= 0) return 0;

            var stack = FindStack(item);
            if (stack != null) stack.count += added;
            else stacks.Add(new ItemStack(item, added));

            AutoEquip(item);
            Recalculate();
            return added;
        }

        // 빈 슬롯이면 자동 장착
        private void AutoEquip(ItemData item)
        {
            switch (item.Category)
            {
                case ItemCategory.Bag:
                    if (EquippedBag == null || item.BagCapacity > EquippedBag.BagCapacity)
                    {
                        EquippedBag = item;
                        GameEvents.Message($"{item.DisplayName}을(를) 멨다. 용량 {Capacity:0}");
                    }
                    break;
                case ItemCategory.Armor:
                    if (item.ArmorSlot == ArmorSlot.Body && EquippedBodyArmor == null) EquipArmor(item);
                    else if (item.ArmorSlot == ArmorSlot.Shield && EquippedShield == null) EquipArmor(item);
                    break;
                case ItemCategory.Weapon:
                    if (EquippedWeapon == null && item is WeaponData w) Equip(w);
                    break;
            }
        }

        public bool Remove(ItemData item, int count = 1)
        {
            var stack = FindStack(item);
            if (stack == null || stack.count < count) return false;

            stack.count -= count;
            if (stack.count <= 0)
            {
                stacks.Remove(stack);
                if (item == EquippedWeapon) Equip(null);
                if (item == EquippedBag) EquippedBag = null;
                if (item == EquippedBodyArmor) EquippedBodyArmor = null;
                if (item == EquippedShield) EquippedShield = null;
            }

            Recalculate();
            return true;
        }

        private ItemStack FindStack(ItemData item)
        {
            for (int i = 0; i < stacks.Count; i++)
                if (stacks[i].item == item) return stacks[i];
            return null;
        }

        private void Recalculate()
        {
            float w = 0f, v = 0f;
            for (int i = 0; i < stacks.Count; i++)
            {
                var s = stacks[i];
                w += s.item.Weight * s.count;
                int volumeCount = IsWornItem(s.item) ? s.count - 1 : s.count;
                v += s.item.Volume * volumeCount;
            }
            CurrentWeight = w;
            CurrentVolume = v;
            Changed?.Invoke();
        }

        #endregion

        #region 조회

        public int Count(ItemData item)
        {
            var s = FindStack(item);
            return s != null ? s.count : 0;
        }

        public int CountCategory(ItemCategory category)
        {
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
                if (stacks[i].item.Category == category) total += stacks[i].count;
            return total;
        }

        /// <summary>식량 지불 등. 카테고리 아이템을 count 개 제거</summary>
        public bool RemoveCategory(ItemCategory category, int count)
        {
            if (CountCategory(category) < count) return false;

            for (int i = stacks.Count - 1; i >= 0 && count > 0; i--)
            {
                var s = stacks[i];
                if (s.item.Category != category) continue;
                int take = Mathf.Min(count, s.count);
                count -= take;
                Remove(s.item, take);
            }
            return true;
        }

        /// <summary>등급 계산용: 가지고 있는 아이템 가치 합계</summary>
        public int TotalScoreValue()
        {
            int total = 0;
            for (int i = 0; i < stacks.Count; i++) total += stacks[i].item.ScoreValue * stacks[i].count;
            return total;
        }

        public bool HasSharpWeapon()
        {
            for (int i = 0; i < stacks.Count; i++)
                if (stacks[i].item is WeaponData w && w.IsSharp) return true;
            return false;
        }

        public bool HasTool(ToolType tool)
        {
            for (int i = 0; i < stacks.Count; i++)
                if (stacks[i].item.Category == ItemCategory.Tool && stacks[i].item.ToolType == tool) return true;
            return false;
        }

        /// <summary>단축키 1~4 : 인벤토리 안 무기 순서대로</summary>
        public WeaponData GetWeaponByHotbar(int index)
        {
            int n = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i].item is WeaponData w)
                {
                    if (n == index) return w;
                    n++;
                }
            }
            return null;
        }

        #endregion

        #region 탄약

        public int GetReserveAmmo(AmmoType type)
        {
            if (type == AmmoType.None) return 0;
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                var s = stacks[i];
                if (s.item.Category == ItemCategory.Ammo && s.item.AmmoType == type) total += s.count;
            }
            return total;
        }

        public int ConsumeReserveAmmo(AmmoType type, int amount)
        {
            int taken = 0;
            for (int i = stacks.Count - 1; i >= 0 && taken < amount; i--)
            {
                var s = stacks[i];
                if (s.item.Category != ItemCategory.Ammo || s.item.AmmoType != type) continue;
                int take = Mathf.Min(amount - taken, s.count);
                taken += take;
                Remove(s.item, take);
            }
            return taken;
        }

        public int GetLoadedAmmo(WeaponData weapon)
        {
            return weapon != null && loadedAmmo.TryGetValue(weapon, out int n) ? n : 0;
        }

        public void SetLoadedAmmo(WeaponData weapon, int amount)
        {
            if (weapon == null) return;
            loadedAmmo[weapon] = amount;
            Changed?.Invoke();
        }

        #endregion

        #region 사용 / 장착 / 버리기

        public void Equip(WeaponData weapon)
        {
            if (EquippedWeapon == weapon) return;
            EquippedWeapon = weapon;
            WeaponEquipped?.Invoke(weapon);
            if (weapon != null) GameEvents.Message($"{weapon.DisplayName} 장착");
            Changed?.Invoke();
        }

        private void EquipArmor(ItemData armor)
        {
            if (armor.ArmorSlot == ArmorSlot.Body) EquippedBodyArmor = armor;
            else if (armor.ArmorSlot == ArmorSlot.Shield) EquippedShield = armor;
            GameEvents.Message($"{armor.DisplayName} 착용");
        }

        /// <summary>인벤토리 UI 에서 [E] 사용</summary>
        public void UseStack(int index)
        {
            if (index < 0 || index >= stacks.Count) return;
            var item = stacks[index].item;
            var stats = ctx.Stats;

            switch (item.Category)
            {
                case ItemCategory.Food:
                    stats.Eat(item.HungerRestore, item.StaminaRestore);
                    Fx.Play2D(SoundId.Eat);
                    GameEvents.Message($"{item.DisplayName}을(를) 먹었다");
                    Remove(item, 1);
                    break;

                case ItemCategory.Medical:
                    switch (item.MedicalType)
                    {
                        case MedicalType.Vaccine:
                            // 백신은 감염 상태에서만 사용 (아니면 대피소까지 보관)
                            if (stats.IsInfected) stats.UseVaccine();
                            else GameEvents.Message("감염되지 않았다. 백신은 대피소에 가져가면 최고 등급");
                            return;
                        case MedicalType.Bandage:
                            stats.ApplyBandage(item.HealAmount);
                            Fx.Play2D(SoundId.Bandage);
                            break;
                        case MedicalType.FirstAidKit:
                            stats.ApplyFirstAidKit(item.HealAmount);
                            ctx.Conditions.CureMuscleAche();
                            break;
                        default:
                            stats.Heal(item.HealAmount);
                            ctx.Conditions.CureMuscleAche();
                            GameEvents.Message($"{item.DisplayName} 복용. 체력 회복");
                            break;
                    }
                    Remove(item, 1);
                    break;

                case ItemCategory.Weapon:
                    var weapon = (WeaponData)item;
                    // 물린 팔다리가 있으면 날붙이 사용 = 절단 선택지
                    if (weapon.IsSharp && stats.HasAmputatableBite) stats.OfferInfectionTreatment();
                    else Equip(weapon);
                    break;

                case ItemCategory.Armor:
                    if (item == EquippedBodyArmor) EquippedBodyArmor = null;
                    else if (item == EquippedShield) EquippedShield = null;
                    else if (CanWear(item)) EquipArmor(item);
                    Recalculate();
                    break;

                case ItemCategory.Bag:
                    EquippedBag = item;
                    Recalculate();
                    break;

                default:
                    GameEvents.Message(string.IsNullOrEmpty(item.Description) ? item.DisplayName : item.Description);
                    break;
            }
        }

        // 장착하면 부피가 빠지므로 항상 가능. 다만 기존 장비가 가방으로 돌아갈 공간은 확인
        private bool CanWear(ItemData armor)
        {
            ItemData current = armor.ArmorSlot == ArmorSlot.Body ? EquippedBodyArmor : EquippedShield;
            if (current == null) return true;
            bool fits = CurrentVolume - armor.Volume + current.Volume <= Capacity + 0.0001f;
            if (!fits) GameEvents.Message("기존 장비를 넣을 공간이 없다");
            return fits;
        }

        /// <summary>특정 아이템을 지정 위치에 내려놓기 (조우 회피 시 두고 나오는 아이템)</summary>
        public bool DropItemAt(ItemData item, int count, Vector3 position)
        {
            if (!Remove(item, count)) return false;
            SpawnPickup(item, count, position);
            return true;
        }

        public void DropStack(int index, int count = 1)
        {
            if (index < 0 || index >= stacks.Count) return;
            var item = stacks[index].item;
            if (!Remove(item, count)) return;

            Vector3 pos = transform.position + transform.forward * 1f;
            SpawnPickup(item, count, pos);
            GameEvents.Message($"{item.DisplayName}을(를) 버렸다");
        }

        /// <summary>집주인 회피 시 아이템 1개를 두고 나온다. 없으면 null</summary>
        public ItemData DropRandomItem(Vector3 position)
        {
            if (stacks.Count == 0) return null;

            var item = stacks[UnityEngine.Random.Range(0, stacks.Count)].item;
            Remove(item, 1);
            SpawnPickup(item, 1, position);
            return item;
        }

        public void SpawnPickup(ItemData item, int count, Vector3 position)
        {
            if (pickupPrefab == null || item == null) return;

            // 바닥 위치 찾기
            if (Physics.Raycast(position + Vector3.up * 1.5f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore))
                position = hit.point + Vector3.up * 0.15f;

            var pickup = Instantiate(pickupPrefab, position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            pickup.Setup(item, count);
        }

        #endregion

        #region 저장

        public void Capture(InventorySave s)
        {
            s.stacks.Clear();
            foreach (var st in stacks) if (st.item != null) s.stacks.Add(new StackSave { item = st.item.name, count = st.count });
            s.loadedAmmo.Clear();
            foreach (var kv in loadedAmmo) if (kv.Key != null) s.loadedAmmo.Add(new StackSave { item = kv.Key.name, count = kv.Value });
            s.weapon = EquippedWeapon != null ? EquippedWeapon.name : null;
            s.bag = EquippedBag != null ? EquippedBag.name : null;
            s.bodyArmor = EquippedBodyArmor != null ? EquippedBodyArmor.name : null;
            s.shield = EquippedShield != null ? EquippedShield.name : null;
        }

        public void Restore(InventorySave s, GameDatabase db)
        {
            if (s == null || db == null) return;
            stacks.Clear();
            loadedAmmo.Clear();
            EquippedWeapon = null;

            foreach (var st in s.stacks)
            {
                var item = db.FindItem(st.item);
                if (item != null && st.count > 0) stacks.Add(new ItemStack(item, st.count));
            }
            foreach (var a in s.loadedAmmo)
                if (db.FindItem(a.item) is WeaponData w) loadedAmmo[w] = a.count;

            EquippedBag = db.FindItem(s.bag);
            EquippedBodyArmor = db.FindItem(s.bodyArmor);
            EquippedShield = db.FindItem(s.shield);
            Recalculate();

            var weapon = db.FindItem(s.weapon) as WeaponData;
            EquippedWeapon = weapon;
            WeaponEquipped?.Invoke(weapon);
            Changed?.Invoke();
        }

        #endregion
    }
}
