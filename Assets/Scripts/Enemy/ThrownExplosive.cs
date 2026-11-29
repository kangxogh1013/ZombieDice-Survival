using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    public enum ProjectileEffect
    {
        Explode,  // 수류탄: 범위 폭발 (좀비도 사망)
        Fire,     // 화염병: 일정 시간 불타는 지역
        Noise     // 빈 병/캔: 떨어진 곳에서 소음 -> 좀비 유인
    }

    /// <summary>
    /// 투척물. 시간(fuse) 또는 충돌 시 효과 발동.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ThrownExplosive : MonoBehaviour
    {
        [Header("효과")]
        [SerializeField] private ProjectileEffect effect = ProjectileEffect.Explode;
        [Tooltip("true 면 부딪히는 순간 발동, false 면 fuseTime 후")]
        [SerializeField] private bool detonateOnImpact;
        [SerializeField, Min(0.1f)] private float fuseTime = 2.5f;
        [SerializeField, Min(0f)] private float noiseRadius = 60f;
        [Tooltip("소음 투척물(빈 병, 캔)이 떨어질 때 소리")]
        [SerializeField] private SoundId impactSound = SoundId.GlassBreak;

        [Header("폭발")]
        [SerializeField, Min(0.5f)] private float radius = 6f;
        [SerializeField, Min(0f)] private float damage = 200f;
        [Tooltip("플레이어가 받는 피해 배율")]
        [SerializeField, Range(0f, 1f)] private float playerDamageMultiplier = 0.4f;

        [Header("화염")]
        [SerializeField, Min(0.5f)] private float fireRadius = 3f;
        [SerializeField, Min(0.5f)] private float fireDuration = 6f;
        [SerializeField, Min(0f)] private float fireDamagePerSecond = 30f;

        private static readonly Collider[] Buffer = new Collider[128];
        private static readonly HashSet<EnemyController> HitEnemies = new HashSet<EnemyController>();

        private bool done;

        private void Start()
        {
            if (!detonateOnImpact) StartCoroutine(FuseRoutine());
        }

        private IEnumerator FuseRoutine()
        {
            yield return new WaitForSeconds(fuseTime);
            Detonate(transform.position);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!detonateOnImpact || done) return;
            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            Detonate(point);
        }

        private void Detonate(Vector3 point)
        {
            if (done) return;
            done = true;

            switch (effect)
            {
                case ProjectileEffect.Explode: Explode(point); break;
                case ProjectileEffect.Fire: SpawnFire(point); break;
                case ProjectileEffect.Noise:
                    Fx.Play(impactSound, point);
                    if (impactSound == SoundId.GlassBreak) Fx.Spawn(EffectId.GlassShards, point);
                    GameEvents.Message(impactSound == SoundId.GlassBreak ? "쨍그랑! 소리가 울렸다" : "깡그랑! 소리가 울렸다");
                    break;
            }

            NoiseSystem.Emit(point, noiseRadius);
            Destroy(gameObject);
        }

        private void Explode(Vector3 center)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            HitEnemies.Clear();
            bool playerHit = false;

            for (int i = 0; i < count; i++)
            {
                var col = Buffer[i];
                // Bounds 기준 거리 (CharacterController 등 모든 콜라이더에서 안전)
                float falloff = 1f - Mathf.Clamp01(Vector3.Distance(center, col.bounds.ClosestPoint(center)) / radius);

                var enemy = col.GetComponentInParent<EnemyController>();
                if (enemy != null)
                {
                    if (HitEnemies.Add(enemy)) enemy.TakeExplosion(damage * Mathf.Max(0.3f, falloff), col.transform.position - center, true);
                    continue;
                }

                var stats = col.GetComponentInParent<PlayerStats>();
                if (stats != null && !playerHit)
                {
                    playerHit = true;
                    stats.TakeHit(damage * playerDamageMultiplier * falloff, BodyPartUtil.RandomHitPart(), 0f, "폭발");
                }
            }
            Fx.Play(SoundId.Explosion, center);
            Fx.Spawn(EffectId.Explosion, center);
            var cam = Camera.main;
            float d = cam != null ? Vector3.Distance(cam.transform.position, center) : 10f;
            Fx.Shake(Mathf.Clamp01(1.2f - d / 25f), 0.7f);
            GameEvents.Message("콰앙!");
        }

        private void SpawnFire(Vector3 point)
        {
            // 바닥 위치
            if (Physics.Raycast(point + Vector3.up, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)) point = hit.point;

            var go = new GameObject("Fire");
            go.transform.position = point + Vector3.up * 0.05f;

            var lightGO = new GameObject("FireLight");
            lightGO.transform.SetParent(go.transform, false);
            lightGO.transform.localPosition = Vector3.up * 1f;
            var l = lightGO.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.5f, 0.2f);
            l.range = fireRadius * 3f;
            l.intensity = 3f;
            lightGO.AddComponent<LightFlicker>().Configure(0.4f, 10f, fireDuration);

            // 불꽃 파티클 / 소리 (EffectsService, AudioService)
            Fx.Spawn(EffectId.Fire, go.transform.position);
            Fx.Play(SoundId.GlassBreak, point);
            Fx.PlayLoop(SoundId.FireLoop, point, fireDuration);

            go.AddComponent<FireArea>().Setup(fireRadius, fireDuration, fireDamagePerSecond, true);
            GameEvents.Message("화염이 번졌다");
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, effect == ProjectileEffect.Fire ? fireRadius : radius);
        }
    }
}
