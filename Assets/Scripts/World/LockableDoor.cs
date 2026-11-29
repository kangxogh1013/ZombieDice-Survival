using UnityEngine;

namespace ZombieDice
{
    public enum DoorLock
    {
        None,    // 잠기지 않음
        Handle,  // 문고리 잠금: 망치류로 부순다 (망치 3번, 빠루 2번, 해머 1번, 힘 7 이상 -1)
        Steel    // 철문: 빠루로 비틀어 열거나 열쇠로 연다 (다른 도구 불가)
    }

    /// <summary>
    /// 열고 닫는 문. 부수거나 비틀 때마다 소음 주사위:
    /// 4 이상 조용히 / 3 이하 큰 소리 -> 좀비가 몰려온다.
    /// 보정: 힘, 조용한 도구(+1), 근처에 좀비가 있으면 -1
    /// </summary>
    public class LockableDoor : MonoBehaviour, IInteractable, ISaveable
    {
        [Header("구조")]
        [Tooltip("회전시킬 경첩 Transform")]
        [SerializeField] private Transform hinge;
        [SerializeField, Range(30f, 150f)] private float openAngle = 95f;
        [Tooltip("초당 회전 각도")]
        [SerializeField, Min(10f)] private float openSpeed = 240f;
        [SerializeField] private string doorName = "문";

        [Header("잠금")]
        [SerializeField] private DoorLock lockType = DoorLock.None;
        [Tooltip("문고리: 망치(파워 1) 기준 타격 수")]
        [SerializeField, Range(1, 5)] private int baseHitsToBreak = 3;
        [Tooltip("철문: 빠루로 비트는 횟수")]
        [SerializeField, Range(1, 5)] private int pryAttempts = 2;
        [Tooltip("이 힘 이상이면 필요 횟수 -1")]
        [SerializeField, Range(1, 10)] private int strongStrength = 7;
        [Tooltip("철문 열쇠 (가지고 있으면 바로 열림)")]
        [SerializeField] private ItemData keyItem;
        [SerializeField, Min(0.1f)] private float hitInterval = 0.6f;
        [SerializeField, Min(0f)] private float hitStaminaCost = 6f;

        [Header("소음")]
        [SerializeField, Min(0f)] private float handleFailNoise = 28f;
        [SerializeField, Min(0f)] private float steelFailNoise = 40f;
        [Tooltip("이 거리 안에 좀비가 있으면 판정 -1")]
        [SerializeField, Min(0f)] private float nearbyZombieRadius = 15f;

        private int hitsDone;
        private bool isOpen;
        private float currentAngle;
        private float nextHitTime;

        public bool IsLocked => lockType != DoorLock.None;

        private void Awake()
        {
            if (hinge == null) hinge = transform;
        }

        private void Update()
        {
            float target = isOpen ? openAngle : 0f;
            if (Mathf.Approximately(currentAngle, target)) return;

            currentAngle = Mathf.MoveTowards(currentAngle, target, openSpeed * Time.deltaTime);
            hinge.localRotation = Quaternion.Euler(0f, currentAngle, 0f);
        }

        private bool IsStrong(PlayerContext ctx) => ctx.Progression.Get(StatType.Strength) >= strongStrength;

        public int RequiredHits(PlayerContext ctx)
        {
            int bonus = IsStrong(ctx) ? 1 : 0;
            if (lockType == DoorLock.Steel) return Mathf.Max(1, pryAttempts - bonus);

            var w = ctx.Inventory.EquippedWeapon;
            int power = w != null ? w.DoorBreakPower : 0;
            return Mathf.Clamp(baseHitsToBreak - (power - 1) - bonus, 1, baseHitsToBreak);
        }

        private bool HasKey(PlayerContext ctx) => keyItem != null && ctx.Inventory.Count(keyItem) > 0;

        public string GetPrompt(PlayerContext ctx)
        {
            var w = ctx.Inventory.EquippedWeapon;
            switch (lockType)
            {
                case DoorLock.Handle:
                    if (w != null && w.DoorBreakPower > 0)
                        return $"[E] 문고리 부수기 ({hitsDone}/{RequiredHits(ctx)}) - {w.DisplayName}";
                    return $"{doorName} - 잠겨 있다 (망치 같은 도구를 들어야 한다)";

                case DoorLock.Steel:
                    if (HasKey(ctx)) return $"[E] 열쇠로 {doorName} 열기";
                    if (w != null && w.CanPry) return $"[E] 빠루로 {doorName} 비틀기 ({hitsDone}/{RequiredHits(ctx)})";
                    return $"{doorName} - 빠루로 비틀어 열거나 열쇠가 필요하다";

                default:
                    return isOpen ? $"[E] {doorName} 닫기" : $"[E] {doorName} 열기";
            }
        }

        public void Interact(PlayerContext ctx)
        {
            if (lockType == DoorLock.None)
            {
                isOpen = !isOpen;
                Fx.Play(SoundId.DoorOpen, transform.position, 0.7f);
            }
            else TryBreak(ctx);
        }

        /// <summary>잠긴 문 1회 시도 (문고리 부수기 / 철문 비틀기 / 열쇠). 실제로 시도했으면 true</summary>
        public bool TryBreak(PlayerContext ctx)
        {
            if (!IsLocked || Time.time < nextHitTime) return false;

            if (lockType == DoorLock.Steel && HasKey(ctx))
            {
                Unlock("열쇠로 철문을 열었다");
                return true;
            }

            var w = ctx.Inventory.EquippedWeapon;
            bool usable = lockType == DoorLock.Steel ? w != null && w.CanPry : w != null && w.DoorBreakPower > 0;
            if (!usable)
            {
                Fx.Play(SoundId.DoorLocked, transform.position, 0.8f);
                GameEvents.Message(lockType == DoorLock.Steel ? "철문은 빠루로만 비틀 수 있다" : "부술 도구가 없다");
                return false;
            }

            nextHitTime = Time.time + hitInterval;
            ctx.Stats.ConsumeStamina(hitStaminaCost);
            ctx.Combat.PlaySwing(w.AttackStyle);
            hitsDone++;
            Fx.Play(lockType == DoorLock.Steel ? SoundId.MetalDoorPry : SoundId.DoorHit, transform.position);
            Fx.Spawn(lockType == DoorLock.Steel ? EffectId.Sparks : EffectId.Dust, transform.position + Vector3.up * 1f, -transform.forward);
            Fx.Shake(0.12f, 0.12f);

            string reason = lockType == DoorLock.Steel ? "철문 비틀기 소음 판정" : "문고리 타격 소음 판정";
            var r = DiceSystem.Roll(reason,
                ctx.Progression.Mod(StatType.Strength),
                new DiceModifier("조용한 도구", w.DoorNoiseBonus),
                new DiceModifier("근처 좀비", ZombieNearby() ? -1 : 0));

            if (r.success) GameEvents.Message("조용히 처리했다");
            else
            {
                NoiseSystem.Emit(transform.position, lockType == DoorLock.Steel ? steelFailNoise : handleFailNoise);
                GameEvents.Message("쾅! 큰 소리가 울렸다. 좀비가 몰려온다");
            }

            if (hitsDone >= RequiredHits(ctx))
                Unlock(lockType == DoorLock.Steel ? "철문이 비틀려 열렸다" : "문고리가 부서졌다");
            return true;
        }

        private void Unlock(string message)
        {
            Fx.Play(SoundId.DoorBreak, transform.position);
            lockType = DoorLock.None;
            isOpen = true;
            GameEvents.Message(message);
        }

        private bool ZombieNearby()
        {
            float sqr = nearbyZombieRadius * nearbyZombieRadius;
            var list = EnemyController.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (!e.IsDead && e.IsZombie && (e.transform.position - transform.position).sqrMagnitude <= sqr) return true;
            }
            return false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = lockType == DoorLock.None ? Color.green : lockType == DoorLock.Steel ? Color.gray : Color.red;
            var h = hinge != null ? hinge : transform;
            Gizmos.DrawWireSphere(h.position + Vector3.up * 1.1f, 0.12f);
        }

        #region 저장

        [System.Serializable]
        private class State { public int lockType; public bool open; public int hits; }

        public string SaveKey => SaveId.KeyFor(this);
        public string CaptureState() => JsonUtility.ToJson(new State { lockType = (int)lockType, open = isOpen, hits = hitsDone });

        public void RestoreState(string json)
        {
            var s = JsonUtility.FromJson<State>(json);
            lockType = (DoorLock)s.lockType;
            isOpen = s.open;
            hitsDone = s.hits;
            currentAngle = isOpen ? openAngle : 0f;
            if (hinge != null) hinge.localRotation = Quaternion.Euler(0f, currentAngle, 0f);
        }

        #endregion
    }
}
