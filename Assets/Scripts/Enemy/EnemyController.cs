using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ZombieDice
{
    /// <summary>
    /// 좀비 / 사람 공용 AI.
    /// - 진영: 좀비는 플레이어와 사람을, 사람은 좀비(그리고 적대 시 플레이어)를 공격
    /// - 좀비 피격: 머리 = 피해 (헬멧이 있으면 먼저 벗겨짐), 다리 = 넘어짐, 몸통/팔 = 경직
    /// - 넘어진 적은 [E] 로 머리를 내려찍을 수 있다 (IInteractable)
    /// - 밤: 시야 감소, 청각 증가 / 플레이어가 웅크리면 시야 감지 거리 감소, 밤에 손전등을 켜면 증가
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyController : MonoBehaviour, INoiseListener, IInteractable, ISaveable
    {
        public enum State { Idle, Wander, Investigate, Chase, Attack, Leap, Stagger, Downed, Dead }

        // 활성화된 적 목록 (진영 전투, 포위 판정에 사용)
        public static readonly List<EnemyController> Active = new List<EnemyController>();

        [Header("데이터")]
        [SerializeField] private EnemyData data;

        [Header("참조")]
        [Tooltip("비워두면 Player 태그로 찾는다")]
        [SerializeField] private Transform player;
        [SerializeField] private Transform eye;
        [Tooltip("크기/쓰러짐 연출용 모델 루트")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("절차적 애니메이션 / 외형 (없으면 단색 도형)")]
        [SerializeField] private EnemyVisual visual;
        [SerializeField] private Renderer[] bodyRenderers;
        [SerializeField] private GameObject helmetVisual;
        [SerializeField] private GameObject vestVisual;
        [SerializeField] private ItemPickup pickupPrefab;

        [Header("개별 드랍 (예: 경찰 무기고 열쇠)")]
        [SerializeField] private List<ItemStack> extraDrops = new List<ItemStack>();

        [Header("조우 그룹 (사람)")]
        [SerializeField] private HumanEncounter encounter;

        [Header("배회")]
        [SerializeField] private bool wanderEnabled = true;
        [SerializeField, Min(1f)] private float wanderRadius = 8f;
        [SerializeField] private Vector2 wanderPauseRange = new Vector2(2f, 6f);

        [Header("추적")]
        [SerializeField, Min(1f)] private float loseTargetTime = 6f;
        [SerializeField, Range(0.05f, 1f)] private float perceptionInterval = 0.2f;
        [SerializeField, Range(0.05f, 1f)] private float repathInterval = 0.25f;
        [Tooltip("이 거리 안이면 시야각과 관계없이 감지")]
        [SerializeField, Min(0f)] private float proximitySenseRadius = 2.5f;

        [Header("감지 보정")]
        [SerializeField, Range(0.1f, 1f)] private float nightSightMultiplier = 0.6f;
        [SerializeField, Range(1f, 3f)] private float nightHearingMultiplier = 1.5f;
        [Tooltip("밤에 플레이어가 손전등을 켜면 기본 시야의 이 배율로 감지")]
        [SerializeField, Range(0.5f, 2f)] private float flashlightNightMultiplier = 1.2f;
        [SerializeField, Range(0.1f, 1f)] private float crouchSightMultiplier = 0.5f;

        [Header("피격")]
        [SerializeField, Range(0f, 1.5f)] private float bodyHitStagger = 0.35f;
        [SerializeField, Range(0f, 2f)] private float knockbackDistance = 0.4f;
        [Tooltip("맨손 밀기: 경직 시간 / 넉백 거리")]
        [SerializeField, Range(0f, 2f)] private float pushStagger = 0.6f;
        [SerializeField, Range(0f, 3f)] private float pushKnockback = 1.5f;
        [Tooltip("넘어진 적을 맨손 공격하면 밟기 피해")]
        [SerializeField, Min(0f)] private float downedPushDamage = 20f;
        [Tooltip("찌르기 동작 머리 피해 배율")]
        [SerializeField, Range(1f, 2f)] private float stabHeadBonus = 1.3f;
        [Tooltip("사람이 좀비를 공격할 때 머리에 맞을 확률")]
        [SerializeField, Range(0f, 1f)] private float npcHeadshotChance = 0.35f;

        [Header("시체")]
        [SerializeField, Min(1f)] private float corpseLifetime = 15f;

        private static float lastHintTime = -100f;
        private static float lastFearTriggerTime = -100f;
        private static readonly RaycastHit[] LosBuffer = new RaycastHit[16];
        private static readonly List<ItemStack> LootBuffer = new List<ItemStack>();

        private NavMeshAgent agent;
        private PlayerStats playerStats;
        private PlayerContext playerCtx;
        private Collider[] hitColliders;
        private Coroutine actionRoutine;

        private float health;
        private int helmetRemaining;
        private bool hostileToPlayer;
        private bool initialized;
        private bool pooled;
        private bool hasSeenPlayer;
        private bool lastHitByPlayer;
        private State state;
        private Vector3 homePosition;
        private float stateEndTime;
        private float nextWanderTime;
        private float nextPerception;
        private float nextRepath;
        private float nextAttack;
        private float nextLeap;
        private float knockdownImmuneUntil;
        private float investigateArriveTime;
        private float lastSeenTime = -100f;
        private Vector3 lastSeenPos;
        private bool canSeeTarget;
        private float nextVoiceTime;

        // 현재 목표: 플레이어 또는 다른 진영의 적
        private bool targetIsPlayer;
        private EnemyController enemyTarget;

        public event Action<EnemyController> Died;

        public EnemyData Data => data;
        public State CurrentState => state;
        public bool IsDead => state == State.Dead;
        public bool IsDowned => state == State.Downed;
        public bool IsHostile => hostileToPlayer;
        public bool IsZombie => data != null && !data.IsHuman;
        public bool IsChasing => state == State.Chase || state == State.Attack || state == State.Leap;
        public bool HasHelmet => helmetRemaining > 0;
        public bool TargetIsPlayer => targetIsPlayer;
        public float AttackWindupEnd { get; private set; }  // 공격 예비동작이 끝나는 시각 (연출용)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            lastHintTime = -100f;
            lastFearTriggerTime = -100f;
        }

        #region 초기화

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            hitColliders = GetComponentsInChildren<Collider>(true);
            if (bodyRenderers == null || bodyRenderers.Length == 0) bodyRenderers = GetComponentsInChildren<Renderer>(true);
            if (visual == null) visual = GetComponent<EnemyVisual>();
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        private void Start()
        {
            // 씬에 직접 배치한 적은 여기서 초기화 (WaveDirector 스폰은 Initialize 를 직접 호출)
            if (!initialized && data != null) Initialize(data, player, false);
        }

        public void Initialize(EnemyData enemyData, Transform playerTransform, bool isPooled)
        {
            data = enemyData;
            pooled = isPooled;
            initialized = true;

            if (playerTransform != null) player = playerTransform;
            if (player == null)
            {
                var go = GameObject.FindWithTag("Player");
                if (go != null) player = go.transform;
            }
            if (player != null)
            {
                playerStats = player.GetComponent<PlayerStats>();
                playerCtx = player.GetComponent<PlayerContext>();
            }

            StopAllCoroutines();
            actionRoutine = null;

            health = data.MaxHealth;
            helmetRemaining = data.HelmetHits;
            hostileToPlayer = data.StartsHostile;
            hasSeenPlayer = false;
            lastHitByPlayer = false;
            targetIsPlayer = false;
            enemyTarget = null;
            homePosition = transform.position;
            nextAttack = 0f;
            nextLeap = 0f;
            lastSeenTime = -100f;

            foreach (var c in hitColliders) c.enabled = true;
            if (helmetVisual != null) helmetVisual.SetActive(helmetRemaining > 0);
            if (vestVisual != null) vestVisual.SetActive(data.ArmoredBody);
            if (visual != null) visual.Setup(this, data);
            nextVoiceTime = Time.time + UnityEngine.Random.Range(1f, 6f);
            ResetPose();
            SetColor(data.Color);

            agent.enabled = true;
            if (agent.isOnNavMesh) agent.Warp(transform.position);
            agent.speed = data.WalkSpeed;
            agent.stoppingDistance = data.Behavior == EnemyBehavior.Shooter ? 1f : data.AttackRange * 0.7f;

            if (wanderEnabled) EnterWander();
            else EnterIdle();
        }

        public void SetEncounter(HumanEncounter group) => encounter = group;

        #endregion

        private void Update()
        {
            if (!initialized || state == State.Dead) return;

            UpdateVoice();

            if (Time.time >= nextPerception)
            {
                nextPerception = Time.time + perceptionInterval;
                Perceive();
            }

            switch (state)
            {
                case State.Wander: UpdateWander(); break;
                case State.Investigate: UpdateInvestigate(); break;
                case State.Chase: UpdateChase(); break;
                case State.Stagger:
                    if (Time.time >= stateEndTime) ResumeAfterInterrupt();
                    break;
                case State.Downed:
                    if (Time.time >= stateEndTime) StandUp();
                    break;
                // Idle: 가만히 / Attack, Leap: 코루틴에서 처리
            }
        }

        // 좀비는 가끔 신음, 추적 중이면 더 자주
        private void UpdateVoice()
        {
            if (!IsZombie || Time.time < nextVoiceTime || state == State.Downed) return;
            nextVoiceTime = Time.time + (IsChasing ? UnityEngine.Random.Range(2.5f, 5f) : UnityEngine.Random.Range(6f, 14f));
            Fx.Play(SoundId.ZombieGroan, EyePosition, IsChasing ? 1f : 0.7f);
        }

        #region 감지 / 목표 선택

        private bool HasTarget => targetIsPlayer ? player != null : enemyTarget != null && !enemyTarget.IsDead && enemyTarget.isActiveAndEnabled;
        private Transform TargetTransform => targetIsPlayer ? player : (enemyTarget != null ? enemyTarget.transform : null);

        private Vector3 EyePosition => eye != null ? eye.position : transform.position + Vector3.up * (1.6f * data.BodyScale);

        private Vector3 TargetAimPoint
        {
            get
            {
                var t = TargetTransform;
                return t == null ? transform.position : t.position + Vector3.up * (targetIsPlayer ? 1.4f : 1.2f);
            }
        }

        private void Perceive()
        {
            if (state == State.Downed || state == State.Leap) return;

            // 플레이어 감지
            bool seesPlayer = false;
            float playerDist = float.MaxValue;
            if (player != null && (playerStats == null || !playerStats.IsDead))
            {
                Vector3 aim = player.position + Vector3.up * 1.4f;
                playerDist = Vector3.Distance(transform.position, player.position);
                bool visible = CanSee(aim, PlayerDetectRange(), player);

                if (visible && hostileToPlayer) seesPlayer = true;
                else if (visible && !hostileToPlayer && encounter != null && playerCtx != null)
                    encounter.NotifySpotted(this, playerCtx); // 중립 사람: 조우 선택지
            }

            // 다른 진영 적 감지
            var bestEnemy = FindEnemyTarget(out float enemyDist);

            if (seesPlayer && (bestEnemy == null || playerDist <= enemyDist))
            {
                SetTarget(true, null);
                if (!hasSeenPlayer)
                {
                    hasSeenPlayer = true;
                    TryTriggerFearOnSight();
                }
            }
            else if (bestEnemy != null) SetTarget(false, bestEnemy);
            else
            {
                if (!HasTarget && state == State.Chase) EnterInvestigate(lastSeenPos, data.WalkSpeed * 1.3f);
                else if (state == State.Chase && Time.time - lastSeenTime > loseTargetTime) EnterInvestigate(lastSeenPos, data.WalkSpeed * 1.3f);
                canSeeTarget = false;
                return;
            }

            canSeeTarget = true;
            lastSeenTime = Time.time;
            lastSeenPos = TargetTransform.position;
            if (state == State.Idle || state == State.Wander || state == State.Investigate) EnterChase();
        }

        private void SetTarget(bool isPlayer, EnemyController enemy)
        {
            targetIsPlayer = isPlayer;
            enemyTarget = enemy;
        }

        // 밤/웅크리기/손전등 보정이 적용된 플레이어 감지 거리
        private float PlayerDetectRange()
        {
            float range = data.SightRange;
            if (WorldState.IsNight)
            {
                bool light = playerCtx != null && playerCtx.ViewEffects != null && playerCtx.ViewEffects.FlashlightOn;
                range *= light ? flashlightNightMultiplier : nightSightMultiplier;
            }
            if (playerCtx != null && playerCtx.Motor != null && playerCtx.Motor.IsCrouching) range *= crouchSightMultiplier;
            return range;
        }

        private float EnemyDetectRange => data.SightRange * (WorldState.IsNight ? nightSightMultiplier : 1f);

        private EnemyController FindEnemyTarget(out float bestDist)
        {
            bestDist = float.MaxValue;
            // 좀비는 사람을, 사람(fightsZombies)은 좀비를 노린다
            if (data.IsHuman && !data.FightsZombies) return null;

            EnemyController best = null;
            float range = EnemyDetectRange;
            for (int i = 0; i < Active.Count; i++)
            {
                var other = Active[i];
                if (other == this || other.IsDead || other.data == null) continue;
                if (other.data.IsHuman == data.IsHuman) continue; // 같은 진영

                float d = Vector3.Distance(transform.position, other.transform.position);
                if (d > range || d >= bestDist) continue;
                if (!CanSee(other.transform.position + Vector3.up * 1.2f, range, other.transform)) continue;
                best = other;
                bestDist = d;
            }
            return best;
        }

        private bool CanSee(Vector3 point, float range, Transform targetRoot)
        {
            Vector3 from = EyePosition;
            Vector3 to = point - from;
            float dist = to.magnitude;
            if (dist > range) return false;
            if (dist > proximitySenseRadius && Vector3.Angle(transform.forward, to) > data.SightAngle * 0.5f) return false;
            return HasLineOfSight(from, point, targetRoot);
        }

        // 자기 자신의 콜라이더는 무시하고 가장 가까운 장애물이 목표인지 확인
        private bool HasLineOfSight(Vector3 from, Vector3 to, Transform targetRoot)
        {
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.01f) return true;
            dir /= dist;

            int n = Physics.RaycastNonAlloc(from, dir, LosBuffer, dist, ~0, QueryTriggerInteraction.Ignore);
            float closest = float.MaxValue;
            Transform closestT = null;
            for (int i = 0; i < n; i++)
            {
                var t = LosBuffer[i].transform;
                if (t.IsChildOf(transform)) continue;
                if (LosBuffer[i].distance < closest)
                {
                    closest = LosBuffer[i].distance;
                    closestT = t;
                }
            }
            return closestT == null || closestT == targetRoot || closestT.IsChildOf(targetRoot);
        }

        private void TryTriggerFearOnSight()
        {
            if (!data.TriggersFearOnSight || playerCtx == null) return;
            if (Time.time - lastFearTriggerTime < 60f) return;
            lastFearTriggerTime = Time.time;
            playerCtx.Conditions.TriggerFear($"{data.DisplayName} 목격");
        }

        public void OnNoiseHeard(Vector3 position, float radius)
        {
            if (!initialized || IsDead || state == State.Downed) return;
            if (data.IsHuman && !hostileToPlayer) return; // 중립 사람은 소리에 반응하지 않음
            if (state == State.Chase || state == State.Attack || state == State.Leap) return;

            float hearRange = radius * data.HearingMultiplier * (WorldState.IsNight ? nightHearingMultiplier : 1f);
            if ((position - transform.position).sqrMagnitude > hearRange * hearRange) return;

            EnterInvestigate(position, data.ChaseSpeed * 0.85f); // 소리 난 곳으로 몰려간다
        }

        #endregion

        #region 상태 전환

        private void EnterIdle()
        {
            state = State.Idle;
            StopAgent();
        }

        private void EnterWander()
        {
            state = State.Wander;
            nextWanderTime = Time.time + UnityEngine.Random.Range(0f, wanderPauseRange.y);
        }

        private void EnterInvestigate(Vector3 point, float speed)
        {
            state = State.Investigate;
            investigateArriveTime = -1f;
            MoveTo(point, speed);
        }

        private void EnterChase()
        {
            state = State.Chase;
            nextRepath = 0f;
        }

        // 경직/넘어짐에서 회복
        private void ResumeAfterInterrupt()
        {
            if (HasTarget && Time.time - lastSeenTime < loseTargetTime) EnterChase();
            else if (wanderEnabled) EnterWander();
            else EnterIdle();
        }

        /// <summary>플레이어에게 적대 (조우에서 싸움 선택, 공격받음 등)</summary>
        public void SetHostileToPlayer(bool value)
        {
            bool wasHostile = hostileToPlayer;
            hostileToPlayer = value;
            if (!value || IsDead) return;
            if (!wasHostile && data.IsHuman) Fx.Play(SoundId.HumanShout, EyePosition);

            SetTarget(true, null);
            lastSeenTime = Time.time;
            if (player != null) lastSeenPos = player.position;
            if (state == State.Idle || state == State.Wander || state == State.Investigate || state == State.Chase) EnterChase();
        }

        #endregion

        #region 상태 업데이트

        private void UpdateWander()
        {
            if (!wanderEnabled || Time.time < nextWanderTime) return;
            if (agent.pathPending || (agent.hasPath && agent.remainingDistance > agent.stoppingDistance + 0.3f)) return;

            nextWanderTime = Time.time + UnityEngine.Random.Range(wanderPauseRange.x, wanderPauseRange.y);
            Vector3 random = homePosition + UnityEngine.Random.insideUnitSphere * wanderRadius;
            random.y = homePosition.y;
            if (NavMesh.SamplePosition(random, out var hit, 3f, NavMesh.AllAreas)) MoveTo(hit.position, data.WalkSpeed);
        }

        private void UpdateInvestigate()
        {
            if (agent.pathPending) return;
            if (agent.hasPath && agent.remainingDistance > agent.stoppingDistance + 0.5f) return;

            if (investigateArriveTime < 0f) investigateArriveTime = Time.time;
            else if (Time.time - investigateArriveTime > 3f)
            {
                homePosition = transform.position;
                if (wanderEnabled) EnterWander();
                else EnterIdle();
            }
        }

        private void UpdateChase()
        {
            if (!HasTarget)
            {
                EnterInvestigate(lastSeenPos, data.WalkSpeed);
                return;
            }

            float dist = Vector3.Distance(transform.position, TargetTransform.position);

            switch (data.Behavior)
            {
                case EnemyBehavior.Shooter:
                    bool seenRecently = Time.time - lastSeenTime < 0.6f;
                    if (seenRecently && dist <= data.ShootRange)
                    {
                        if (dist <= data.PreferredDistance) StopAgent();
                        else ChaseMove();
                        FaceTarget();
                        TryShoot(dist);
                    }
                    else ChaseMove();
                    break;

                case EnemyBehavior.Leaper:
                    if (canSeeTarget && dist >= data.LeapMinDistance && dist <= data.LeapMaxDistance && Time.time >= nextLeap)
                    {
                        actionRoutine = StartCoroutine(LeapRoutine());
                        return;
                    }
                    MeleeChase(dist);
                    break;

                default:
                    MeleeChase(dist);
                    break;
            }
        }

        private void MeleeChase(float dist)
        {
            if (dist <= data.AttackRange)
            {
                StopAgent();
                FaceTarget();
                if (Time.time >= nextAttack) actionRoutine = StartCoroutine(MeleeAttackRoutine());
            }
            else ChaseMove();
        }

        private void ChaseMove()
        {
            if (Time.time < nextRepath) return;
            nextRepath = Time.time + repathInterval;
            MoveTo(TargetTransform.position, data.ChaseSpeed);
        }

        #endregion

        #region 공격

        // 현재 목표에게 공격 적용
        private void DeliverAttack(float damage, float biteChance, bool ranged)
        {
            if (targetIsPlayer)
            {
                if (playerStats != null) playerStats.TakeHit(damage * Difficulty.EnemyDamage, BodyPartUtil.RandomHitPart(), biteChance, data.DisplayName);
                return;
            }
            if (enemyTarget == null || enemyTarget.IsDead) return;

            // 사람이 좀비를 공격하면 일정 확률로 머리, 좀비가 사람을 공격하면 몸통
            bool head = data.IsHuman && UnityEngine.Random.value < npcHeadshotChance;
            enemyTarget.TakeHit(new HitInfo
            {
                damage = damage,
                zone = head ? HitZone.Head : HitZone.Body,
                point = enemyTarget.transform.position + Vector3.up,
                direction = enemyTarget.transform.position - transform.position,
                fromPlayer = false,
                isMelee = !ranged,
                style = AttackStyle.Swing
            });
        }

        private IEnumerator MeleeAttackRoutine()
        {
            state = State.Attack;
            nextAttack = Time.time + data.AttackCooldown;
            StopAgent();

            // 예비동작: 붉게 변함 + 팔을 치켜듦. 이때 거리를 벌리면 회피
            SetColor(Color.Lerp(data.Color, Color.red, 0.6f));
            Fx.Play(IsZombie ? SoundId.ZombieAttack : SoundId.HumanShout, EyePosition);
            float end = Time.time + data.AttackWindup;
            AttackWindupEnd = end;
            while (Time.time < end)
            {
                if (HasTarget) FaceTarget();
                yield return null;
            }
            SetColor(data.Color);

            if (HasTarget && Vector3.Distance(transform.position, TargetTransform.position) <= data.AttackRange + 0.4f)
                DeliverAttack(data.AttackDamage, data.BiteChance, false);

            actionRoutine = null;
            if (state == State.Attack) EnterChase();
        }

        private void TryShoot(float dist)
        {
            if (Time.time < nextAttack) return;
            nextAttack = Time.time + data.AttackCooldown;

            NoiseSystem.Emit(transform.position, data.ShotNoiseRadius); // 사람의 총소리도 좀비를 부른다
            StartCoroutine(MuzzleFlashRoutine());
            Vector3 muzzle = visual != null ? visual.MuzzlePosition : EyePosition + transform.forward * 0.6f;
            Fx.Play(SoundId.ShotRevolver, muzzle);
            Fx.Spawn(EffectId.MuzzleFlash, muzzle, transform.forward);

            if (!HasLineOfSight(EyePosition, TargetAimPoint, TargetTransform)) return;

            float chance = Mathf.Lerp(data.ShootAccuracy, data.ShootAccuracy * 0.3f, dist / data.ShootRange);
            if (UnityEngine.Random.value < chance) DeliverAttack(data.AttackDamage, 0f, true);
            else if (targetIsPlayer) GameEvents.Message("총알이 스쳐 지나갔다");
        }

        private IEnumerator MuzzleFlashRoutine()
        {
            if (visual != null) yield break; // 모델이 있으면 총구 화염 이펙트로 대체
            SetColor(Color.yellow);
            yield return new WaitForSeconds(0.06f);
            if (!IsDead && state != State.Downed) SetColor(data.Color);
        }

        private IEnumerator LeapRoutine()
        {
            state = State.Leap;
            nextLeap = Time.time + data.LeapCooldown;
            Fx.Play(SoundId.ZombieScream, EyePosition);
            StopAgent();
            SetColor(Color.Lerp(data.Color, Color.red, 0.5f));

            float crouchEnd = Time.time + 0.3f;
            while (Time.time < crouchEnd)
            {
                if (HasTarget) FaceTarget();
                yield return null;
            }

            Vector3 start = transform.position;
            Vector3 end = start;
            if (HasTarget)
            {
                Vector3 flatDir = TargetTransform.position - start;
                flatDir.y = 0f;
                end = TargetTransform.position - flatDir.normalized * 0.8f;
                if (NavMesh.SamplePosition(end, out var hit, 2f, NavMesh.AllAreas)) end = hit.position;
                else end = start;
            }

            agent.enabled = false; // 포물선 이동 동안 에이전트 끔
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / data.LeapDuration;
                float k = Mathf.Clamp01(t);
                Vector3 p = Vector3.Lerp(start, end, k);
                p.y += data.LeapHeight * 4f * k * (1f - k);
                transform.position = p;
                yield return null;
            }
            agent.enabled = true;
            agent.Warp(end);
            SetColor(data.Color);

            if (HasTarget && Vector3.Distance(transform.position, TargetTransform.position) <= data.AttackRange + 0.8f)
                DeliverAttack(data.AttackDamage, data.BiteChance, false);

            nextAttack = Time.time + data.AttackCooldown;
            actionRoutine = null;
            if (state == State.Leap) EnterChase();
        }

        #endregion

        #region 피격

        public void TakeHit(HitInfo info)
        {
            if (!initialized || IsDead) return;

            if (info.fromPlayer)
            {
                lastHitByPlayer = true;
                if (!hostileToPlayer)
                {
                    SetHostileToPlayer(true);
                    if (encounter != null) encounter.OnMemberAttacked(); // 그룹 전체 적대
                }
                // 맞으면 공격자 위치를 안다
                SetTarget(true, null);
                lastSeenTime = Time.time;
                if (player != null) lastSeenPos = player.position;
            }
            else lastHitByPlayer = false;

            bool push = info.isMelee && info.style == AttackStyle.Push;
            PlayHitFx(info, push);

            // 넘어진 적: 어떤 공격이든 머리에 들어간다 (맨손은 밟기)
            if (state == State.Downed)
            {
                float dmg = push ? downedPushDamage : info.damage;
                if (info.style == AttackStyle.Stab) dmg *= stabHeadBonus;
                HitHead(dmg * data.HeadDamageMultiplier, info.direction, true);
                return;
            }

            if (IsZombie) HitZombie(info, push);
            else HitHuman(info, push);
        }

        // 맞은 부위에 따라 피 / 금속 불꽃 / 소리
        private void PlayHitFx(HitInfo info, bool push)
        {
            bool head = info.zone == HitZone.Head || state == State.Downed;
            bool helmet = head && helmetRemaining > 0 && !push;
            bool vest = info.zone == HitZone.Body && data.ArmoredBody && !push;

            if (helmet || vest)
            {
                Fx.Play(SoundId.HitMetal, info.point);
                Fx.Spawn(EffectId.Sparks, info.point, -info.direction);
            }
            else if (push)
            {
                Fx.Play(SoundId.Push, info.point, 0.8f);
            }
            else
            {
                Fx.Play(head ? SoundId.HitHead : SoundId.HitFlesh, info.point);
                Fx.Spawn(EffectId.Blood, info.point, -info.direction);
            }
            if (info.fromPlayer && !push) Fx.ConfirmHit(head && !helmet);
            if (visual != null) visual.PlayHitReaction(info.direction, info.zone);
        }

        private void HitZombie(HitInfo info, bool push)
        {
            switch (info.zone)
            {
                case HitZone.Head:
                    if (push)
                    {
                        Stagger(pushStagger, info.direction, pushKnockback);
                        return;
                    }
                    float dmg = info.damage * data.HeadDamageMultiplier;
                    if (info.isMelee && info.style == AttackStyle.Stab) dmg *= stabHeadBonus;
                    HitHead(dmg, info.direction, false);
                    return;

                case HitZone.Leg:
                    if (!push && TryKnockdown(info.fromPlayer)) return;
                    break;

                default:
                    // 내려치기는 몸통/팔에 맞아도 넘어뜨린다
                    if (info.isMelee && info.style == AttackStyle.Overhead && TryKnockdown(info.fromPlayer)) return;
                    break;
            }

            if (push) Stagger(pushStagger, info.direction, pushKnockback);
            else if (info.zone == HitZone.Body && data.ArmoredBody) Hint("방탄복에 막혔다. 머리나 다리를 노려라");
            else
            {
                Stagger(bodyHitStagger, info.direction, knockbackDistance);
                if (info.fromPlayer) Hint("머리를 노리거나 다리를 쳐서 넘어뜨려라");
            }
        }

        private void HitHuman(HitInfo info, bool push)
        {
            if (push)
            {
                Stagger(pushStagger, info.direction, pushKnockback);
                return;
            }

            float mult;
            switch (info.zone)
            {
                case HitZone.Head: mult = data.HeadDamageMultiplier; break;
                case HitZone.Body: mult = data.ArmoredBody ? 0.5f : 1f; break;
                default: mult = 0.7f; break;
            }
            ApplyDamage(info.damage * mult, info.direction);
        }

        // 머리 피격: 헬멧이 남아 있으면 헬멧이 대신 맞고 벗겨진다
        private void HitHead(float damage, Vector3 direction, bool downed)
        {
            if (helmetRemaining > 0)
            {
                helmetRemaining--;
                if (helmetRemaining <= 0 && helmetVisual != null) helmetVisual.SetActive(false);
                GameEvents.Message("헬멧이 공격을 막았다! 헬멧이 벗겨졌다");
                if (!downed) Stagger(bodyHitStagger, direction, knockbackDistance);
                return;
            }
            ApplyDamage(damage, direction);
        }

        /// <summary>폭발/화염: 부위와 상관없이 피해 (좀비도 사망 가능)</summary>
        public void TakeExplosion(float damage, Vector3 direction, bool fromPlayer)
        {
            if (!initialized || IsDead) return;
            lastHitByPlayer = fromPlayer;
            if (fromPlayer && !hostileToPlayer)
            {
                SetHostileToPlayer(true);
                if (encounter != null) encounter.OnMemberAttacked();
            }
            ApplyDamage(damage, direction);
        }

        private void ApplyDamage(float amount, Vector3 direction)
        {
            health -= amount;
            if (health <= 0f)
            {
                Die();
                return;
            }
            if (state != State.Downed) Stagger(data.IsHuman ? 0.25f : 0.15f, direction, knockbackDistance);
        }

        private bool TryKnockdown(bool fromPlayer)
        {
            if (!data.CanBeKnockedDown || state == State.Leap || Time.time < knockdownImmuneUntil) return false;

            StopActionRoutine();
            state = State.Downed;
            stateEndTime = Time.time + data.KnockdownDuration;
            StopAgent();

            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                visualRoot.localPosition = new Vector3(0f, 0.35f, 0f);
            }
            if (fromPlayer) Hint("넘어뜨렸다! [E] 로 머리를 내려찍어라");
            return true;
        }

        private void StandUp()
        {
            ResetPose();
            knockdownImmuneUntil = Time.time + 1f; // 일어나자마자 다시 넘어지지 않도록
            state = State.Stagger;
            stateEndTime = Time.time + 0.4f;
        }

        private void Stagger(float duration, Vector3 direction, float knockback)
        {
            if (state == State.Leap || state == State.Downed || IsDead || duration <= 0f) return;

            StopActionRoutine();
            state = State.Stagger;
            stateEndTime = Time.time + duration;
            StopAgent();

            if (agent.enabled && agent.isOnNavMesh)
            {
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.001f) agent.Move(direction.normalized * knockback);
            }
        }

        private static void Hint(string text)
        {
            if (Time.time - lastHintTime < 8f) return;
            lastHintTime = Time.time;
            GameEvents.Message(text);
        }

        #endregion

        #region 넘어진 적 마무리 (IInteractable)

        public string GetPrompt(PlayerContext ctx) => state == State.Downed ? "[E] 머리 내려찍기" : null;

        public void Interact(PlayerContext ctx)
        {
            if (state != State.Downed) return;

            ctx.Combat.PlaySwing(AttackStyle.Overhead);
            ctx.Stats.ConsumeStamina(5f);
            NoiseSystem.Emit(transform.position, 3f);

            TakeHit(new HitInfo
            {
                damage = ctx.Combat.GetFinisherDamage(),
                zone = HitZone.Head,
                point = transform.position,
                direction = transform.position - ctx.transform.position,
                fromPlayer = true,
                isMelee = true,
                style = AttackStyle.Overhead
            });
        }

        #endregion

        #region 사망

        private void Die()
        {
            StopAllCoroutines();
            actionRoutine = null;
            state = State.Dead;

            if (agent.enabled)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                agent.enabled = false;
            }
            foreach (var c in hitColliders) c.enabled = false;

            // 도약 중 사망하면 공중에 떠 있으므로 바닥으로 내린다 (자기 콜라이더는 이미 꺼짐)
            if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var groundHit, 10f, ~0, QueryTriggerInteraction.Ignore))
                transform.position = groundHit.point;

            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                visualRoot.localPosition = new Vector3(0f, 0.3f, 0f);
            }
            var c0 = data.Color;
            SetColor(new Color(c0.r * 0.35f, c0.g * 0.35f, c0.b * 0.35f, 1f));

            Fx.Play(IsZombie ? SoundId.ZombieDeath : SoundId.HumanDeath, transform.position + Vector3.up);
            Fx.Spawn(EffectId.BloodPool, transform.position + Vector3.up * 0.05f, Vector3.up);
            if (visual != null) visual.PlayDeath();

            GameEvents.RaiseEnemyKilled(data, lastHitByPlayer);
            DropLoot();
            Died?.Invoke(this);

            if (!pooled) Destroy(gameObject, corpseLifetime);
        }

        private void DropLoot()
        {
            if (pickupPrefab == null) return;

            LootBuffer.Clear();
            foreach (var s in extraDrops)
                if (s != null && s.item != null) LootBuffer.Add(new ItemStack(s.item, s.count));
            if (data.DropTable != null) data.DropTable.Roll(LootBuffer);

            for (int i = 0; i < LootBuffer.Count; i++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * 0.6f;
                Vector3 pos = transform.position + new Vector3(offset.x, 0.15f, offset.y);
                var pickup = Instantiate(pickupPrefab, pos, Quaternion.identity);
                pickup.Setup(LootBuffer[i].item, LootBuffer[i].count);
            }
            if (extraDrops.Count > 0 && lastHitByPlayer) GameEvents.Message("시체에서 무언가 떨어졌다");
        }

        #endregion

        #region 유틸

        private void MoveTo(Vector3 point, float speed)
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            agent.isStopped = false;
            agent.speed = speed * (IsZombie ? Difficulty.EnemySpeed : 1f);
            agent.SetDestination(point);
        }

        private void StopAgent()
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            agent.isStopped = true;
            agent.ResetPath();
        }

        private void StopActionRoutine()
        {
            if (actionRoutine != null)
            {
                StopCoroutine(actionRoutine);
                actionRoutine = null;
                if (!agent.enabled) agent.enabled = true; // 도약 중 끊긴 경우 복구
            }
            SetColor(data.Color);
        }

        private void ResetPose()
        {
            if (visualRoot == null) return;
            visualRoot.localScale = Vector3.one * data.BodyScale;
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;
        }

        private void FaceTarget()
        {
            var t = TargetTransform;
            if (t == null) return;
            Vector3 to = t.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 360f * Time.deltaTime);
        }

        private void SetColor(Color c)
        {
            // 절차적 모델: 원래 옷 색을 유지하고 색을 덧씌운다
            if (visual != null)
            {
                if (data == null || c == data.Color) visual.ClearOverlay();
                else visual.SetOverlay(c, IsDead ? 0.55f : 0.45f);
                return;
            }
            if (bodyRenderers == null) return;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                var r = bodyRenderers[i];
                if (r == null) continue;
                if (helmetVisual != null && r.gameObject == helmetVisual) continue;
                if (vestVisual != null && r.gameObject == vestVisual) continue;
                ColorUtil.SetColor(r, c);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (data == null) return;

            Gizmos.color = new Color(1f, 1f, 0f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, data.SightRange);
            Vector3 left = Quaternion.Euler(0f, -data.SightAngle * 0.5f, 0f) * transform.forward;
            Vector3 right = Quaternion.Euler(0f, data.SightAngle * 0.5f, 0f) * transform.forward;
            Gizmos.DrawRay(transform.position + Vector3.up, left * data.SightRange);
            Gizmos.DrawRay(transform.position + Vector3.up, right * data.SightRange);

            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, data.Behavior == EnemyBehavior.Shooter ? data.ShootRange : data.AttackRange);

            Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.5f);
            Gizmos.DrawWireSphere(Application.isPlaying ? homePosition : transform.position, wanderRadius);
        }

        [ContextMenu("디버그: 플레이어에게 적대")]
        private void DebugHostile() => SetHostileToPlayer(true);

        [ContextMenu("디버그: 넘어뜨리기")]
        private void DebugKnockdown() => TryKnockdown(true);

        [ContextMenu("디버그: 즉사")]
        private void DebugKill()
        {
            if (initialized && !IsDead) Die();
        }

        #endregion

        #region 저장 (씬에 배치된 적만. 웨이브로 생긴 좀비는 저장하지 않음)

        [Serializable]
        private class SaveState
        {
            public bool dead, hostile;
            public float health;
            public int helmet;
            public Vector3 position;
            public float yaw;
        }

        public string SaveKey => SaveId.KeyFor(this);

        public string CaptureState()
        {
            return JsonUtility.ToJson(new SaveState
            {
                dead = IsDead, hostile = hostileToPlayer, health = health, helmet = helmetRemaining,
                position = transform.position, yaw = transform.eulerAngles.y
            });
        }

        public void RestoreState(string json)
        {
            var s = JsonUtility.FromJson<SaveState>(json);
            if (s.dead)
            {
                Destroy(gameObject);
                return;
            }
            if (!initialized && data != null) Initialize(data, player, false);

            health = s.health;
            helmetRemaining = s.helmet;
            if (helmetVisual != null) helmetVisual.SetActive(helmetRemaining > 0);
            if (visual != null) visual.RefreshGear();
            transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);
            if (agent.enabled && agent.isOnNavMesh) agent.Warp(s.position);
            else transform.position = s.position;
            homePosition = s.position;
            if (s.hostile) SetHostileToPlayer(true);
            else hostileToPlayer = false;
        }

        #endregion
    }
}
