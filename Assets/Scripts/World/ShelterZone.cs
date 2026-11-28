using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 대피소 정문 앞 구역. 개방 시간(게임 내 06시, 18시부터 3시간)에 들어오면 탈출 성공.
    /// 닫혀 있으면 다음 개방 시각을 알려 준다. 구역 안에서 기다리다 문이 열리면 바로 탈출.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ShelterZone : MonoBehaviour
    {
        [SerializeField] private GameClock clock;
        [SerializeField, Min(1f)] private float closedMessageCooldown = 6f;

        private float lastMessageTime = -100f;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other) => TryEnter(other, true);
        private void OnTriggerStay(Collider other) => TryEnter(other, false);

        private void TryEnter(Collider other, bool entering)
        {
            if (other.GetComponentInParent<PlayerContext>() == null) return;

            if (clock == null || clock.IsShelterOpen)
            {
                GameEvents.Message("대피소 문이 열렸다! 안으로 들어간다");
                GameEvents.RequestGameEnd(GameEndReason.Escaped);
                return;
            }

            if (!entering && Time.time - lastMessageTime < closedMessageCooldown) return;
            lastMessageTime = Time.time;
            GameEvents.Message($"대피소 문이 굳게 닫혀 있다. 다음 개방: {clock.NextShelterOpenText()}");
        }

        private void OnDrawGizmos()
        {
            if (!TryGetComponent<BoxCollider>(out var box)) return;
            Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.3f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
