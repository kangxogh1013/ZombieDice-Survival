using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieDice
{
    /// <summary>
    /// 파티클 / 데칼 연출 (총구 화염, 피, 핏자국, 충돌 먼지, 불꽃, 폭발, 불길, 유리 파편).
    /// 파티클 시스템은 코드로 한 번 만들어 풀링하고 Fx.Spawn 요청이 오면 위치만 옮겨 재생한다 (런타임 생성 없음).
    /// 에셋 스토어 이펙트로 바꾸려면 overrides 에 EffectId 와 프리팹을 넣는다 (프리팹의 ParticleSystem 을 재생).
    /// </summary>
    public class EffectsService : MonoBehaviour
    {
        [System.Serializable]
        public class EffectOverride
        {
            public EffectId id;
            public GameObject prefab;
            [Range(1, 16)] public int poolSize = 4;
        }

        [Header("머티리얼 (Setup Window 가 생성)")]
        [Tooltip("가산 블렌딩 (불꽃, 총구 화염)")]
        [SerializeField] private Material additive;
        [Tooltip("알파 블렌딩 (피, 연기, 먼지)")]
        [SerializeField] private Material alpha;
        [Tooltip("바닥 핏자국 데칼")]
        [SerializeField] private Material bloodDecal;

        [Header("교체 슬롯")]
        [SerializeField] private List<EffectOverride> overrides = new List<EffectOverride>();

        [Header("수량")]
        [SerializeField, Range(4, 64)] private int maxDecals = 24;

        private class Pool
        {
            public ParticleSystem[] items;
            public int next;
        }

        private readonly Dictionary<EffectId, Pool> pools = new Dictionary<EffectId, Pool>();
        private Transform[] decals;
        private float[] decalAge;
        private float[] decalSize;
        private int nextDecal;
        private Light[] flashLights;
        private float[] flashTimers;
        private float[] flashDurations;
        private float[] flashIntensity;
        private int nextFlash;

        private void Awake()
        {
            BuildPool(EffectId.MuzzleFlash, 6, CreateMuzzle);
            BuildPool(EffectId.Blood, 8, CreateBlood);
            BuildPool(EffectId.Impact, 8, CreateImpact);
            BuildPool(EffectId.Sparks, 6, CreateSparks);
            BuildPool(EffectId.Dust, 6, CreateDust);
            BuildPool(EffectId.Explosion, 3, CreateExplosion);
            BuildPool(EffectId.Fire, 4, CreateFire);
            BuildPool(EffectId.GlassShards, 3, CreateGlass);

            foreach (var o in overrides)
            {
                if (o == null || o.prefab == null) continue;
                var items = new ParticleSystem[o.poolSize];
                for (int i = 0; i < items.Length; i++)
                {
                    var go = Instantiate(o.prefab, transform);
                    go.SetActive(true);
                    items[i] = go.GetComponentInChildren<ParticleSystem>();
                }
                pools[o.id] = new Pool { items = items };
            }

            BuildDecals();
            BuildFlashLights(4);
        }

        private void OnEnable() => Fx.EffectAt += Spawn;
        private void OnDisable() => Fx.EffectAt -= Spawn;

        private void Spawn(EffectId id, Vector3 position, Vector3 normal)
        {
            if (id == EffectId.BloodPool)
            {
                PlaceDecal(position);
                return;
            }

            if (pools.TryGetValue(id, out var pool) && pool.items.Length > 0)
            {
                var ps = pool.items[pool.next];
                pool.next = (pool.next + 1) % pool.items.Length;
                if (ps != null)
                {
                    ps.transform.SetPositionAndRotation(position, Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.up));
                    ps.Clear(true);
                    ps.Play(true);
                }
            }

            switch (id)
            {
                case EffectId.MuzzleFlash: Flash(position, new Color(1f, 0.75f, 0.4f), 4f, 6f, 0.05f); break;
                case EffectId.Explosion: Flash(position, new Color(1f, 0.6f, 0.3f), 12f, 18f, 0.35f); break;
                case EffectId.Blood:
                    // 바닥에 피가 튄다 (가끔)
                    if (Random.value < 0.35f) PlaceDecal(position, 0.35f);
                    break;
            }
        }

        #region 파티클 생성

        private void BuildPool(EffectId id, int size, System.Func<ParticleSystem> factory)
        {
            var items = new ParticleSystem[size];
            for (int i = 0; i < size; i++)
            {
                items[i] = factory();
                items[i].name = id + "_" + i;
                items[i].transform.SetParent(transform, false);
            }
            pools[id] = new Pool { items = items };
        }

        private ParticleSystem NewSystem(string n, bool add, out ParticleSystem.MainModule main)
        {
            var go = new GameObject(n);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = add ? additive : alpha;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            return ps;
        }

        private static void Burst(ParticleSystem ps, int min, int max, float time = 0f)
        {
            var e = ps.emission;
            e.SetBursts(new[] { new ParticleSystem.Burst(time, (short)min, (short)max) });
        }

        private static void Cone(ParticleSystem ps, float angle, float radius)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
        }

        private static void Sphere(ParticleSystem ps, float radius)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
        }

        private static void FadeOut(ParticleSystem ps, Color start, Color end)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                      new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(start.a * 0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        private static void Grow(ParticleSystem ps, float from, float to)
        {
            var s = ps.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
        }

        private ParticleSystem CreateMuzzle()
        {
            var ps = NewSystem("Muzzle", true, out var m);
            m.duration = 0.1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            m.startColor = new Color(1f, 0.8f, 0.45f, 1f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            Burst(ps, 5, 8);
            Cone(ps, 12f, 0.01f);
            return ps;
        }

        private ParticleSystem CreateBlood()
        {
            var ps = NewSystem("Blood", false, out var m);
            m.duration = 0.3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 4f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.13f);
            m.startColor = new Color(0.45f, 0.02f, 0.02f, 0.95f);
            m.gravityModifier = 1.3f;
            Burst(ps, 14, 22);
            Cone(ps, 35f, 0.03f);
            FadeOut(ps, new Color(0.5f, 0.03f, 0.03f, 0.95f), new Color(0.25f, 0f, 0f, 0f));

            // 피 안개 (자식)
            var mist = NewSystem("Mist", false, out var mm);
            mist.transform.SetParent(ps.transform, false);
            mm.duration = 0.3f;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
            mm.startColor = new Color(0.4f, 0.02f, 0.02f, 0.5f);
            Burst(mist, 3, 5);
            Cone(mist, 30f, 0.02f);
            Grow(mist, 0.6f, 1.6f);
            FadeOut(mist, new Color(0.4f, 0.02f, 0.02f, 0.5f), new Color(0.3f, 0f, 0f, 0f));
            return ps;
        }

        private ParticleSystem CreateDust()
        {
            var ps = NewSystem("Dust", false, out var m);
            m.duration = 0.3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
            m.startColor = new Color(0.55f, 0.5f, 0.45f, 0.6f);
            m.gravityModifier = 0.1f;
            Burst(ps, 6, 10);
            Cone(ps, 40f, 0.05f);
            Grow(ps, 0.6f, 1.8f);
            FadeOut(ps, new Color(0.55f, 0.5f, 0.45f, 0.6f), new Color(0.5f, 0.5f, 0.5f, 0f));
            return ps;
        }

        private ParticleSystem CreateImpact()
        {
            var ps = CreateDust();
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            var sparks = CreateSparks();
            sparks.transform.SetParent(ps.transform, false);
            var e = sparks.emission;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, 2, 5) });
            return ps;
        }

        private ParticleSystem CreateSparks()
        {
            var ps = NewSystem("Sparks", true, out var m);
            m.duration = 0.2f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.04f);
            m.startColor = new Color(1f, 0.8f, 0.4f, 1f);
            m.gravityModifier = 1f;
            Burst(ps, 8, 14);
            Cone(ps, 45f, 0.01f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1f;
            return ps;
        }

        private ParticleSystem CreateExplosion()
        {
            var ps = NewSystem("Explosion", true, out var m);
            m.duration = 0.5f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
            m.startSize = new ParticleSystem.MinMaxCurve(1f, 2.2f);
            m.startColor = new Color(1f, 0.6f, 0.25f, 1f);
            Burst(ps, 25, 35);
            Sphere(ps, 0.5f);
            Grow(ps, 0.6f, 1.5f);
            FadeOut(ps, new Color(1f, 0.7f, 0.3f, 1f), new Color(0.6f, 0.1f, 0f, 0f));

            var smoke = NewSystem("Smoke", false, out var sm);
            smoke.transform.SetParent(ps.transform, false);
            sm.duration = 0.5f;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            sm.startColor = new Color(0.12f, 0.11f, 0.1f, 0.7f);
            sm.gravityModifier = -0.08f;
            Burst(smoke, 15, 22, 0.05f);
            Sphere(smoke, 1f);
            Grow(smoke, 0.5f, 2f);
            FadeOut(smoke, new Color(0.12f, 0.11f, 0.1f, 0.7f), new Color(0.2f, 0.2f, 0.2f, 0f));

            var debris = CreateSparks();
            debris.transform.SetParent(ps.transform, false);
            var dm = debris.main;
            dm.startSpeed = new ParticleSystem.MinMaxCurve(5f, 14f);
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1f);
            var de = debris.emission;
            de.SetBursts(new[] { new ParticleSystem.Burst(0f, 20, 30) });
            var shape = debris.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            return ps;
        }

        private ParticleSystem CreateFire()
        {
            var ps = NewSystem("Fire", true, out var m);
            m.duration = 6f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            m.startColor = new Color(1f, 0.55f, 0.2f, 0.9f);
            m.gravityModifier = -0.15f;
            var e = ps.emission;
            e.rateOverTime = 45f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            Grow(ps, 1f, 0.2f);
            FadeOut(ps, new Color(1f, 0.7f, 0.25f, 0.9f), new Color(0.8f, 0.15f, 0f, 0f));

            var smoke = NewSystem("FireSmoke", false, out var sm);
            smoke.transform.SetParent(ps.transform, false);
            sm.duration = 6f;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            sm.startColor = new Color(0.1f, 0.1f, 0.1f, 0.5f);
            var se = smoke.emission;
            se.rateOverTime = 10f;
            var ss = smoke.shape;
            ss.enabled = true;
            ss.shapeType = ParticleSystemShapeType.Circle;
            ss.radius = 2f;
            ss.rotation = new Vector3(-90f, 0f, 0f);
            Grow(smoke, 0.6f, 2f);
            FadeOut(smoke, new Color(0.1f, 0.1f, 0.1f, 0.5f), new Color(0.2f, 0.2f, 0.2f, 0f));
            return ps;
        }

        private ParticleSystem CreateGlass()
        {
            var ps = NewSystem("Glass", true, out var m);
            m.duration = 0.2f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            m.startColor = new Color(0.7f, 0.9f, 0.8f, 0.8f);
            m.gravityModifier = 1.5f;
            Burst(ps, 12, 18);
            Sphere(ps, 0.05f);
            return ps;
        }

        #endregion

        #region 데칼 / 빛

        private void BuildDecals()
        {
            decals = new Transform[maxDecals];
            decalAge = new float[maxDecals];
            decalSize = new float[maxDecals];
            for (int i = 0; i < maxDecals; i++)
            {
                var go = new GameObject("BloodDecal_" + i);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = WeaponModelFactory.PrimitiveMesh(PrimitiveType.Quad);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = bloodDecal;
                r.shadowCastingMode = ShadowCastingMode.Off;
                go.SetActive(false);
                decals[i] = go.transform;
                decalAge[i] = 99f;
            }
        }

        private void PlaceDecal(Vector3 position, float size = 1.1f)
        {
            if (decals == null || bloodDecal == null) return;
            if (!Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return;
            // 적 몸에 닿으면 바닥이 아니므로 생략
            if (hit.collider.GetComponentInParent<EnemyController>() != null) return;

            var t = decals[nextDecal];
            decalAge[nextDecal] = 0f;
            decalSize[nextDecal] = size * Random.Range(0.8f, 1.2f);
            nextDecal = (nextDecal + 1) % decals.Length;
            t.gameObject.SetActive(true);
            t.position = hit.point + hit.normal * 0.01f;
            t.rotation = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            t.localScale = Vector3.one * (decalSize[(nextDecal + decals.Length - 1) % decals.Length] * 0.3f);
        }

        private void BuildFlashLights(int count)
        {
            flashLights = new Light[count];
            flashTimers = new float[count];
            flashDurations = new float[count];
            flashIntensity = new float[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("FlashLight_" + i);
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.enabled = false;
                flashLights[i] = l;
            }
        }

        private void Flash(Vector3 pos, Color color, float intensity, float range, float duration)
        {
            var l = flashLights[nextFlash];
            flashTimers[nextFlash] = duration;
            flashDurations[nextFlash] = duration;
            flashIntensity[nextFlash] = intensity;
            nextFlash = (nextFlash + 1) % flashLights.Length;
            l.transform.position = pos;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.enabled = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < flashLights.Length; i++)
            {
                if (!flashLights[i].enabled) continue;
                flashTimers[i] -= dt;
                if (flashTimers[i] <= 0f) flashLights[i].enabled = false;
                else flashLights[i].intensity = flashIntensity[i] * (flashTimers[i] / flashDurations[i]);
            }

            // 핏자국은 처음 1.5초 동안 번져 나간다
            for (int i = 0; i < decals.Length; i++)
            {
                if (decalAge[i] >= 1.5f) continue;
                decalAge[i] += dt;
                float target = decalSize[i];
                float k = Mathf.SmoothStep(0.3f, 1f, decalAge[i] / 1.5f);
                decals[i].localScale = Vector3.one * target * k;
            }
        }

        #endregion
    }
}
