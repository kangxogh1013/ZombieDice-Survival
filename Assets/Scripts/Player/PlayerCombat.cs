using System;
using System.Collections;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 근접 공격(무기별 동작) / 총기 사격 / 투척 / 재장전 / 단축키 무기 교체.
    /// 맨손 = 밀기 (피해 없음, 넉백). 넘어진 좀비는 [E] 로 머리를 내려찍는다 (EnemyController).
    /// 리볼버, 펌프 샷건은 한 발씩 장전하고 공격하면 장전이 끊긴다.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext ctx;
        [Tooltip("카메라 자식의 무기 모델 (공격 동작 연출)")]
        [SerializeField] private Transform viewModel;
        [SerializeField] private Renderer viewModelRenderer;
        [SerializeField] private AudioSource audioSource;

        [Header("맨손 (밀기)")]
        [SerializeField, Min(0.5f)] private float pushRange = 1.6f;
        [SerializeField, Min(0.1f)] private float pushCooldown = 0.6f;
        [SerializeField, Min(0f)] private float pushStaminaCost = 6f;
        [Tooltip("맨손으로 넘어진 좀비 머리를 밟을 때 피해")]
        [SerializeField, Min(0f)] private float stompDamage = 25f;

        [Header("내려찍기 (넘어진 적 마무리)")]
        [Tooltip("무기 피해에 곱해지는 배율")]
        [SerializeField, Range(1f, 4f)] private float finisherMultiplier = 2f;

        [Header("판정")]
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField, Range(0.05f, 0.6f)] private float meleeRadius = 0.25f;

        private PlayerInputHandler input;
        private Inventory inventory;
        private CharacterController body;
        private float nextAttackTime;
        private float reloadEndTime;
        private float nextRoundTime;
        private Vector3 viewModelBasePos;
        private Quaternion viewModelBaseRot;
        private Coroutine swingRoutine;

        public bool IsReloading { get; private set; }
        public WeaponData Weapon => inventory.EquippedWeapon;
        public float ReloadDuration { get; private set; }

        // 1인칭 모델 / 카메라 연출용 이벤트 (ViewModelController, CameraFx 가 구독)
        public event Action<AttackStyle> Swung;
        public event Action<WeaponData> Fired;
        public event Action<WeaponData> ReloadStarted;
        public event Action ReloadRoundLoaded;
        public event Action ReloadFinished;
        public event Action Thrown;

        private void Awake()
        {
            if (ctx == null) ctx = GetComponent<PlayerContext>();
            input = ctx.Input;
            inventory = ctx.Inventory;
            body = GetComponent<CharacterController>();
            if (viewModel != null)
            {
                viewModelBasePos = viewModel.localPosition;
                viewModelBaseRot = viewModel.localRotation;
            }
        }

        private void OnEnable()
        {
            input.AttackPressed += HandleAttackPressed;
            input.ReloadPressed += StartReload;
            input.HotbarPressed += HandleHotbar;
            inventory.WeaponEquipped += HandleWeaponEquipped;
        }

        private void OnDisable()
        {
            input.AttackPressed -= HandleAttackPressed;
            input.ReloadPressed -= StartReload;
            input.HotbarPressed -= HandleHotbar;
            inventory.WeaponEquipped -= HandleWeaponEquipped;
        }

        private void Start() => HandleWeaponEquipped(Weapon);

        private void Update()
        {
            if (IsReloading) UpdateReload();

            var w = Weapon;
            if (w != null && w.IsGun && w.IsAutomatic && input.AttackHeld) TryAttack();
        }

        private void HandleAttackPressed()
        {
            var w = Weapon;

            // 한 발씩 장전 중이면 공격으로 장전을 끊는다
            if (IsReloading && w != null && w.ReloadStyle == ReloadStyle.SingleRound && inventory.GetLoadedAmmo(w) > 0)
            {
                IsReloading = false;
            }

            if (w != null && w.IsGun && w.IsAutomatic) return; // Update 에서 처리
            TryAttack();
        }

        private void TryAttack()
        {
            if (!ctx.CanAct || Time.time < nextAttackTime || IsReloading) return;

            var w = Weapon;
            if (w == null)
            {
                Melee(0f, pushRange, pushCooldown, 1f, pushStaminaCost, AttackStyle.Push);
                return;
            }

            switch (w.WeaponType)
            {
                case WeaponType.Melee: Melee(w.Damage, w.Reach, w.Cooldown, w.NoiseRadius, w.StaminaCost, w.AttackStyle); break;
                case WeaponType.Gun: Shoot(w); break;
                case WeaponType.Throwable: Throw(w); break;
            }
        }

        private float CooldownMultiplier => ctx.Stats.AttackCooldownMultiplier * ctx.Conditions.AttackCooldownMultiplier;

        #region 근접

        private void Melee(float damage, float range, float cooldown, float noise, float staminaCost, AttackStyle style)
        {
            nextAttackTime = Time.time + cooldown * CooldownMultiplier;

            var stats = ctx.Stats;
            damage *= ctx.Progression.MeleeDamageMultiplier;
            if (stats.Stamina < staminaCost) damage *= 0.5f; // 지치면 힘 빠진 공격
            stats.ConsumeStamina(staminaCost * inventory.StaminaDrainMultiplier);

            var cam = ctx.Camera.transform;
            var ray = new Ray(cam.position, cam.forward);
            if (Physics.SphereCast(ray, meleeRadius, out var hit, range, hitMask, QueryTriggerInteraction.Ignore))
            {
                var door = hit.collider.GetComponentInParent<LockableDoor>();
                if (door != null && door.IsLocked) door.TryBreak(ctx);
                else
                {
                    var hitbox = hit.collider.GetComponent<Hitbox>();
                    if (hitbox == null && style != AttackStyle.Push)
                    {
                        // 벽, 가구 등
                        Fx.Play(SoundId.HitWall, hit.point, 0.8f);
                        Fx.Spawn(EffectId.Dust, hit.point, hit.normal);
                        Fx.Shake(0.08f, 0.1f);
                    }
                    if (hitbox != null)
                    {
                        hitbox.ReceiveHit(new HitInfo
                        {
                            damage = damage,
                            point = hit.point,
                            direction = ray.direction,
                            fromPlayer = true,
                            isMelee = true,
                            style = style
                        });
                    }
                }
            }

            if (noise > 0f) NoiseSystem.Emit(transform.position, noise);
            PlayUseSound();
            Fx.Play2D(style == AttackStyle.Push ? SoundId.Push : SoundId.Swing, 0.7f);
            PlaySwing(style);
        }

        /// <summary>넘어진 적 마무리 피해 (맨손이면 밟기)</summary>
        public float GetFinisherDamage()
        {
            var w = Weapon;
            float baseDamage = w != null && w.WeaponType == WeaponType.Melee ? w.Damage * finisherMultiplier : stompDamage;
            return baseDamage * ctx.Progression.MeleeDamageMultiplier;
        }

        public void PlaySwing(AttackStyle style)
        {
            Swung?.Invoke(style);
            if (viewModel == null) return;
            if (swingRoutine != null) StopCoroutine(swingRoutine);
            swingRoutine = StartCoroutine(SwingRoutine(style));
        }

        // 동작별 무기 모델 연출
        private IEnumerator SwingRoutine(AttackStyle style)
        {
            float duration;
            switch (style)
            {
                case AttackStyle.Stab: duration = 0.15f; break;
                case AttackStyle.Overhead: duration = 0.35f; break;
                case AttackStyle.Push: duration = 0.2f; break;
                default: duration = 0.2f; break;
            }

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / duration;
                float k = Mathf.Clamp01(t);
                float a = Mathf.Sin(k * Mathf.PI); // 0 -> 1 -> 0

                switch (style)
                {
                    case AttackStyle.Stab:
                    case AttackStyle.Push:
                        viewModel.localPosition = viewModelBasePos + new Vector3(0f, 0f, a * 0.3f);
                        viewModel.localRotation = viewModelBaseRot;
                        break;
                    case AttackStyle.Overhead:
                        // 들어 올렸다가 내리찍기
                        float angle = Mathf.Lerp(-60f, 80f, Mathf.SmoothStep(0f, 1f, k));
                        viewModel.localRotation = viewModelBaseRot * Quaternion.Euler(angle * a, 0f, 0f);
                        break;
                    default:
                        viewModel.localRotation = viewModelBaseRot * Quaternion.Euler(a * 70f, -a * 25f, 0f);
                        break;
                }
                yield return null;
            }

            viewModel.localPosition = viewModelBasePos;
            viewModel.localRotation = viewModelBaseRot;
            swingRoutine = null;
        }

        #endregion

        #region 총기

        private void Shoot(WeaponData w)
        {
            int loaded = inventory.GetLoadedAmmo(w);
            if (loaded <= 0)
            {
                Fx.Play2D(SoundId.DryFire);
                GameEvents.Message("탄이 없다");
                StartReload();
                return;
            }

            nextAttackTime = Time.time + w.Cooldown * CooldownMultiplier;
            inventory.SetLoadedAmmo(w, loaded - 1);

            var cam = ctx.Camera.transform;
            float spread = w.SpreadAngle * ctx.Stats.AimSpreadMultiplier * ctx.Conditions.SpreadMultiplier;

            for (int i = 0; i < w.PelletCount; i++)
            {
                Vector3 dir = cam.rotation * Quaternion.Euler(UnityEngine.Random.Range(-spread, spread), UnityEngine.Random.Range(-spread, spread), 0f) * Vector3.forward;
                if (!Physics.Raycast(cam.position, dir, out var hit, w.Reach, hitMask, QueryTriggerInteraction.Ignore)) continue;

                var hitbox = hit.collider.GetComponent<Hitbox>();
                if (hitbox == null)
                {
                    Fx.Spawn(EffectId.Impact, hit.point, hit.normal);
                    if (i == 0) Fx.Play(SoundId.HitWall, hit.point, 0.4f);
                }
                if (hitbox != null)
                {
                    hitbox.ReceiveHit(new HitInfo
                    {
                        damage = w.Damage,
                        point = hit.point,
                        direction = dir,
                        fromPlayer = true,
                        isMelee = false,
                        style = AttackStyle.Swing
                    });
                }
            }

            NoiseSystem.Emit(transform.position, w.NoiseRadius); // 총소리 -> 좀비가 몰려온다
            ctx.Conditions.RegisterShot();
            PlayUseSound();
            Fx.Play2D(GunSound(w));
            Fx.Shake(0.05f + w.RecoilKick * 0.03f, 0.1f);
            Fired?.Invoke(w);
            if (WeaponModelFactory.Resolve(w) == WeaponModel.Shotgun) StartCoroutine(PumpRoutine());
            StartCoroutine(RecoilRoutine());
        }

        private static SoundId GunSound(WeaponData w)
        {
            switch (WeaponModelFactory.Resolve(w))
            {
                case WeaponModel.Shotgun: return SoundId.ShotShotgun;
                case WeaponModel.Rifle: return SoundId.ShotRifle;
                case WeaponModel.Smg: return SoundId.ShotSmg;
                default: return SoundId.ShotRevolver;
            }
        }

        private IEnumerator PumpRoutine()
        {
            yield return new WaitForSeconds(0.35f);
            Fx.Play2D(SoundId.ShotgunPump, 0.8f);
        }

        private IEnumerator RecoilRoutine()
        {
            if (viewModel == null) yield break;
            viewModel.localPosition = viewModelBasePos + new Vector3(0f, 0.02f, -0.08f);
            yield return null;
            yield return null;
            viewModel.localPosition = viewModelBasePos;
        }

        private float ReloadTimeScale => ctx.Conditions.ReloadMultiplier * ctx.Stats.AttackCooldownMultiplier * ctx.Progression.ReloadMultiplier;

        private void StartReload()
        {
            var w = Weapon;
            if (!ctx.CanAct || w == null || !w.IsGun || IsReloading) return;

            if (inventory.GetLoadedAmmo(w) >= w.MagazineSize) return;
            if (inventory.GetReserveAmmo(w.UsesAmmo) <= 0)
            {
                GameEvents.Message("남은 탄약이 없다");
                return;
            }

            IsReloading = true;
            float t = w.ReloadTime * ReloadTimeScale;
            ReloadDuration = t;
            ReloadStarted?.Invoke(w);
            Fx.Play2D(w.ReloadStyle == ReloadStyle.SingleRound ? SoundId.ReloadShell : SoundId.ReloadMag, 0.8f);
            reloadEndTime = Time.time + t;
            nextRoundTime = Time.time + t;
            GameEvents.Message(w.ReloadStyle == ReloadStyle.SingleRound ? "한 발씩 장전 중... (공격하면 중단)" : "재장전 중...");
        }

        private void UpdateReload()
        {
            var w = Weapon;
            if (w == null || !w.IsGun)
            {
                IsReloading = false;
                return;
            }

            if (w.ReloadStyle == ReloadStyle.SingleRound)
            {
                if (Time.time < nextRoundTime) return;
                int loaded = inventory.GetLoadedAmmo(w);
                if (inventory.ConsumeReserveAmmo(w.UsesAmmo, 1) > 0)
                {
                    inventory.SetLoadedAmmo(w, loaded + 1);
                    ReloadRoundLoaded?.Invoke();
                    Fx.Play2D(SoundId.ReloadShell, 0.7f);
                }

                bool full = inventory.GetLoadedAmmo(w) >= w.MagazineSize;
                bool empty = inventory.GetReserveAmmo(w.UsesAmmo) <= 0;
                if (full || empty)
                {
                    IsReloading = false;
                    ReloadFinished?.Invoke();
                    if (WeaponModelFactory.Resolve(w) == WeaponModel.Shotgun) Fx.Play2D(SoundId.ShotgunPump, 0.8f);
                }
                else nextRoundTime = Time.time + w.ReloadTime * ReloadTimeScale;
                return;
            }

            if (Time.time < reloadEndTime) return;
            IsReloading = false;
            ReloadFinished?.Invoke();
            int current = inventory.GetLoadedAmmo(w);
            int got = inventory.ConsumeReserveAmmo(w.UsesAmmo, w.MagazineSize - current);
            inventory.SetLoadedAmmo(w, current + got);
        }

        #endregion

        #region 투척

        private void Throw(WeaponData w)
        {
            if (w.ProjectilePrefab == null) return;
            nextAttackTime = Time.time + w.Cooldown;

            var cam = ctx.Camera.transform;
            var go = Instantiate(w.ProjectilePrefab, cam.position + cam.forward * 0.6f, cam.rotation);
            // 던진 물건이 내 몸에 부딪혀 바로 터지지 않도록
            if (body != null && go.TryGetComponent<Collider>(out var projCol)) Physics.IgnoreCollision(projCol, body);
            if (go.TryGetComponent<Rigidbody>(out var rb))
                rb.AddForce(cam.forward * w.ThrowForce + Vector3.up * 2f, ForceMode.VelocityChange);

            inventory.Remove(w, 1);
            Fx.Play2D(SoundId.Swing, 0.6f);
            Thrown?.Invoke();
        }

        #endregion

        private void HandleHotbar(int index)
        {
            if (!ctx.CanAct) return;
            var w = inventory.GetWeaponByHotbar(index);
            if (w != null) inventory.Equip(w);
        }

        private void HandleWeaponEquipped(WeaponData w)
        {
            IsReloading = false; // 교체하면 재장전 취소
            if (viewModelRenderer != null)
            {
                viewModelRenderer.enabled = w != null;
                if (w != null) ColorUtil.SetColor(viewModelRenderer, w.WorldColor);
            }
            if (viewModel != null && w != null)
            {
                float length = w.IsGun ? 0.45f : Mathf.Clamp(w.Reach * 0.3f, 0.25f, 0.8f);
                viewModel.localScale = new Vector3(0.07f, 0.07f, length);
            }
        }

        private void PlayUseSound()
        {
            var w = Weapon;
            if (audioSource != null && w != null && w.UseSound != null) audioSource.PlayOneShot(w.UseSound);
        }

        private void OnDrawGizmosSelected()
        {
            var cam = ctx != null ? ctx.Camera : GetComponentInChildren<Camera>();
            if (cam == null) return;
            Gizmos.color = Color.red;
            float range = Application.isPlaying && Weapon != null ? Weapon.Reach : pushRange;
            Gizmos.DrawRay(cam.transform.position, cam.transform.forward * range);
            Gizmos.DrawWireSphere(cam.transform.position + cam.transform.forward * range, meleeRadius);
        }
    }
}
