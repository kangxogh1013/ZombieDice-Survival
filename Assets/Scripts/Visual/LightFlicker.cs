using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 불빛 깜빡임 (불길, 고장난 가로등, TV 화면). lifetime 이 있으면 끝날 때 서서히 꺼진다.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float amount = 0.35f;
        [SerializeField, Range(0.1f, 30f)] private float speed = 8f;
        [Tooltip("가끔 완전히 꺼지는 고장 효과")]
        [SerializeField] private bool broken;
        [Tooltip("0 이하 = 계속 유지")]
        [SerializeField] private float lifetime;

        private Light lightSource;
        private float baseIntensity;
        private float seed;
        private float age;
        private float offUntil;

        public void Configure(float flickerAmount, float flickerSpeed, float life, bool isBroken = false)
        {
            amount = flickerAmount;
            speed = flickerSpeed;
            lifetime = life;
            broken = isBroken;
        }

        private void Awake()
        {
            lightSource = GetComponent<Light>();
            baseIntensity = lightSource.intensity;
            seed = Random.value * 100f;
        }

        private void Update()
        {
            age += Time.deltaTime;
            float n = Mathf.PerlinNoise(seed, Time.time * speed);
            float k = 1f - amount + amount * 2f * n;

            if (broken)
            {
                if (Time.time < offUntil) k = 0.05f;
                else if (Random.value < Time.deltaTime * 0.6f) offUntil = Time.time + Random.Range(0.05f, 0.6f);
            }
            if (lifetime > 0f)
            {
                k *= Mathf.Clamp01((lifetime - age) / 1f);
                if (age >= lifetime) enabled = false;
            }
            lightSource.intensity = baseIntensity * k;
        }
    }
}
