using UnityEngine;

namespace ZombieDice
{
    public enum HitZone { Head, Body, Arm, Leg }

    // 공격 한 번의 정보
    public struct HitInfo
    {
        public float damage;
        public HitZone zone;          // Hitbox 가 채운다
        public Vector3 point;
        public Vector3 direction;
        public bool fromPlayer;       // 경험치/처치 통계 대상인지
        public bool isMelee;
        public AttackStyle style;     // 근접 동작 (밀기, 찌르기, 휘두르기, 내려치기)
    }

    /// <summary>
    /// 적의 부위 콜라이더. 맞은 부위를 EnemyController 에 전달한다.
    /// 좀비: 머리 = 피해, 다리 = 넘어짐, 몸통/팔 = 경직과 넉백
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Hitbox : MonoBehaviour
    {
        [SerializeField] private HitZone zone = HitZone.Body;
        [SerializeField] private EnemyController owner;

        public HitZone Zone => zone;
        public EnemyController Owner => owner;

        private void Awake()
        {
            if (owner == null) owner = GetComponentInParent<EnemyController>();
        }

        public void ReceiveHit(HitInfo info)
        {
            if (owner == null) return;
            info.zone = zone;
            owner.TakeHit(info);
        }
    }
}
