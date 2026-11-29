using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 들어오면 공포 판정 (시체 발견 등). 기본 1회.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class FearTrigger : MonoBehaviour, ISaveable
    {
        [SerializeField] private string reason = "시체 발견";
        [SerializeField] private bool triggerOnce = true;

        private bool triggered;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (triggerOnce && triggered) return;
            var ctx = other.GetComponentInParent<PlayerContext>();
            if (ctx == null) return;
            triggered = true;
            ctx.Conditions.TriggerFear(reason);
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
