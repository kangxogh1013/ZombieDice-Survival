using System;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 체력 / 부위별 부상 / 물림-감염-절단 / 스태미나 / 배고픔.
    /// 이동속도, 공격속도 등 부상 패널티를 배율로 제공한다. (힘 등 스탯은 PlayerProgression)
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext ctx;

        [Header("체력")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [Tooltip("체력이 이 비율 아래로 떨어지면 공포 판정")]
        [SerializeField, Range(0.05f, 0.9f)] private float criticalHealthRatio = 0.3f;

        [Header("스태미나 (지구력 1당 +8)")]
        [SerializeField, Min(1f)] private float baseMaxStamina = 100f;
        [SerializeField, Min(0f)] private float staminaRegenPerSec = 12f;
        [Tooltip("스태미나 사용 후 회복이 시작되기까지 대기(초)")]
        [SerializeField, Min(0f)] private float staminaRegenDelay = 1f;

        [Header("배고픔")]
        [SerializeField, Min(1f)] private float maxHunger = 100f;
        [SerializeField, Min(0f)] private float hungerDecayPerMinute = 4f;
        [SerializeField, Min(0f)] private float starvationDamagePerSec = 0.5f;

        [Header("부위 부상 기준 (누적 피해)")]
        [SerializeField, Min(1f)] private float headInjuryThreshold = 30f;
        [SerializeField, Min(1f)] private float torsoInjuryThreshold = 50f;
        [SerializeField, Min(1f)] private float limbInjuryThreshold = 35f;

        [Header("감염 / 절단")]
        [Tooltip("물린 뒤 좀비가 되기까지 시간(초)")]
        [SerializeField, Min(10f)] private float infectionDuration = 180f;
        [SerializeField, Min(0f)] private float amputationDamage = 25f;
        [Tooltip("백신 아이템 (물렸을 때 사용 선택지)")]
        [SerializeField] private ItemData vaccineItem;

        private float health;
        private float stamina;
        private float hunger;
        private float lastStaminaUseTime;
        private float infectionTimer = -1f;
        private bool criticalFearArmed = true;
        private BodyPartState[] parts;

        public event Action<BodyPart> PartInjured;
        public event Action<BodyPart> Bitten;

        public float Health => health;
        public float MaxHealth => maxHealth;
        public float Stamina => stamina;
        public float MaxStamina => baseMaxStamina + (ctx.Progression != null ? ctx.Progression.StaminaBonus : 0f);
        public float Hunger => hunger;
        public bool IsDead { get; private set; }
        public bool IsInfected => infectionTimer >= 0f;
        public float InfectionRemaining => Mathf.Max(0f, infectionTimer);
        public BodyPartState GetPart(BodyPart p) => parts[(int)p];
        public int PartCount => parts.Length;

        #region 부상 패널티 배율

        public float MoveSpeedMultiplier => Mathf.Max(0.2f, LegMultiplier(BodyPart.LeftLeg) * LegMultiplier(BodyPart.RightLeg));

        private float LegMultiplier(BodyPart leg)
        {
            var s = parts[(int)leg];
            if (s.amputated) return 0.4f;
            if (s.injured) return 0.6f;
            return 1f;
        }

        public bool CanSprint => !IsLegImpaired(BodyPart.LeftLeg) && !IsLegImpaired(BodyPart.RightLeg);
        public bool CanJump => CanSprint;
        private bool IsLegImpaired(BodyPart leg) => parts[(int)leg].injured || parts[(int)leg].amputated;

        // 공격 쿨다운 배율 (팔 부상 시 느려짐)
        public float AttackCooldownMultiplier => ArmMultiplier(BodyPart.LeftArm, 1.4f, 1.8f) * ArmMultiplier(BodyPart.RightArm, 1.4f, 1.8f);

        // 탄 퍼짐 배율 (팔 부상 시 조준 불안정)
        public float AimSpreadMultiplier => ArmMultiplier(BodyPart.LeftArm, 1.8f, 3f) * ArmMultiplier(BodyPart.RightArm, 1.8f, 3f);

        private float ArmMultiplier(BodyPart arm, float injuredMul, float amputatedMul)
        {
            var s = parts[(int)arm];
            if (s.amputated) return amputatedMul;
            if (s.injured) return injuredMul;
            return 1f;
        }

        public bool IsHeadInjured => parts[(int)BodyPart.Head].injured;
        public bool IsCritical => health / maxHealth <= criticalHealthRatio;

        private float StaminaRegenMultiplier
        {
            get
            {
                float m = parts[(int)BodyPart.Torso].injured ? 0.5f : 1f;
                if (hunger <= 0f) m *= 0.3f;
                else if (hunger < 30f) m *= 0.6f;
                return m * ctx.Progression.StaminaRegenMultiplier;
            }
        }

        #endregion

        private void Awake()
        {
            if (ctx == null) ctx = GetComponent<PlayerContext>();

            health = maxHealth;
            stamina = baseMaxStamina;
            hunger = maxHunger;

            var values = (BodyPart[])Enum.GetValues(typeof(BodyPart));
            parts = new BodyPartState[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                var p = values[i];
                parts[i] = new BodyPartState
                {
                    part = p,
                    injuryThreshold = p == BodyPart.Head ? headInjuryThreshold
                                    : p == BodyPart.Torso ? torsoInjuryThreshold
                                    : limbInjuryThreshold
                };
            }
        }

        private void Start() => stamina = MaxStamina; // 시작 스탯(지구력) 반영

        private void Update()
        {
            if (IsDead) return;
            float dt = Time.deltaTime;

            hunger = Mathf.Max(0f, hunger - hungerDecayPerMinute * Difficulty.HungerRate / 60f * dt);
            if (hunger <= 0f) ApplyRawDamage(starvationDamagePerSec * dt, GameEndReason.Died);

            if (Time.time - lastStaminaUseTime >= staminaRegenDelay)
                stamina = Mathf.Min(MaxStamina, stamina + staminaRegenPerSec * StaminaRegenMultiplier * dt);

            if (infectionTimer >= 0f)
            {
                infectionTimer -= dt;
                if (infectionTimer <= 0f)
                {
                    GameEvents.Message("감염이 온몸에 퍼졌다...");
                    Die(GameEndReason.Infected);
                }
            }

            // 체력이 다시 절반 이상이면 치명상 공포 판정 재무장
            if (!criticalFearArmed && health / maxHealth > 0.5f) criticalFearArmed = true;
        }

        #region 피해 / 물림

        /// <summary>적 공격 명중. 방어구 적용 후 체력, 부위 피해, 물림 판정.</summary>
        public void TakeHit(float damage, BodyPart part, float biteChance, string sourceName)
        {
            if (IsDead) return;

            if (parts[(int)part].amputated) part = BodyPart.Torso; // 이미 잘린 부위는 몸통으로

            var inv = ctx.Inventory;
            float reduction = inv != null ? inv.DamageReduction : 0f;
            float biteProtection = inv != null ? inv.BiteProtection : 0f;

            float final = damage * (1f - reduction);
            var state = parts[(int)part];
            state.damage += final;
            GameEvents.Message($"{sourceName}에게 {BodyPartUtil.Korean(part)}을(를) 맞았다 (-{final:0})");

            if (!state.injured && state.damage >= state.injuryThreshold)
            {
                state.injured = true;
                PartInjured?.Invoke(part);
                GameEvents.Message($"{BodyPartUtil.Korean(part)} 부상! 붕대로 치료해야 한다");
            }

            // 피격 연출
            Fx.Play2D(SoundId.PlayerHurt, 0.9f);
            Fx.Hurt(final / 25f);
            Fx.Shake(Mathf.Clamp(final / 30f, 0.15f, 0.6f), 0.25f);

            if (biteChance > 0f && UnityEngine.Random.value < biteChance * Difficulty.BiteChance * (1f - biteProtection))
                ApplyBite(part);

            ApplyRawDamage(final, GameEndReason.Died);

            // 치명상 공포 판정 (한 번 발동 후 체력이 50% 이상 회복되면 다시 가능)
            if (!IsDead && criticalFearArmed && IsCritical)
            {
                criticalFearArmed = false;
                ctx.Conditions.TriggerFear("치명상");
            }
        }

        private float lastEnvMessageTime = -10f;

        /// <summary>불길 등 부위와 무관한 지속 피해 (메시지는 2초에 한 번)</summary>
        public void TakeEnvironmentDamage(float amount, string sourceName)
        {
            if (IsDead || amount <= 0f) return;
            if (Time.time - lastEnvMessageTime > 2f)
            {
                lastEnvMessageTime = Time.time;
                GameEvents.Message($"{sourceName}에 데이고 있다!");
            }
            ApplyRawDamage(amount, GameEndReason.Died);
        }

        private void ApplyRawDamage(float amount, GameEndReason reasonIfDead)
        {
            health -= amount;
            if (health <= 0f) Die(reasonIfDead);
        }

        public void ApplyBite(BodyPart part)
        {
            if (IsDead) return;

            parts[(int)part].bitten = true;
            Fx.Play2D(SoundId.PlayerBite);
            Fx.Hurt(1f);
            if (infectionTimer < 0f) infectionTimer = infectionDuration;
            Bitten?.Invoke(part);
            GameEvents.Message($"{BodyPartUtil.Korean(part)}을(를) 물렸다! 감염까지 {Mathf.CeilToInt(infectionTimer)}초");

            OfferInfectionTreatment();
        }

        public bool HasAmputatableBite => FindBittenLimb(out _);
        private bool HasVaccine => vaccineItem != null && ctx.Inventory.Count(vaccineItem) > 0;

        private bool FindBittenLimb(out BodyPart limb)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                var s = parts[i];
                if (s.bitten && !s.amputated && BodyPartUtil.IsLimb(s.part))
                {
                    limb = s.part;
                    return true;
                }
            }
            limb = BodyPart.Torso;
            return false;
        }

        /// <summary>감염 대처 선택지: 절단(팔다리) / 백신 사용 / 그냥 두기. 인벤토리에서 날붙이를 사용해도 열린다.</summary>
        public void OfferInfectionTreatment()
        {
            if (!IsInfected) return;

            bool limb = FindBittenLimb(out var limbPart);
            bool hasBlade = ctx.Inventory.HasSharpWeapon();
            string partName = BodyPartUtil.Korean(limbPart);

            var req = new ChoiceRequest
            {
                title = "물렸다 - 감염 진행 중",
                body = $"감염까지 {Mathf.CeilToInt(InfectionRemaining)}초.\n" +
                       (limb ? $"물린 {partName}을(를) 잘라내면 살 수 있지만 영구히 잃는다. (날붙이 {(hasBlade ? "있음" : "없음")})\n"
                             : "머리/몸통은 잘라낼 수 없다.\n") +
                       (HasVaccine ? "백신을 쓰면 완치되지만, 대피소에 가져갈 백신이 사라진다." : "백신이 있다면 완치할 수 있다.")
            };

            if (limb)
            {
                if (hasBlade) req.options.Add(new ChoiceOption($"{partName} 절단한다", () => Amputate(limbPart)));
                else req.options.Add(new ChoiceOption("절단한다 (날붙이가 없어 불가)", () => GameEvents.Message("자를 도구가 없다!")));
            }
            if (HasVaccine)
                req.options.Add(new ChoiceOption("백신을 사용한다 (등급 점수 포기)", UseVaccine));

            req.options.Add(new ChoiceOption("그냥 둔다", () => GameEvents.Message("감염이 서서히 퍼진다...")));
            GameEvents.RequestChoice(req);
        }

        public void UseVaccine()
        {
            if (!HasVaccine) return;
            ctx.Inventory.Remove(vaccineItem, 1);
            CureInfection();
            GameEvents.Message("백신을 투여했다. 감염이 멈췄다");
        }

        public void Amputate(BodyPart part)
        {
            var state = parts[(int)part];
            if (state.amputated) return;

            state.amputated = true;
            state.injured = true;
            state.bitten = false;
            GameEvents.Message($"{BodyPartUtil.Korean(part)}을(를) 잘라냈다. 영구 패널티가 적용된다");

            bool stillBitten = false;
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].bitten && !parts[i].amputated) stillBitten = true;
            if (!stillBitten) infectionTimer = -1f;

            ApplyRawDamage(amputationDamage, GameEndReason.Died);
        }

        public void CureInfection()
        {
            infectionTimer = -1f;
            for (int i = 0; i < parts.Length; i++) parts[i].bitten = false;
        }

        #endregion

        #region 회복 (손재주가 높을수록 회복량 증가)

        public void Heal(float amount)
        {
            if (IsDead) return;
            health = Mathf.Min(maxHealth, health + amount * ctx.Progression.HealMultiplier);
        }

        /// <summary>붕대: 가장 심한 부상 부위 하나를 치료</summary>
        public bool ApplyBandage(float healAmount)
        {
            BodyPartState worst = null;
            for (int i = 0; i < parts.Length; i++)
            {
                var s = parts[i];
                if (s.injured && !s.amputated && (worst == null || s.damage > worst.damage)) worst = s;
            }

            Heal(healAmount);
            if (worst == null)
            {
                GameEvents.Message("붕대를 감았다 (치료할 부상 없음)");
                return false;
            }

            worst.injured = false;
            worst.damage = 0f;
            GameEvents.Message($"{BodyPartUtil.Korean(worst.part)} 부상을 치료했다");
            return true;
        }

        /// <summary>응급처치 키트: 모든 부상 치료</summary>
        public void ApplyFirstAidKit(float healAmount)
        {
            Heal(healAmount);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].amputated) continue;
                parts[i].injured = false;
                parts[i].damage = 0f;
            }
            GameEvents.Message("응급처치로 모든 부상을 치료했다");
        }

        public void Eat(float hungerAmount, float staminaAmount)
        {
            hunger = Mathf.Min(maxHunger, hunger + hungerAmount);
            stamina = Mathf.Min(MaxStamina, stamina + staminaAmount);
        }

        public void ConsumeStamina(float amount)
        {
            stamina = Mathf.Max(0f, stamina - amount);
            lastStaminaUseTime = Time.time;
        }

        #endregion

        private void Die(GameEndReason reason)
        {
            if (IsDead) return;
            IsDead = true;
            health = 0f;
            GameEvents.RequestGameEnd(reason);
        }

        #region 디버그

        [ContextMenu("디버그: 왼팔 물림")]
        private void DebugBiteArm() => ApplyBite(BodyPart.LeftArm);

        [ContextMenu("디버그: 오른다리 부상")]
        private void DebugInjureLeg() => TakeHit(limbInjuryThreshold + 1f, BodyPart.RightLeg, 0f, "디버그");

        [ContextMenu("디버그: 완전 회복")]
        private void DebugFullHeal()
        {
            health = maxHealth;
            stamina = MaxStamina;
            hunger = maxHunger;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].injured = parts[i].amputated;
                parts[i].damage = 0f;
            }
        }

        #endregion

        #region 저장

        public void Capture(StatsSave s)
        {
            s.health = health;
            s.stamina = stamina;
            s.hunger = hunger;
            s.infectionTimer = infectionTimer;
            s.criticalFearArmed = criticalFearArmed;
            s.parts.Clear();
            foreach (var p in parts)
            {
                s.parts.Add(new BodyPartState
                {
                    part = p.part, damage = p.damage, injuryThreshold = p.injuryThreshold,
                    injured = p.injured, amputated = p.amputated, bitten = p.bitten
                });
            }
        }

        public void Restore(StatsSave s)
        {
            if (s == null) return;
            health = Mathf.Clamp(s.health, 1f, maxHealth);
            stamina = Mathf.Clamp(s.stamina, 0f, MaxStamina);
            hunger = Mathf.Clamp(s.hunger, 0f, maxHunger);
            infectionTimer = s.infectionTimer;
            criticalFearArmed = s.criticalFearArmed;
            foreach (var saved in s.parts)
            {
                int i = (int)saved.part;
                if (i < 0 || i >= parts.Length) continue;
                parts[i].damage = saved.damage;
                parts[i].injured = saved.injured;
                parts[i].amputated = saved.amputated;
                parts[i].bitten = saved.bitten;
            }
        }

        #endregion
    }
}
