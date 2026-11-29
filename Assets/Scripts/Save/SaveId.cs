using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 저장 대상 오브젝트의 고유 ID. Setup Window 가 씬 생성 시 자동으로 붙인다.
    /// 직접 배치한 오브젝트는 컴포넌트 우클릭 > "새 ID 발급".
    /// </summary>
    [DisallowMultipleComponent]
    public class SaveId : MonoBehaviour
    {
        [SerializeField] private string id;

        public string Id => id;

        public void SetId(string value) => id = value;

        [ContextMenu("새 ID 발급")]
        private void NewId() => id = System.Guid.NewGuid().ToString("N");

        /// <summary>컴포넌트 기준 저장 키 (같은 오브젝트에 저장 컴포넌트가 여러 개여도 구분)</summary>
        public static string KeyFor(Component c)
        {
            var sid = c.GetComponent<SaveId>();
            if (sid == null || string.IsNullOrEmpty(sid.id)) return null;
            return sid.id + ":" + c.GetType().Name;
        }
    }

    /// <summary>
    /// 씬 오브젝트 저장 인터페이스. 상태를 JSON 문자열로 주고받는다.
    /// SaveKey 가 null 이면 저장하지 않는다 (런타임 생성 오브젝트).
    /// </summary>
    public interface ISaveable
    {
        string SaveKey { get; }
        string CaptureState();
        void RestoreState(string json);
    }
}
