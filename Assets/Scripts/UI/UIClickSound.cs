using UnityEngine;
using UnityEngine.EventSystems;

namespace ZombieDice
{
    /// <summary>버튼 클릭 / 마우스 올림 효과음 (Setup Window 가 모든 버튼에 붙인다)</summary>
    public class UIClickSound : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler
    {
        [SerializeField, Range(0f, 1f)] private float hoverVolume = 0.25f;

        public void OnPointerClick(PointerEventData eventData) => Fx.Play2D(SoundId.UIClick, 0.8f);
        public void OnPointerEnter(PointerEventData eventData) => Fx.Play2D(SoundId.UIClick, hoverVolume);
    }
}
