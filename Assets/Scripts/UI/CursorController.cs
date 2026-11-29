using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 마우스 커서 잠금 관리. UI(인벤토리, 지도, 선택지, 메뉴)가 열려 있거나 게임이 끝나면 커서를 보이고,
    /// 아니면 화면 중앙에 잠근다. 다른 스크립트는 PlayerContext.PushUIBlock / PopUIBlock 만 호출하면 된다.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class CursorController : MonoBehaviour
    {
        [SerializeField] private PlayerContext player;
        [SerializeField] private GameSession session;

        private void LateUpdate()
        {
            bool free = (player != null && (player.IsUIBlocking || player.Stats.IsDead)) || (session != null && session.IsOver);
            var mode = free ? CursorLockMode.None : CursorLockMode.Locked;
            if (Cursor.lockState != mode) Cursor.lockState = mode;
            if (Cursor.visible != free) Cursor.visible = free;
        }
    }
}
