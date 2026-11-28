using UnityEngine;

namespace ZombieDice
{
    public enum WeaponType { Melee, Gun, Throwable }

    // 근접 공격 동작. 동작마다 연출과 효과가 다르다
    public enum AttackStyle
    {
        Push,      // 밀기 (맨손): 피해 없음, 큰 넉백
        Stab,      // 찌르기: 빠름, 머리 피해 보너스
        Swing,     // 휘두르기: 표준
        Overhead   // 내려치기: 느림, 몸통/다리에 맞아도 넘어뜨림
    }

    // 재장전 방식
    public enum ReloadStyle
    {
        Magazine,    // 탄창 통째로 교체 (AK47, PPSh-41)
        SingleRound  // 한 발씩 (리볼버, 펌프 샷건). 공격하면 중단
    }

    /// <summary>
    /// 근접무기 / 총기 / 투척무기 데이터.
    /// doorBreakPower: 0 = 문 못 부숨, 1 = 망치(3번), 2 = 빠루(2번), 3 = 해머(1번). 힘 7 이상이면 1번 감소.
    /// canPry: 철문(경찰서 무기고)을 비틀어 열 수 있는 도구 (빠루만)
    /// </summary>
    [CreateAssetMenu(menuName = "ZombieDice/Weapon", fileName = "Weapon_")]
    public class WeaponData : ItemData
    {
        [Header("무기 공통")]
        [SerializeField] private WeaponType weaponType = WeaponType.Melee;
        [SerializeField, Min(0f)] private float damage = 20f;
        [Tooltip("근접: 휘두르는 거리 / 총: 사거리")]
        [SerializeField, Min(0.5f)] private float range = 1.8f;
        [Tooltip("공격 간격(초)")]
        [SerializeField, Min(0.05f)] private float cooldown = 0.6f;
        [Tooltip("공격 시 발생하는 소음 반경(m)")]
        [SerializeField, Min(0f)] private float noiseRadius = 3f;
        [SerializeField, Min(0f)] private float staminaCost = 5f;
        [SerializeField] private AudioClip useSound;

        [Header("근접 전용")]
        [SerializeField] private AttackStyle attackStyle = AttackStyle.Swing;
        [Tooltip("날붙이 여부 (물린 부위 절단 가능)")]
        [SerializeField] private bool isSharp;
        [SerializeField, Range(0, 3)] private int doorBreakPower;
        [Tooltip("철문을 비틀어 열 수 있음 (빠루)")]
        [SerializeField] private bool canPry;
        [Tooltip("문고리 소음 판정 보정 (조용한 망치 +1)")]
        [SerializeField, Range(-2, 2)] private int doorNoiseBonus;

        [Header("총 전용")]
        [SerializeField] private AmmoType usesAmmo = AmmoType.None;
        [Tooltip("실제 총의 기본 장탄수")]
        [SerializeField, Min(1)] private int magazineSize = 6;
        [SerializeField] private ReloadStyle reloadStyle = ReloadStyle.Magazine;
        [Tooltip("Magazine: 전체 재장전 시간 / SingleRound: 한 발당 시간")]
        [SerializeField, Min(0.1f)] private float reloadTime = 1.6f;
        [Tooltip("탄 퍼짐 각도(도)")]
        [SerializeField, Range(0f, 15f)] private float spreadAngle = 1.5f;
        [Tooltip("한 번에 나가는 탄 수 (샷건 = 8)")]
        [SerializeField, Range(1, 12)] private int pelletCount = 1;
        [SerializeField] private bool isAutomatic;

        [Header("투척 전용")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField, Min(1f)] private float throwForce = 14f;

        public WeaponType WeaponType => weaponType;
        public float Damage => damage;
        public float Reach => range; // 근접 거리 또는 사거리
        public float Cooldown => cooldown;
        public float NoiseRadius => noiseRadius;
        public float StaminaCost => staminaCost;
        public AudioClip UseSound => useSound;
        public AttackStyle AttackStyle => attackStyle;
        public bool IsSharp => isSharp;
        public int DoorBreakPower => doorBreakPower;
        public bool CanPry => canPry;
        public int DoorNoiseBonus => doorNoiseBonus;
        public AmmoType UsesAmmo => usesAmmo;
        public int MagazineSize => magazineSize;
        public ReloadStyle ReloadStyle => reloadStyle;
        public float ReloadTime => reloadTime;
        public float SpreadAngle => spreadAngle;
        public int PelletCount => pelletCount;
        public bool IsAutomatic => isAutomatic;
        public GameObject ProjectilePrefab => projectilePrefab;
        public float ThrowForce => throwForce;
        public bool IsGun => weaponType == WeaponType.Gun;
    }
}
