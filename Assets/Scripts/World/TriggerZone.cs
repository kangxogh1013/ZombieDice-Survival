using UnityEngine;
using UnityEngine.Events;

namespace ZombieDice
{
    /// <summary>
    /// 플레이어가 들어오면 메시지 / 목표 갱신 / UnityEvent 실행.
    /// 예: 연구소 입구 -> VaccineQuest.RevealSearchSpots, 경찰서 입구 -> 안내 메시지
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TriggerZone : MonoBehaviour, ISaveable
    {
        [SerializeField] private bool triggerOnce = true;
        [SerializeField, TextArea] private string enterMessage;
        [SerializeField, TextArea] private string objective;
        [SerializeField] private UnityEvent onPlayerEnter = new UnityEvent();

        private bool triggered;

        public UnityEvent OnPlayerEnter => onPlayerEnter;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (triggerOnce && triggered) return;
            if (other.GetComponentInParent<PlayerContext>() == null) return;
            triggered = true;

            if (!string.IsNullOrEmpty(enterMessage)) GameEvents.Message(enterMessage);
            if (!string.IsNullOrEmpty(objective)) GameEvents.RaiseObjective(objective);
            onPlayerEnter.Invoke();
        }

        private void OnDrawGizmos()
        {
            if (!TryGetComponent<BoxCollider>(out var box)) return;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.2f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
        }

        #region 저장

        [System.Serializable]
        private class State { public bool value; }

        public string SaveKey => SaveId.KeyFor(this);
        public string CaptureState() => JsonUtility.ToJson(new State { value = triggered });

        public void RestoreState(string json)
        {
            triggered = JsonUtility.FromJson<State>(json).value;
        }

        #endregion
    }
}
