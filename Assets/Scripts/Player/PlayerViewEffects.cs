using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 시야 연출: 공포/머리 부상 시 FOV 축소, 달리기 시 확대. 손전등 [F] 토글.
    /// 밤에 손전등을 켜면 잘 보이지만 좀비도 플레이어를 더 멀리서 알아챈다 (EnemyController 참고).
    /// </summary>
    public class PlayerViewEffects : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext ctx;
        [SerializeField] private Light flashlight;

        [Header("FOV")]
        [SerializeField, Range(40f, 100f)] private float baseFov = 75f;
        [Tooltip("공포 상태 FOV (시야가 좁아짐)")]
        [SerializeField, Range(30f, 90f)] private float fearFov = 50f;
        [SerializeField, Range(0f, 20f)] private float headInjuryFovPenalty = 8f;
        [SerializeField, Range(0f, 15f)] private float sprintFovBonus = 6f;
        [SerializeField, Min(0.1f)] private float fovLerpSpeed = 4f;

        private PlayerInputHandler input;

        public bool FlashlightOn => flashlight != null && flashlight.enabled;

        private void Awake()
        {
            if (ctx == null) ctx = GetComponent<PlayerContext>();
            input = ctx.Input;
            if (flashlight != null) flashlight.enabled = false;
        }

        private void OnEnable() => input.FlashlightToggled += ToggleFlashlight;
        private void OnDisable() => input.FlashlightToggled -= ToggleFlashlight;

        private void Update()
        {
            var cam = ctx.Camera;
            if (cam == null) return;

            // 기본 FOV 는 설정 화면 값 (baseFov 와의 차이만큼 공포 FOV 도 이동)
            float fov = GameSettings.Fov;
            float target = ctx.Conditions.IsFeared ? fearFov + (fov - baseFov) : fov;
            if (ctx.Stats.IsHeadInjured) target -= headInjuryFovPenalty;
            if (ctx.Motor.IsSprinting) target += sprintFovBonus;

            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, target, 1f - Mathf.Exp(-fovLerpSpeed * Time.unscaledDeltaTime));

            // 손전등을 버리면 꺼진다
            if (FlashlightOn && !ctx.Inventory.HasTool(ToolType.Flashlight)) flashlight.enabled = false;
        }

        private void ToggleFlashlight()
        {
            if (!ctx.CanAct || flashlight == null) return;
            if (!ctx.Inventory.HasTool(ToolType.Flashlight))
            {
                GameEvents.Message("손전등이 없다");
                return;
            }
            flashlight.enabled = !flashlight.enabled;
            Fx.Play2D(SoundId.UIClick, 0.8f);
            if (flashlight.enabled && WorldState.IsNight) GameEvents.Message("불빛이 좀비의 눈에 띌 수 있다");
        }
    }
}
