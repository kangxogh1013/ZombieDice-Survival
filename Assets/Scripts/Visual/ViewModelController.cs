using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 1인칭 손 + 무기 모델과 동작 연출.
    /// - 무기별 절차적 모델 (WeaponModelFactory) 또는 WeaponData.ViewModelPrefab 교체 모델
    /// - 동작: 휘두르기 / 찌르기 / 내려치기 / 밀기 / 사격 반동 / 재장전 / 투척 / 꺼내기
    /// - 상시: 걷기 흔들림, 달리기 자세, 마우스 이동에 따른 흔들림(sway)
    /// 카메라 자식 오브젝트에 붙인다. PlayerCombat 의 이벤트만 구독하고 판정에는 관여하지 않는다.
    /// </summary>
    public class ViewModelController : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext ctx;
        [SerializeField] private ViewModelMaterials materials = new ViewModelMaterials();
        [Tooltip("총구 화염 빛 (없으면 생략)")]
        [SerializeField] private Light muzzleLight;

        [Header("기본 위치 (카메라 기준)")]
        [SerializeField] private Vector3 meleePosition = new Vector3(0.24f, -0.3f, 0.42f);
        [SerializeField] private Vector3 meleeEuler = new Vector3(35f, -5f, 12f);
        [SerializeField] private Vector3 gunPosition = new Vector3(0.15f, -0.17f, 0.3f);
        [SerializeField] private Vector3 throwPosition = new Vector3(0.2f, -0.22f, 0.36f);
        [SerializeField] private Vector3 fistsPosition = new Vector3(0.2f, -0.26f, 0.36f);

        [Header("흔들림")]
        [SerializeField, Range(0f, 0.05f)] private float bobAmount = 0.014f;
        [SerializeField, Range(0f, 10f)] private float swayAmount = 2.5f;
        [SerializeField, Range(1f, 30f)] private float swaySmooth = 10f;

        private readonly Dictionary<WeaponData, GameObject> cache = new Dictionary<WeaponData, GameObject>();
        private GameObject fists;
        private GameObject current;
        private Transform currentMuzzle;
        private WeaponData currentWeapon;
        private WeaponModel currentKind;

        private Transform pivot;           // 흔들림/동작 오프셋을 적용하는 부모
        private Vector3 basePos;
        private Quaternion baseRot = Quaternion.identity;

        // 동작 상태
        private AttackStyle actionStyle;
        private float actionTime = 1f, actionDuration = 0.3f;
        private bool actionIsThrow;
        private float recoil;
        private float reloadTimer, reloadDuration;
        private float roundBounce;
        private float equipTimer = 1f;
        private float bobPhase;
        private Vector2 sway;
        private float sprintBlend;
        private float muzzleLightTimer;

        private void Awake()
        {
            if (ctx == null) ctx = GetComponentInParent<PlayerContext>();
            pivot = new GameObject("VM_Pivot").transform;
            pivot.SetParent(transform, false);
            pivot.gameObject.layer = gameObject.layer;
            if (muzzleLight != null) muzzleLight.enabled = false;
        }

        private void OnEnable()
        {
            if (ctx == null) return;
            ctx.Combat.Swung += HandleSwing;
            ctx.Combat.Fired += HandleFired;
            ctx.Combat.ReloadStarted += HandleReload;
            ctx.Combat.ReloadRoundLoaded += HandleRound;
            ctx.Combat.ReloadFinished += HandleReloadDone;
            ctx.Combat.Thrown += HandleThrow;
            ctx.Inventory.WeaponEquipped += Show;
        }

        private void OnDisable()
        {
            if (ctx == null) return;
            ctx.Combat.Swung -= HandleSwing;
            ctx.Combat.Fired -= HandleFired;
            ctx.Combat.ReloadStarted -= HandleReload;
            ctx.Combat.ReloadRoundLoaded -= HandleRound;
            ctx.Combat.ReloadFinished -= HandleReloadDone;
            ctx.Combat.Thrown -= HandleThrow;
            ctx.Inventory.WeaponEquipped -= Show;
        }

        private void Start() => Show(ctx.Inventory.EquippedWeapon);

        #region 모델 교체

        private void Show(WeaponData w)
        {
            if (current != null) current.SetActive(false);
            currentWeapon = w;
            currentKind = WeaponModelFactory.Resolve(w);

            if (w == null)
            {
                if (fists == null) fists = BuildFists();
                current = fists;
                basePos = fistsPosition;
                baseRot = Quaternion.identity;
            }
            else
            {
                if (!cache.TryGetValue(w, out current) || current == null)
                {
                    current = BuildFor(w);
                    cache[w] = current;
                }

                if (w.IsGun)
                {
                    basePos = gunPosition;
                    baseRot = Quaternion.identity;
                }
                else if (w.WeaponType == WeaponType.Throwable)
                {
                    basePos = throwPosition;
                    baseRot = Quaternion.Euler(-10f, -10f, 0f);
                }
                else
                {
                    basePos = meleePosition;
                    baseRot = Quaternion.Euler(meleeEuler);
                }
            }

            current.SetActive(true);
            var m = current.transform.Find("Muzzle");
            currentMuzzle = m != null ? m : FindDeep(current.transform, "Muzzle");
            equipTimer = 0f;
            reloadTimer = 0f;
            actionTime = 1f;
        }

        private GameObject BuildFor(WeaponData w)
        {
            if (w.ViewModelPrefab != null)
            {
                // 에셋 스토어 모델 교체 슬롯
                var go = Instantiate(w.ViewModelPrefab, pivot, false);
                go.transform.localPosition = w.ViewModelOffset;
                go.transform.localRotation = Quaternion.Euler(w.ViewModelEuler);
                go.transform.localScale = Vector3.one * w.ViewModelScale;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SetLayer(go.transform, gameObject.layer);
                return go;
            }
            return WeaponModelFactory.Build(WeaponModelFactory.Resolve(w), pivot, materials, w.WorldColor);
        }

        private GameObject BuildFists()
        {
            var root = new GameObject("VM_Fists");
            root.layer = gameObject.layer;
            root.transform.SetParent(pivot, false);
            WeaponModelFactory.AddHand(root.transform, "HandR", new Vector3(0.02f, 0f, 0f), materials, false);
            WeaponModelFactory.AddHand(root.transform, "HandL", new Vector3(-0.4f, 0f, 0f), materials, false, true);
            return root;
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        private static Transform FindDeep(Transform t, string n)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.name == n) return c;
                var r = FindDeep(c, n);
                if (r != null) return r;
            }
            return null;
        }

        #endregion

        #region 이벤트

        private void HandleSwing(AttackStyle style)
        {
            actionStyle = style;
            actionIsThrow = false;
            actionTime = 0f;
            var w = currentWeapon;
            float cd = w != null && w.WeaponType == WeaponType.Melee ? w.Cooldown : 0.5f;
            actionDuration = style == AttackStyle.Overhead ? Mathf.Clamp(cd * 0.85f, 0.35f, 1f)
                           : style == AttackStyle.Stab ? Mathf.Clamp(cd * 0.7f, 0.2f, 0.5f)
                           : Mathf.Clamp(cd * 0.8f, 0.25f, 0.7f);
        }

        private void HandleThrow()
        {
            actionIsThrow = true;
            actionTime = 0f;
            actionDuration = 0.45f;
        }

        private void HandleFired(WeaponData w)
        {
            recoil = Mathf.Min(1.5f, recoil + 0.6f + w.RecoilKick * 0.15f);
            Vector3 pos = currentMuzzle != null ? currentMuzzle.position : transform.position + transform.forward * 0.6f;
            Fx.Spawn(EffectId.MuzzleFlash, pos, transform.forward);
            if (muzzleLight != null)
            {
                muzzleLight.transform.position = pos;
                muzzleLight.enabled = true;
                muzzleLightTimer = 0.05f;
            }
        }

        private void HandleReload(WeaponData w)
        {
            reloadDuration = w.ReloadStyle == ReloadStyle.SingleRound ? 99f : Mathf.Max(0.2f, ctx.Combat.ReloadDuration);
            reloadTimer = 0.0001f;
        }

        private void HandleRound() => roundBounce = 1f;
        private void HandleReloadDone() => reloadTimer = 0f;

        #endregion

        private void LateUpdate()
        {
            if (current == null || pivot == null) return;
            float dt = Time.deltaTime;

            // 총구 빛
            if (muzzleLight != null && muzzleLight.enabled)
            {
                muzzleLightTimer -= dt;
                if (muzzleLightTimer <= 0f) muzzleLight.enabled = false;
            }

            Vector3 pos = basePos;
            Quaternion rot = baseRot;

            // 꺼내기: 아래에서 올라옴
            if (equipTimer < 1f)
            {
                equipTimer = Mathf.Min(1f, equipTimer + dt / 0.28f);
                float e = 1f - Mathf.SmoothStep(0f, 1f, equipTimer);
                pos += new Vector3(0f, -0.25f * e, -0.05f * e);
                rot *= Quaternion.Euler(40f * e, 0f, 0f);
            }

            // 걷기 흔들림 / 달리기 자세
            var motor = ctx.Motor;
            float speed = motor != null ? motor.HorizontalSpeed : 0f;
            float amp = Mathf.Clamp01(speed / 4f) * (GameSettings.HeadBob ? 1f : 0.3f);
            bobPhase += dt * (4f + speed * 1.6f);
            pos += new Vector3(Mathf.Sin(bobPhase) * bobAmount * amp, -Mathf.Abs(Mathf.Cos(bobPhase)) * bobAmount * amp, 0f);
            // 숨쉬기
            pos.y += Mathf.Sin(Time.time * 1.6f) * 0.003f;

            bool sprint = motor != null && motor.IsSprinting && actionTime >= 1f && reloadTimer <= 0f;
            sprintBlend = Mathf.MoveTowards(sprintBlend, sprint ? 1f : 0f, dt * 5f);
            if (sprintBlend > 0f)
            {
                bool gun = currentWeapon != null && currentWeapon.IsGun;
                pos += new Vector3(0.04f, -0.07f, -0.04f) * sprintBlend;
                rot *= Quaternion.Euler(gun ? new Vector3(12f, -35f, 18f) * sprintBlend : new Vector3(-15f, 0f, -12f) * sprintBlend);
            }

            // 마우스 흔들림 (화면 회전 반대 방향으로 살짝 늦게 따라옴)
            Vector2 look = ctx.CanAct ? ctx.Input.Look : Vector2.zero;
            Vector2 target = Vector2.ClampMagnitude(new Vector2(-look.x, -look.y) * 0.06f * swayAmount, swayAmount * 2.5f);
            sway = Vector2.Lerp(sway, target, 1f - Mathf.Exp(-swaySmooth * dt));
            rot *= Quaternion.Euler(-sway.y, sway.x, sway.x * 0.5f);

            // 공격 동작
            if (actionTime < 1f)
            {
                actionTime = Mathf.Min(1f, actionTime + dt / actionDuration);
                if (actionIsThrow) ApplyThrow(actionTime, ref pos, ref rot);
                else ApplyAction(actionStyle, actionTime, ref pos, ref rot);
            }

            // 반동
            if (recoil > 0f)
            {
                pos += new Vector3(0f, 0.01f * recoil, -0.06f * recoil);
                rot *= Quaternion.Euler(-8f * recoil, 0f, 0f);
                recoil = Mathf.MoveTowards(recoil, 0f, dt * 7f);
            }

            // 재장전: 총을 기울여 내림
            if (reloadTimer > 0f)
            {
                reloadTimer += dt;
                float k = Mathf.Clamp01(reloadTimer / 0.2f);
                if (reloadDuration < 90f) k = Mathf.Min(k, Mathf.Clamp01((reloadDuration - reloadTimer) / 0.2f));
                pos += new Vector3(-0.03f, -0.08f, 0f) * k;
                rot *= Quaternion.Euler(20f * k, 0f, 35f * k);
                if (reloadDuration < 90f && reloadTimer >= reloadDuration) reloadTimer = 0f;
            }
            if (roundBounce > 0f)
            {
                pos += new Vector3(0f, -0.02f * roundBounce, 0f);
                roundBounce = Mathf.MoveTowards(roundBounce, 0f, dt * 6f);
            }

            pivot.localPosition = pos;
            pivot.localRotation = rot;
        }

        // 3단계 키프레임: 0 -> 예비동작 -> 타격 -> 0
        private static void Key(float k, float a, float b, Vector3 wp, Vector3 wr, Vector3 sp, Vector3 sr, ref Vector3 pos, ref Quaternion rot)
        {
            Vector3 p, r;
            if (k < a)
            {
                float u = Mathf.SmoothStep(0f, 1f, k / a);
                p = wp * u;
                r = wr * u;
            }
            else if (k < b)
            {
                float u = (k - a) / (b - a);
                u = 1f - (1f - u) * (1f - u); // 빠르게 내려침
                p = Vector3.Lerp(wp, sp, u);
                r = Vector3.Lerp(wr, sr, u);
            }
            else
            {
                float u = Mathf.SmoothStep(0f, 1f, (k - b) / (1f - b));
                p = Vector3.Lerp(sp, Vector3.zero, u);
                r = Vector3.Lerp(sr, Vector3.zero, u);
            }
            pos += p;
            rot *= Quaternion.Euler(r);
        }

        private void ApplyAction(AttackStyle style, float k, ref Vector3 pos, ref Quaternion rot)
        {
            switch (style)
            {
                case AttackStyle.Stab:
                    Key(k, 0.3f, 0.55f, new Vector3(0.02f, 0f, -0.08f), new Vector3(45f, 0f, -10f),
                        new Vector3(-0.08f, 0.08f, 0.28f), new Vector3(70f, 0f, -10f), ref pos, ref rot);
                    break;
                case AttackStyle.Overhead:
                    Key(k, 0.4f, 0.6f, new Vector3(0f, 0.16f, -0.06f), new Vector3(-70f, 0f, 0f),
                        new Vector3(-0.08f, -0.15f, 0.12f), new Vector3(75f, 0f, 5f), ref pos, ref rot);
                    break;
                case AttackStyle.Push:
                    Key(k, 0.25f, 0.5f, new Vector3(0f, 0f, -0.06f), Vector3.zero,
                        new Vector3(-0.08f, 0.05f, 0.24f), new Vector3(-10f, 0f, 0f), ref pos, ref rot);
                    break;
                default:
                    Key(k, 0.3f, 0.55f, new Vector3(0.08f, 0.1f, -0.05f), new Vector3(-40f, 35f, -35f),
                        new Vector3(-0.3f, -0.1f, 0.14f), new Vector3(60f, -55f, 40f), ref pos, ref rot);
                    break;
            }
        }

        private static void ApplyThrow(float k, ref Vector3 pos, ref Quaternion rot)
        {
            Key(k, 0.4f, 0.65f, new Vector3(0.05f, 0.12f, -0.15f), new Vector3(-50f, 0f, 0f),
                new Vector3(-0.05f, 0.05f, 0.3f), new Vector3(40f, 0f, 0f), ref pos, ref rot);
        }
    }
}
