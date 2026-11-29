using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 카메라 연출: 화면 흔들림(Fx.Shake), 걷기 머리 흔들림, 사격 반동, 착지 충격, 피격 시 고개 젖힘.
    /// 카메라 오브젝트에 붙인다 (상하 회전은 부모 CameraPivot 이 담당하므로 로컬 위치/회전만 건드린다).
    /// </summary>
    public class CameraFx : MonoBehaviour
    {
        [SerializeField] private PlayerContext ctx;

        [Header("머리 흔들림")]
        [SerializeField, Range(0f, 0.1f)] private float bobVertical = 0.035f;
        [SerializeField, Range(0f, 0.1f)] private float bobHorizontal = 0.02f;
        [SerializeField, Range(1f, 20f)] private float bobFrequency = 9f;

        [Header("흔들림 / 반동")]
        [SerializeField, Range(0f, 5f)] private float maxShakeAngle = 3f;
        [SerializeField, Range(1f, 40f)] private float recoilReturn = 10f;

        private Vector3 basePos;
        private float shakeTrauma;
        private float shakeTime;
        private float recoilPitch;
        private float recoilYaw;
        private float landDip;
        private float hurtRoll;
        private float bobPhase;
        private float bobBlend;

        private void Awake()
        {
            if (ctx == null) ctx = GetComponentInParent<PlayerContext>();
            basePos = transform.localPosition;
        }

        private void OnEnable()
        {
            Fx.ShakeRequested += Shake;
            Fx.PlayerHurt += HandleHurt;
            if (ctx != null)
            {
                ctx.Combat.Fired += HandleFired;
                ctx.Motor.Landed += HandleLanded;
            }
        }

        private void OnDisable()
        {
            Fx.ShakeRequested -= Shake;
            Fx.PlayerHurt -= HandleHurt;
            if (ctx != null)
            {
                ctx.Combat.Fired -= HandleFired;
                ctx.Motor.Landed -= HandleLanded;
            }
        }

        private void Shake(float strength, float duration)
        {
            if (!GameSettings.ScreenShake) return;
            shakeTrauma = Mathf.Clamp01(Mathf.Max(shakeTrauma, strength));
            shakeTime = Mathf.Max(shakeTime, duration);
        }

        private void HandleHurt(float severity)
        {
            hurtRoll = (Random.value < 0.5f ? -1f : 1f) * Mathf.Lerp(3f, 9f, severity);
        }

        private void HandleFired(WeaponData w)
        {
            recoilPitch += w.RecoilKick;
            recoilYaw += Random.Range(-0.4f, 0.4f) * w.RecoilKick;
        }

        private void HandleLanded() => landDip = 0.12f;

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // 머리 흔들림 (이동 속도 비례)
            float speed = ctx != null ? ctx.Motor.HorizontalSpeed : 0f;
            bool grounded = ctx == null || ctx.Motor.IsGrounded;
            float target = grounded && GameSettings.HeadBob ? Mathf.Clamp01(speed / 4f) : 0f;
            bobBlend = Mathf.MoveTowards(bobBlend, target, dt * 4f);
            bobPhase += dt * bobFrequency * Mathf.Lerp(0.7f, 1.3f, Mathf.Clamp01(speed / 6f));
            Vector3 bob = new Vector3(Mathf.Cos(bobPhase * 0.5f) * bobHorizontal, Mathf.Sin(bobPhase) * bobVertical, 0f) * bobBlend;

            // 착지
            landDip = Mathf.MoveTowards(landDip, 0f, dt * 0.6f);
            Vector3 dip = new Vector3(0f, -landDip, 0f);

            // 흔들림 (펄린 노이즈, 남은 시간에 따라 감소)
            Vector3 shakeEuler = Vector3.zero;
            if (shakeTime > 0f)
            {
                shakeTime -= dt;
                float s = shakeTrauma * shakeTrauma * maxShakeAngle;
                float t = Time.time * 25f;
                shakeEuler = new Vector3((Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f, (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f, (Mathf.PerlinNoise(t, t) - 0.5f)) * s;
                if (shakeTime <= 0f) shakeTrauma = 0f;
            }

            // 반동은 위로 튀었다가 천천히 돌아온다
            recoilPitch = Mathf.Lerp(recoilPitch, 0f, 1f - Mathf.Exp(-recoilReturn * dt));
            recoilYaw = Mathf.Lerp(recoilYaw, 0f, 1f - Mathf.Exp(-recoilReturn * dt));
            hurtRoll = Mathf.Lerp(hurtRoll, 0f, 1f - Mathf.Exp(-6f * dt));

            transform.localPosition = basePos + bob + dip;
            transform.localRotation = Quaternion.Euler(-recoilPitch + shakeEuler.x, recoilYaw + shakeEuler.y, hurtRoll + shakeEuler.z);
        }
    }
}
