using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 밤에만 켜지는 가로등 / 실내등. 일부는 고장나서 깜빡인다 (LightFlicker).
    /// </summary>
    public class StreetLight : MonoBehaviour
    {
        [SerializeField] private Light lamp;
        [SerializeField] private Renderer bulb;
        [Tooltip("낮에도 켜 둠 (실내등)")]
        [SerializeField] private bool alwaysOn;
        [SerializeField] private Color bulbOnColor = new Color(1f, 0.85f, 0.55f);
        [SerializeField] private Color bulbOffColor = new Color(0.2f, 0.2f, 0.2f);

        private void OnEnable()
        {
            GameEvents.NightChanged += Apply;
            Apply(WorldState.IsNight);
        }

        private void OnDisable() => GameEvents.NightChanged -= Apply;

        private void Apply(bool night)
        {
            bool on = alwaysOn || night;
            if (lamp != null) lamp.enabled = on;
            if (bulb != null) ColorUtil.SetColor(bulb, on ? bulbOnColor : bulbOffColor);
        }
    }
}
