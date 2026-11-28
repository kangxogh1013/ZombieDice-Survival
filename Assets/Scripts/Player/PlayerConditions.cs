using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 주사위로 결정되는 상태이상.
    /// - 공포: 시작 뉴스, 덩치 좀비 목격, 시체 발견, 치명상, 포위, 밤. 보정: 정신력 / 무기 소지 / 밤에 손전등 / 치명상
    /// - 근육통: 연사 시 판정. 보정: 지구력
    /// - 보행 피로: 일정 거리마다 판정. 보정: 지구력, 오래 걸을수록 감점. 실패하면 멈춰서 쉬어야 함
    /// </summary>
    public class PlayerConditions : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext ctx;

        [Header("공포")]
        [Tooltip("공포 재판정 간격 (정신력이 높을수록 짧아짐)")]
        [SerializeField, Min(3f)] private float fearRecheckInterval = 20f;
        [SerializeField, Range(0.1f, 1f)] private float fearLookSensitivity = 0.6f;
        [Tooltip("공포 시 시점 반응성 (1 = 즉시, 낮을수록 굼뜸)")]
        [SerializeField, Range(0.02f, 1f)] private float fearLookResponse = 0.15f;
        [SerializeField, Range(1f, 2f)] private float fearAttackCooldownMultiplier = 1.3f;

        [Header("공포 - 포위")]
        [Tooltip("이 거리 안에 적대 좀비가 surroundCount 이상이면 공포 판정")]
        [SerializeField, Min(1f)] private float surroundRadius = 5f;
        [SerializeField, Range(2, 10)] private int surroundCount = 3;
        [SerializeField, Min(5f)] private float surroundCooldown = 60f;

        [Header("근육통 (연사)")]
        [SerializeField, Range(2, 30)] private int burstShotThreshold = 6;
        [SerializeField, Min(0.2f)] private float burstResetTime = 1.5f;
        [SerializeField, Min(1f)] private float muscleAcheDuration = 40f;
        [SerializeField, Range(1f, 4f)] private float acheSpreadMultiplier = 2f;
        [SerializeField, Range(1f, 3f)] private float acheReloadMultiplier = 1.5f;

        [Header("보행 피로")]
        [SerializeField, Min(10f)] private float walkCheckDistance = 120f;
        [SerializeField, Range(0, 5)] private int maxFatiguePenalty = 3;
        [SerializeField, Range(0.1f, 1f)] private float tiredSpeedMultiplier = 0.4f;
        [SerializeField, Min(1f)] private float restDuration = 6f;
        [SerializeField, Min(1f)] private float idleRecoveryTime = 20f;

        private float nextFearCheck;
        private float acheEndTime;
        private int burstCount;
        private float lastShotTime = -10f;
        private float walkAccum;
        private float restTimer;
        private float idleTimer;
        private float nextSurroundCheck;
        private float lastSurroundFear = -100f;

        public bool IsFeared { get; private set; }
        public bool HasMuscleAche { get; private set; }
        public bool NeedsRest { get; private set; }
        public int FatigueLevel { get; private set; }
        public float RestProgress => NeedsRest ? restTimer / restDuration : 0f;

        public float MoveSpeedMultiplier => NeedsRest ? tiredSpeedMultiplier : 1f;
        public bool CanSprint => !NeedsRest;
        public float LookSensitivityMultiplier => IsFeared ? fearLookSensitivity : 1f;
        public float LookResponsiveness => IsFeared ? fearLookResponse : 1f;
        public float AttackCooldownMultiplier => IsFeared ? fearAttackCooldownMultiplier : 1f;
        public float SpreadMultiplier => (HasMuscleAche ? acheSpreadMultiplier : 1f) * (IsFeared ? 1.3f : 1f);
        public float ReloadMultiplier => HasMuscleAche ? acheReloadMultiplier : 1f;

        private void Awake()
        {
            if (ctx == null) ctx = GetComponent<PlayerContext>();
        }

        private void OnEnable() => GameEvents.NightChanged += HandleNightChanged;
        private void OnDisable() => GameEvents.NightChanged -= HandleNightChanged;

        private void Update()
        {
            float now = Time.time; // 일시정지 중에는 진행 안 함

            if (IsFeared && now >= nextFearCheck)
            {
                var r = DiceSystem.Roll("공포 회복 판정", FearModifiers());
                if (r.success)
                {
                    IsFeared = false;
                    GameEvents.Message("숨을 고르고 정신을 차렸다");
                }
                else nextFearCheck = now + FearInterval;
            }

            if (HasMuscleAche && now >= acheEndTime)
            {
                HasMuscleAche = false;
                GameEvents.Message("근육통이 풀렸다");
            }

            if (now >= nextSurroundCheck)
            {
                nextSurroundCheck = now + 1f;
                CheckSurrounded(now);
            }

            UpdateRest(Time.deltaTime);
        }

        #region 공포

        private float FearInterval => fearRecheckInterval * ctx.Progression.FearIntervalMultiplier;

        // 공포 판정 보정: 정신력, 무기 소지 +1, 밤에 손전등 +1, 치명상 -1
        private DiceModifier[] FearModifiers()
        {
            bool armed = ctx.Inventory.EquippedWeapon != null;
            bool lightAtNight = WorldState.IsNight && ctx.ViewEffects != null && ctx.ViewEffects.FlashlightOn;
            return new[]
            {
                ctx.Progression.Mod(StatType.Willpower),
                new DiceModifier("무기 소지", armed ? 1 : 0),
                new DiceModifier("손전등", lightAtNight ? 1 : 0),
                new DiceModifier("치명상", ctx.Stats.IsCritical ? -1 : 0)
            };
        }

        public void TriggerFear(string reason)
        {
            if (IsFeared || ctx.Stats.IsDead) return; // 이미 공포 상태면 중복 판정 안 함

            var r = DiceSystem.Roll($"공포 판정 - {reason}", FearModifiers());
            if (r.success)
            {
                GameEvents.Message("떨리지만 정신을 붙잡았다");
                return;
            }

            IsFeared = true;
            nextFearCheck = Time.time + FearInterval;
            GameEvents.Message("공포에 질렸다! 시야가 좁아지고 몸이 굳는다");
        }

        private void CheckSurrounded(float now)
        {
            if (now - lastSurroundFear < surroundCooldown) return;

            int count = 0;
            float sqr = surroundRadius * surroundRadius;
            var list = EnemyController.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e.IsDead || e.Data == null || e.Data.IsHuman || !e.IsHostile) continue;
                if ((e.transform.position - transform.position).sqrMagnitude <= sqr) count++;
            }

            if (count < surroundCount) return;
            lastSurroundFear = now;
            TriggerFear("좀비에게 포위");
        }

        private void HandleNightChanged(bool night)
        {
            if (night) TriggerFear("어둠이 내렸다");
        }

        #endregion

        #region 근육통

        public void RegisterShot()
        {
            float now = Time.time;
            if (now - lastShotTime > burstResetTime) burstCount = 0;
            lastShotTime = now;
            burstCount++;

            if (burstCount < burstShotThreshold || HasMuscleAche) return;
            burstCount = 0;

            var r = DiceSystem.Roll("연사 근육통 판정", ctx.Progression.Mod(StatType.Endurance));
            if (!r.success) ApplyMuscleAche();
        }

        public void ApplyMuscleAche()
        {
            HasMuscleAche = true;
            acheEndTime = Time.time + muscleAcheDuration;
            GameEvents.Message("팔에 근육통이 왔다. 조준이 흔들린다 (약으로 회복 가능)");
        }

        public void CureMuscleAche()
        {
            if (!HasMuscleAche) return;
            HasMuscleAche = false;
            GameEvents.Message("근육통이 가라앉았다");
        }

        #endregion

        #region 보행 피로

        public void AddWalkDistance(float distance, bool sprinting)
        {
            if (NeedsRest) return;

            walkAccum += distance * (sprinting ? 1.5f : 1f);
            if (walkAccum < walkCheckDistance) return;
            walkAccum = 0f;

            // 높은 숫자가 성공. 오래 걸을수록 감점 (0, -1, -2, -3)
            int penalty = -Mathf.Min(FatigueLevel, maxFatiguePenalty);
            FatigueLevel = Mathf.Min(FatigueLevel + 1, maxFatiguePenalty + 1);

            var r = DiceSystem.Roll("장거리 보행 판정",
                ctx.Progression.Mod(StatType.Endurance),
                new DiceModifier("누적 피로", penalty));
            if (r.success) return;

            NeedsRest = true;
            restTimer = 0f;
            GameEvents.Message($"다리가 풀렸다. 멈춰서 {restDuration:0}초간 쉬어야 한다");
        }

        private void UpdateRest(float dt)
        {
            bool moving = ctx.Motor != null && ctx.Motor.IsMoving;

            if (NeedsRest)
            {
                if (moving) return;
                restTimer += dt;
                if (restTimer < restDuration) return;
                NeedsRest = false;
                FatigueLevel = Mathf.Max(0, FatigueLevel - 2);
                GameEvents.Message("휴식 완료. 다시 걸을 수 있다");
                return;
            }

            if (moving) idleTimer = 0f;
            else
            {
                idleTimer += dt;
                if (idleTimer >= idleRecoveryTime && FatigueLevel > 0)
                {
                    FatigueLevel--;
                    idleTimer = 0f;
                }
            }
        }

        #endregion

        [ContextMenu("디버그: 공포 판정")]
        private void DebugFear() => TriggerFear("디버그");

        [ContextMenu("디버그: 근육통 적용")]
        private void DebugAche() => ApplyMuscleAche();
    }
}
