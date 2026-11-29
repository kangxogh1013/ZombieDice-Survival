using System;
using UnityEngine;

namespace ZombieDice
{
    public enum ItemCategory { Food, Medical, Weapon, Armor, Ammo, Tool, Bag, Quest, Crafting, Misc }
    // 실제 탄종 기준
    public enum AmmoType { None, Special38, Gauge12, Rifle762x39, Tokarev762x25 }
    public enum ArmorSlot { None, Body, Shield }
    // FirstAidKit: 모든 부상 치료 / Vaccine: 감염 치료 (대피소에 가져가면 점수)
    public enum MedicalType { None, Bandage, Medicine, FirstAidKit, Vaccine }
    public enum ToolType { None, Flashlight, Lighter }

    /// <summary>
    /// 모든 아이템의 공통 데이터. 무기는 WeaponData 가 상속한다.
    /// 수치는 인스펙터(에셋)에서만 수정하고 코드에서는 읽기만 한다.
    /// </summary>
    [CreateAssetMenu(menuName = "ZombieDice/Item", fileName = "Item_")]
    public class ItemData : ScriptableObject
    {
        [Header("기본 정보")]
        [SerializeField] private string displayName = "아이템";
        [SerializeField, TextArea(2, 4)] private string description;
        [SerializeField] private ItemCategory category = ItemCategory.Misc;
        [Tooltip("월드에 떨어져 있을 때 큐브 색 (그레이박스용)")]
        [SerializeField] private Color worldColor = Color.white;
        [Tooltip("인벤토리 아이콘")]
        [SerializeField] private Sprite icon;
        [Tooltip("바닥에 떨어졌을 때 보여줄 모델 (비우면 아이콘 판 + 색 상자)")]
        [SerializeField] private GameObject worldModel;
        [Tooltip("탈출 시 등급 계산에 쓰이는 가치 (개당)")]
        [SerializeField, Min(0)] private int scoreValue = 1;

        [Header("무게 / 부피")]
        [Tooltip("kg. 총 무게가 쾌적 무게를 넘으면 이동속도 감소, 스태미나 소모 증가")]
        [SerializeField, Min(0f)] private float weight = 0.5f;
        [Tooltip("가방 용량을 차지하는 부피 (개당)")]
        [SerializeField, Min(0f)] private float volume = 1f;

        [Header("식량")]
        [SerializeField, Range(0f, 100f)] private float hungerRestore;
        [SerializeField, Range(0f, 100f)] private float staminaRestore;

        [Header("치료")]
        [SerializeField] private MedicalType medicalType = MedicalType.None;
        [SerializeField, Range(0f, 100f)] private float healAmount;

        [Header("방어구")]
        [SerializeField] private ArmorSlot armorSlot = ArmorSlot.None;
        [Tooltip("받는 피해 감소율")]
        [SerializeField, Range(0f, 0.9f)] private float damageReduction;
        [Tooltip("물림 확률 감소율")]
        [SerializeField, Range(0f, 1f)] private float biteProtection;

        [Header("탄약 (Ammo 카테고리)")]
        [SerializeField] private AmmoType ammoType = AmmoType.None;

        [Header("가방 (Bag 카테고리)")]
        [Tooltip("장착 시 늘어나는 용량")]
        [SerializeField, Min(0f)] private float bagCapacity;

        [Header("도구 (Tool 카테고리)")]
        [SerializeField] private ToolType toolType = ToolType.None;

        public string DisplayName => displayName;
        public string Description => description;
        public ItemCategory Category => category;
        public Color WorldColor => worldColor;
        public Sprite Icon => icon;
        public GameObject WorldModel => worldModel;
        public int ScoreValue => scoreValue;
        public float Weight => weight;
        public float Volume => volume;
        public float HungerRestore => hungerRestore;
        public float StaminaRestore => staminaRestore;
        public MedicalType MedicalType => medicalType;
        public float HealAmount => healAmount;
        public ArmorSlot ArmorSlot => armorSlot;
        public float DamageReduction => damageReduction;
        public float BiteProtection => biteProtection;
        public AmmoType AmmoType => ammoType;
        public float BagCapacity => bagCapacity;
        public ToolType ToolType => toolType;
    }

    // 아이템 + 개수 묶음 (인벤토리, 상자 내용물에 사용)
    [Serializable]
    public class ItemStack
    {
        public ItemData item;
        [Min(1)] public int count = 1;

        public ItemStack() { }

        public ItemStack(ItemData item, int count)
        {
            this.item = item;
            this.count = count;
        }
    }
}
