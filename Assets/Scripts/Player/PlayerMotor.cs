using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 1인칭 이동 / 시점 / 웅크리기 / 발소리.
    /// 최종 속도 = 기본속도 x 부상 x 피로 x 가방 무게 x 민첩 x (웅크리기)
    /// 발소리: 걷기 3m, 달리기 9m, 웅크리기 0 (주변 좀비가 듣는다)
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext ctx;
        [Tooltip("상하 회전시킬 카메라 부모")]
        [SerializeField] private Transform cameraPivot;

        [Header("이동")]
        [SerializeField, Min(0.5f)] private float walkSpeed = 3.5f;
        [SerializeField, Min(0.5f)] private float sprintSpeed = 6f;
        [SerializeField, Range(0.1f, 1f)] private float crouchSpeedMultiplier = 0.5f;
        [SerializeField, Min(0.1f)] private float jumpHeight = 1.1f;
        [SerializeField] private float gravity = -20f;

        [Header("웅크리기")]
        [SerializeField, Min(0.5f)] private float standHeight = 1.8f;
        [SerializeField, Min(0.5f)] private float crouchHeight = 1.1f;
        [SerializeField, Min(0.5f)] private float standEyeHeight = 1.6f;
        [SerializeField, Min(0.3f)] private float crouchEyeHeight = 0.95f;

        [Header("발소리 소음")]
        [SerializeField, Min(0.1f)] private float footstepInterval = 0.5f;
        [SerializeField, Min(0f)] private float walkNoiseRadius = 3f;
        [SerializeField, Min(0f)] private float sprintNoiseRadius = 9f;

        [Header("스태미나 소모")]
        [SerializeField, Min(0f)] private float sprintStaminaPerSec = 15f;
        [SerializeField, Min(0f)] private float jumpStaminaCost = 8f;

        [Header("시점")]
        [SerializeField, Range(0.01f, 1f)] private float mouseSensitivity = 0.12f;
        [SerializeField, Range(30f, 89f)] private float maxPitch = 85f;

        private CharacterController controller;
        private PlayerInputHandler input;
        private float pitch;
        private float verticalVelocity;
        private Vector2 smoothedLook;
        private float nextFootstep;

        public bool InputLocked { get; set; }   // 시작 연출 등에서 이동 잠금
        public bool IsMoving { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public float Pitch => pitch;
        public bool IsGrounded => controller != null && controller.isGrounded;
        // 이번 프레임 수평 이동 속도 (카메라 흔들림 연출용)
        public float HorizontalSpeed { get; private set; }

        public event System.Action Landed;
        public event System.Action Stepped;

        private bool wasGrounded = true;
        private float fallSpeed;

        public void SetPitch(float value)
        {
            pitch = Mathf.Clamp(value, -maxPitch, maxPitch);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (ctx == null) ctx = GetComponent<PlayerContext>();
            input = ctx.Input; // OnDisable 시점에 안전하게 해제하기 위해 캐싱
        }

        private void OnEnable()
        {
            input.JumpPressed += HandleJump;
            input.CrouchToggled += ToggleCrouch;
        }

        private void OnDisable()
        {
            input.JumpPressed -= HandleJump;
            input.CrouchToggled -= ToggleCrouch;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || ctx.Stats.IsDead)
            {
                IsMoving = false;
                return;
            }

            HandleLook();
            HandleMove(Time.deltaTime);
            UpdateCrouchCamera(Time.deltaTime);
        }

        private void HandleLook()
        {
            if (InputLocked || ctx.IsUIBlocking) return;

            var cond = ctx.Conditions;
            Vector2 raw = input.Look * (mouseSensitivity * GameSettings.Sensitivity * cond.LookSensitivityMultiplier);

            // 공포 시 반응성이 낮아져 시점이 굼뜨게 따라온다
            float t = 1f - Mathf.Pow(1f - cond.LookResponsiveness, Time.unscaledDeltaTime * 60f);
            smoothedLook = Vector2.Lerp(smoothedLook, raw, t);

            transform.Rotate(0f, smoothedLook.x, 0f);
            pitch = Mathf.Clamp(pitch - smoothedLook.y, -maxPitch, maxPitch);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void HandleMove(float dt)
        {
            Vector2 move = InputLocked ? Vector2.zero : input.Move;
            Vector3 dir = transform.right * move.x + transform.forward * move.y;
            dir = Vector3.ClampMagnitude(dir, 1f);

            var stats = ctx.Stats;
            var cond = ctx.Conditions;
            var inv = ctx.Inventory;

            bool wantSprint = !InputLocked && !IsCrouching && input.SprintHeld && move.y > 0.1f
                              && stats.CanSprint && cond.CanSprint && stats.Stamina > 1f;

            float speed = (wantSprint ? sprintSpeed : walkSpeed)
                          * (IsCrouching ? crouchSpeedMultiplier : 1f)
                          * stats.MoveSpeedMultiplier
                          * cond.MoveSpeedMultiplier
                          * inv.SpeedMultiplier
                          * ctx.Progression.MoveSpeedMultiplier;

            // 무거울수록 스태미나가 빨리 닳는다
            if (wantSprint) stats.ConsumeStamina(sprintStaminaPerSec * inv.StaminaDrainMultiplier * dt);

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * dt;

            Vector3 before = transform.position;
            controller.Move((dir * speed + Vector3.up * verticalVelocity) * dt);

            Vector3 delta = transform.position - before;
            delta.y = 0f;
            float distance = delta.magnitude;

            IsMoving = distance > 0.0005f;
            HorizontalSpeed = dt > 0f ? distance / dt : 0f;

            // 착지 판정 (일정 속도 이상으로 떨어졌을 때만)
            bool grounded = controller.isGrounded;
            if (!grounded) fallSpeed = Mathf.Min(fallSpeed, verticalVelocity);
            if (grounded && !wasGrounded && fallSpeed < -6f)
            {
                Fx.Play(SoundId.Land, transform.position, 0.8f);
                Landed?.Invoke();
            }
            if (grounded) fallSpeed = 0f;
            wasGrounded = grounded;
            IsSprinting = wantSprint && IsMoving;
            if (IsMoving) cond.AddWalkDistance(distance, IsSprinting);

            EmitFootsteps();
        }

        private void EmitFootsteps()
        {
            if (!IsMoving || !controller.isGrounded || Time.time < nextFootstep) return;
            // 달리면 발걸음 간격이 짧다
            nextFootstep = Time.time + footstepInterval * (IsSprinting ? 0.65f : IsCrouching ? 1.4f : 1f);
            Stepped?.Invoke();

            // 웅크리면 소리는 작게 들리지만 좀비에게 전달되는 소음은 없다
            Fx.Play(SoundId.Footstep, transform.position, IsSprinting ? 0.9f : IsCrouching ? 0.25f : 0.55f);
            if (IsCrouching) return;
            NoiseSystem.Emit(transform.position, IsSprinting ? sprintNoiseRadius : walkNoiseRadius);
        }

        private void ToggleCrouch()
        {
            if (!ctx.CanAct || InputLocked) return;

            if (IsCrouching)
            {
                // 머리 위가 막혀 있으면 못 일어남
                Vector3 top = transform.position + Vector3.up * crouchHeight;
                if (Physics.SphereCast(top, controller.radius * 0.9f, Vector3.up, out _, standHeight - crouchHeight, ~0, QueryTriggerInteraction.Ignore))
                {
                    GameEvents.Message("머리 위가 막혀 일어설 수 없다");
                    return;
                }
            }

            IsCrouching = !IsCrouching;
            float h = IsCrouching ? crouchHeight : standHeight;
            controller.height = h;
            controller.center = new Vector3(0f, h * 0.5f, 0f);
        }

        private void UpdateCrouchCamera(float dt)
        {
            if (cameraPivot == null) return;
            float target = IsCrouching ? crouchEyeHeight : standEyeHeight;
            var p = cameraPivot.localPosition;
            p.y = Mathf.MoveTowards(p.y, target, 4f * dt);
            cameraPivot.localPosition = p;
        }

        private void HandleJump()
        {
            if (!ctx.CanAct || InputLocked || IsCrouching || !controller.isGrounded) return;

            var stats = ctx.Stats;
            if (!stats.CanJump || !ctx.Conditions.CanSprint || stats.Stamina < jumpStaminaCost) return;

            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            stats.ConsumeStamina(jumpStaminaCost * ctx.Inventory.StaminaDrainMultiplier);
        }

        /// <summary>조우 회피 성공 시 문 밖으로 이동 등</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            controller.enabled = false; // CharacterController 는 비활성화 후 위치를 옮겨야 한다
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            controller.enabled = true;
            verticalVelocity = 0f;
        }
    }
}
