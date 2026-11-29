using UnityEngine;
using UnityEngine.AI;

namespace ZombieDice
{
    /// <summary>
    /// 적 외형 + 절차적 애니메이션 (걷기, 달리기, 공격, 도약, 넘어짐, 사망, 피격 반동).
    /// - 기본: Setup Window 가 만든 관절 계층(Hips, Spine, Neck, ShoulderL ...)을 코드로 움직인다.
    /// - EnemyData.ModelPrefab 이 있으면 그 모델을 생성하고 Animator 파라미터만 보낸다 (에셋 스토어 모델 교체 슬롯).
    ///   Speed(float), Attack(trigger), Hit(trigger), Down(bool), Dead(bool)
    /// 부위 콜라이더(Hitbox)는 관절에 붙어 있어 애니메이션을 따라 판정이 움직인다.
    /// </summary>
    public class EnemyVisual : MonoBehaviour
    {
        [Header("구조 (비우면 이름으로 자동 검색)")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform hips, spine, neck, head;
        [SerializeField] private Transform shoulderL, shoulderR, elbowL, elbowR;
        [SerializeField] private Transform hipL, hipR, kneeL, kneeR;
        [SerializeField] private Transform muzzle;

        [Header("소품")]
        [SerializeField] private GameObject propPipe;
        [SerializeField] private GameObject propKnife;
        [SerializeField] private GameObject propPistol;
        [SerializeField] private GameObject propRifle;
        [SerializeField] private GameObject propBat;
        [SerializeField] private GameObject helmet;
        [SerializeField] private GameObject vest;

        [Header("동작 수치")]
        [Tooltip("한 걸음 주기 거리(m)")]
        [SerializeField, Min(0.3f)] private float strideLength = 1.3f;
        [SerializeField, Range(0f, 60f)] private float legSwing = 30f;
        [SerializeField, Range(0f, 90f)] private float zombieArmRaise = 75f;
        [SerializeField, Range(0.05f, 1f)] private float fallDuration = 0.45f;

        private EnemyController owner;
        private EnemyData data;
        private NavMeshAgent agent;
        private Renderer[] skin, shirt, pants, shoes, eyes;
        private Renderer[] proceduralRenderers;
        private MaterialPropertyBlock block;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        // 기본 자세 (풀링/재설정용)
        private Transform torsoMesh, pelvisMesh;
        private Vector3 torsoBaseScale, pelvisBaseScale, shoulderLBase, shoulderRBase;
        private bool bound;

        // 애니메이션 상태
        private float phase;
        private float smoothSpeed;
        private float limp;                // 0~1 한쪽 다리를 저는 정도 (개체마다 다름)
        private float seed;
        private float hitKick;
        private Vector3 hitAxis;
        private bool headHit;
        private float strikeTimer;
        private float lastWindupEnd;
        private EnemyController.State lastState;
        private float fallTimer = 99f;
        private Quaternion fallTargetRot;
        private Vector3 fallTargetPos;

        private Color overlayColor;
        private float overlayAmount;

        // 교체 모델
        private GameObject modelInstance;
        private Animator animator;
        private int hSpeed, hAttack, hHit, hDown, hDead;
        private bool pSpeed, pAttack, pHit, pDown, pDead;

        public Vector3 MuzzlePosition => muzzle != null && muzzle.gameObject.activeInHierarchy ? muzzle.position
            : transform.position + Vector3.up * 1.4f + transform.forward * 0.6f;

        private void Awake()
        {
            Bind();
            agent = GetComponent<NavMeshAgent>();
            block = new MaterialPropertyBlock();
        }

        #region 초기화

        private void Bind()
        {
            if (bound) return;
            bound = true;
            if (visualRoot == null) visualRoot = Find("Visual");
            hips = hips != null ? hips : Find("Hips");
            spine = spine != null ? spine : Find("Spine");
            neck = neck != null ? neck : Find("Neck");
            head = head != null ? head : Find("Skin_Head");
            shoulderL = shoulderL != null ? shoulderL : Find("ShoulderL");
            shoulderR = shoulderR != null ? shoulderR : Find("ShoulderR");
            elbowL = elbowL != null ? elbowL : Find("ElbowL");
            elbowR = elbowR != null ? elbowR : Find("ElbowR");
            hipL = hipL != null ? hipL : Find("HipL");
            hipR = hipR != null ? hipR : Find("HipR");
            kneeL = kneeL != null ? kneeL : Find("KneeL");
            kneeR = kneeR != null ? kneeR : Find("KneeR");
            muzzle = muzzle != null ? muzzle : Find("Muzzle");
            torsoMesh = Find("Shirt_Torso");
            pelvisMesh = Find("Pants_Pelvis");
            if (torsoMesh != null) torsoBaseScale = torsoMesh.localScale;
            if (pelvisMesh != null) pelvisBaseScale = pelvisMesh.localScale;
            if (shoulderL != null) shoulderLBase = shoulderL.localPosition;
            if (shoulderR != null) shoulderRBase = shoulderR.localPosition;

            skin = Group("Skin_");
            shirt = Group("Shirt_");
            pants = Group("Pants_");
            shoes = Group("Shoes_");
            eyes = Group("Eye_");
            proceduralRenderers = visualRoot != null ? visualRoot.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        }

        private Transform Find(string n) => FindDeep(transform, n);

        private static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), n);
                if (r != null) return r;
            }
            return null;
        }

        private Renderer[] Group(string prefix)
        {
            var all = GetComponentsInChildren<Renderer>(true);
            int n = 0;
            foreach (var r in all) if (r.name.StartsWith(prefix)) n++;
            var arr = new Renderer[n];
            int i = 0;
            foreach (var r in all) if (r.name.StartsWith(prefix)) arr[i++] = r;
            return arr;
        }

        /// <summary>EnemyController.Initialize 에서 호출 (풀링 재사용 포함)</summary>
        public void Setup(EnemyController controller, EnemyData enemyData)
        {
            Bind();
            owner = controller;
            data = enemyData;
            seed = Random.value * 100f;
            limp = enemyData.IsHuman ? 0f : Random.Range(0f, 0.6f);
            phase = Random.value * 6.28f;
            hitKick = 0f;
            strikeTimer = 0f;
            fallTimer = 99f;
            overlayAmount = 0f;
            lastState = EnemyController.State.Idle;

            // 체형
            float g = enemyData.Girth;
            if (torsoMesh != null) torsoMesh.localScale = new Vector3(torsoBaseScale.x * g, torsoBaseScale.y, torsoBaseScale.z * g);
            if (pelvisMesh != null) pelvisMesh.localScale = new Vector3(pelvisBaseScale.x * g, pelvisBaseScale.y, pelvisBaseScale.z * g);
            if (shoulderL != null) shoulderL.localPosition = new Vector3(shoulderLBase.x * g, shoulderLBase.y, shoulderLBase.z);
            if (shoulderR != null) shoulderR.localPosition = new Vector3(shoulderRBase.x * g, shoulderRBase.y, shoulderRBase.z);

            // 소품
            SetActive(propPipe != null ? propPipe : Find("Prop_Pipe")?.gameObject, enemyData.HeldProp == HeldProp.Pipe);
            SetActive(propKnife != null ? propKnife : Find("Prop_Knife")?.gameObject, enemyData.HeldProp == HeldProp.Knife);
            SetActive(propPistol != null ? propPistol : Find("Prop_Pistol")?.gameObject, enemyData.HeldProp == HeldProp.Pistol);
            SetActive(propRifle != null ? propRifle : Find("Prop_Rifle")?.gameObject, enemyData.HeldProp == HeldProp.Rifle);
            SetActive(propBat != null ? propBat : Find("Prop_Bat")?.gameObject, enemyData.HeldProp == HeldProp.Bat);
            muzzle = enemyData.HeldProp == HeldProp.Rifle ? Find("MuzzleRifle") : Find("Muzzle");
            RefreshGear();

            SetupModelOverride(enemyData);
            ApplyColors();
        }

        public void RefreshGear()
        {
            if (owner == null) return;
            if (helmet == null) helmet = Find("Gear_Helmet")?.gameObject;
            if (vest == null) vest = Find("Gear_Vest")?.gameObject;
            SetActive(helmet, owner.HasHelmet);
            SetActive(vest, data != null && data.ArmoredBody);
        }

        private static void SetActive(GameObject go, bool value)
        {
            if (go != null && go.activeSelf != value) go.SetActive(value);
        }

        private void SetupModelOverride(EnemyData enemyData)
        {
            var prefab = enemyData.ModelPrefab;
            if (modelInstance != null && (prefab == null || modelInstance.name != prefab.name))
            {
                Destroy(modelInstance);
                modelInstance = null;
                animator = null;
            }

            bool useModel = prefab != null;
            // 절차적 모델은 숨기기만 한다 (콜라이더 판정은 유지)
            foreach (var r in proceduralRenderers) if (r != null) r.enabled = !useModel;
            if (!useModel) return;

            if (modelInstance == null)
            {
                modelInstance = Instantiate(prefab, visualRoot != null ? visualRoot : transform, false);
                modelInstance.name = prefab.name;
                // 교체 모델에 콜라이더가 있으면 부위 판정과 겹치므로 끈다
                foreach (var c in modelInstance.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
            modelInstance.transform.localScale = Vector3.one * enemyData.ModelScale;
            animator = modelInstance.GetComponentInChildren<Animator>();
            CacheAnimatorParams();
        }

        private void CacheAnimatorParams()
        {
            pSpeed = pAttack = pHit = pDown = pDead = false;
            if (animator == null) return;
            hSpeed = Animator.StringToHash("Speed");
            hAttack = Animator.StringToHash("Attack");
            hHit = Animator.StringToHash("Hit");
            hDown = Animator.StringToHash("Down");
            hDead = Animator.StringToHash("Dead");
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == hSpeed) pSpeed = true;
                else if (p.nameHash == hAttack) pAttack = true;
                else if (p.nameHash == hHit) pHit = true;
                else if (p.nameHash == hDown) pDown = true;
                else if (p.nameHash == hDead) pDead = true;
            }
        }

        #endregion

        #region 색

        public void SetOverlay(Color c, float amount)
        {
            overlayColor = c;
            overlayAmount = amount;
            ApplyColors();
        }

        public void ClearOverlay()
        {
            if (overlayAmount <= 0f) return;
            overlayAmount = 0f;
            ApplyColors();
        }

        private void ApplyColors()
        {
            if (data == null) return;
            Paint(skin, data.SkinColor);
            Paint(shirt, data.ShirtColor);
            Paint(pants, data.PantsColor);
            Paint(shoes, new Color(0.12f, 0.1f, 0.09f));
            Paint(eyes, data.IsHuman ? new Color(0.08f, 0.08f, 0.08f) : new Color(0.95f, 0.85f, 0.35f));
        }

        private void Paint(Renderer[] group, Color c)
        {
            if (group == null) return;
            if (overlayAmount > 0f) c = Color.Lerp(c, overlayColor, overlayAmount);
            foreach (var r in group)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                block.SetColor(ColorId, c);
                r.SetPropertyBlock(block);
            }
        }

        #endregion

        #region 이벤트 (EnemyController 가 호출)

        public void PlayHitReaction(Vector3 direction, HitZone zone)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = -transform.forward;
            // 맞은 방향으로 상체가 젖혀지는 회전축
            hitAxis = transform.InverseTransformDirection(Vector3.Cross(Vector3.up, direction.normalized));
            hitKick = 1f;
            headHit = zone == HitZone.Head;
            if (animator != null && pHit) animator.SetTrigger(hHit);
        }

        public void PlayDeath()
        {
            if (animator != null && pDead) animator.SetBool(hDead, true);
        }

        #endregion

        private void LateUpdate()
        {
            if (owner == null || data == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            var state = owner.CurrentState;
            float speed = agent != null && agent.enabled ? agent.velocity.magnitude : 0f;
            if (state == EnemyController.State.Leap) speed = 0f;
            smoothSpeed = Mathf.Lerp(smoothSpeed, speed, 1f - Mathf.Exp(-10f * dt));

            // 공격 예비동작 -> 내려치기 타이밍 감지
            if (owner.AttackWindupEnd > lastWindupEnd && Time.time >= owner.AttackWindupEnd)
            {
                lastWindupEnd = owner.AttackWindupEnd;
                strikeTimer = 0.25f;
            }
            strikeTimer = Mathf.Max(0f, strikeTimer - dt);
            hitKick = Mathf.MoveTowards(hitKick, 0f, dt * 4f);

            UpdateFall(state, dt);
            lastState = state;

            if (animator != null)
            {
                DriveAnimator(state);
                return;
            }
            Animate(state, dt);
        }

        // 넘어짐 / 사망 시 서 있는 자세에서 바닥까지 쓰러지는 보간
        private void UpdateFall(EnemyController.State state, float dt)
        {
            if (visualRoot == null) return;
            bool lying = state == EnemyController.State.Downed || state == EnemyController.State.Dead;
            bool wasLying = lastState == EnemyController.State.Downed || lastState == EnemyController.State.Dead;

            if (lying && !wasLying)
            {
                fallTargetRot = visualRoot.localRotation;
                fallTargetPos = visualRoot.localPosition;
                fallTimer = 0f;
            }
            if (!lying)
            {
                fallTimer = 99f;
                return;
            }
            if (fallTimer >= fallDuration) return;

            fallTimer += dt;
            float k = Mathf.Clamp01(fallTimer / fallDuration);
            k = k * k; // 중력처럼 점점 빨라짐
            visualRoot.localRotation = Quaternion.Slerp(Quaternion.identity, fallTargetRot, k);
            visualRoot.localPosition = Vector3.Lerp(Vector3.zero, fallTargetPos, k);
        }

        private void DriveAnimator(EnemyController.State state)
        {
            if (pSpeed) animator.SetFloat(hSpeed, smoothSpeed);
            if (pDown) animator.SetBool(hDown, state == EnemyController.State.Downed);
            if (pDead) animator.SetBool(hDead, state == EnemyController.State.Dead);
            if (pAttack && state == EnemyController.State.Attack && lastState != EnemyController.State.Attack) animator.SetTrigger(hAttack);
        }

        #region 절차적 애니메이션

        private void Animate(EnemyController.State state, float dt)
        {
            float t = Time.time + seed;
            bool zombie = !data.IsHuman;
            bool running = smoothSpeed > 2.6f;
            float move = Mathf.Clamp01(smoothSpeed / 1.2f);

            phase += smoothSpeed / strideLength * Mathf.PI * dt;
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);

            // 기본값: 걷기
            float swing = legSwing * move * (running ? 1.5f : 1f);
            float thighL = s * swing * (1f - limp * 0.6f);
            float thighR = -s * swing;
            float kneeLA = Mathf.Max(0f, -c) * swing * 1.6f + 5f;
            float kneeRA = Mathf.Max(0f, c) * swing * 1.6f + 5f;
            float bob = Mathf.Abs(c) * 0.04f * move;

            float lean = (zombie ? 8f + data.Hunch * 18f : 3f) + (running ? 14f : 0f);
            float spineYaw = s * 6f * move;
            float spineRoll = zombie ? Mathf.Sin(t * 0.7f) * 6f + limp * 8f * s : 0f;
            float headPitch = zombie ? Mathf.Sin(t * 1.3f) * 8f - data.Hunch * 10f : 0f;
            float headRoll = zombie ? 12f * Mathf.Sin(t * 0.5f) : 0f;

            // 팔: 좀비는 앞으로 뻗음, 사람은 흔들기
            float armLP, armRP, armLR = 8f, armRR = -8f, elbowLA = 15f, elbowRA = 15f;
            if (zombie)
            {
                float reach = zombieArmRaise * (0.6f + 0.4f * move);
                armLP = -reach + Mathf.Sin(t * 2.1f) * 8f;
                armRP = -reach * 0.85f + Mathf.Sin(t * 1.7f + 1f) * 10f;
                elbowLA = 10f + Mathf.Sin(t * 1.5f) * 8f;
                elbowRA = 20f;
            }
            else
            {
                armLP = -s * 25f * move * (running ? 1.8f : 1f);
                armRP = s * 25f * move * (running ? 1.8f : 1f);
                elbowLA = elbowRA = running ? 70f : 20f;
            }

            // 총 든 사람: 적대 상태면 조준 자세
            bool aiming = data.Behavior == EnemyBehavior.Shooter && owner.IsHostile
                          && (state == EnemyController.State.Chase || state == EnemyController.State.Attack);
            if (aiming)
            {
                armRP = -85f;
                armRR = 5f;
                elbowRA = 5f;
                armLP = -70f;
                armLR = -35f;
                elbowLA = 40f;
                spineYaw = -10f;
            }

            switch (state)
            {
                case EnemyController.State.Attack:
                    if (strikeTimer <= 0f)
                    {
                        // 예비동작: 팔을 머리 위로, 상체를 젖힘
                        armLP = armRP = -160f;
                        elbowLA = elbowRA = 30f;
                        lean = -6f;
                        headPitch = -15f;
                    }
                    break;

                case EnemyController.State.Leap:
                    armLP = armRP = -100f;
                    elbowLA = elbowRA = 10f;
                    thighL = thighR = -70f;
                    kneeLA = kneeRA = 100f;
                    lean = 25f;
                    break;

                case EnemyController.State.Stagger:
                    armLP = -20f;
                    armRP = -35f;
                    armLR = 35f;
                    armRR = -35f;
                    break;

                case EnemyController.State.Downed:
                    // 누운 채 허우적
                    armLP = -120f + Mathf.Sin(t * 9f) * 35f;
                    armRP = -120f + Mathf.Sin(t * 8f + 2f) * 35f;
                    armLR = 20f;
                    armRR = -20f;
                    thighL = Mathf.Sin(t * 6f) * 20f;
                    thighR = Mathf.Sin(t * 6f + 3f) * 20f;
                    kneeLA = 30f + Mathf.Sin(t * 5f) * 25f;
                    kneeRA = 30f;
                    lean = 0f;
                    bob = 0f;
                    headRoll = Mathf.Sin(t * 4f) * 25f;
                    break;

                case EnemyController.State.Dead:
                    armLP = -20f;
                    armRP = -40f;
                    armLR = 70f;
                    armRR = -60f;
                    elbowLA = elbowRA = 20f;
                    thighL = -10f;
                    thighR = 8f;
                    kneeLA = 15f;
                    kneeRA = 25f;
                    lean = 0f;
                    bob = 0f;
                    spineRoll = 0f;
                    spineYaw = 0f;
                    headPitch = 0f;
                    headRoll = 30f;
                    break;
            }

            // 내려치기 순간: 팔을 앞으로 휘두름
            if (strikeTimer > 0f && state != EnemyController.State.Dead)
            {
                float k = strikeTimer / 0.25f;
                armLP = armRP = Mathf.Lerp(-40f, -150f, k);
                lean = Mathf.Lerp(28f, 0f, k);
            }

            // 피격 반동
            Quaternion kick = hitKick > 0f ? Quaternion.AngleAxis(hitKick * 25f, hitAxis) : Quaternion.identity;

            if (hips != null)
            {
                var hp = hips.localPosition;
                hp.y = 0.92f - bob;
                hips.localPosition = hp;
            }
            if (spine != null) spine.localRotation = kick * Quaternion.Euler(lean, spineYaw, spineRoll);
            if (neck != null)
            {
                Quaternion headKick = headHit && hitKick > 0f ? Quaternion.AngleAxis(hitKick * 40f, hitAxis) : Quaternion.identity;
                neck.localRotation = headKick * Quaternion.Euler(headPitch - lean * 0.5f, 0f, headRoll);
            }
            if (shoulderL != null) shoulderL.localRotation = Quaternion.Euler(armLP, 0f, -armLR);
            if (shoulderR != null) shoulderR.localRotation = Quaternion.Euler(armRP, 0f, -armRR);
            if (elbowL != null) elbowL.localRotation = Quaternion.Euler(-elbowLA, 0f, 0f);
            if (elbowR != null) elbowR.localRotation = Quaternion.Euler(-elbowRA, 0f, 0f);
            if (hipL != null) hipL.localRotation = Quaternion.Euler(thighL, 0f, state == EnemyController.State.Dead ? 8f : 0f);
            if (hipR != null) hipR.localRotation = Quaternion.Euler(thighR, 0f, state == EnemyController.State.Dead ? -12f : 0f);
            if (kneeL != null) kneeL.localRotation = Quaternion.Euler(kneeLA, 0f, 0f);
            if (kneeR != null) kneeR.localRotation = Quaternion.Euler(kneeRA, 0f, 0f);
        }

        #endregion
    }
}
