using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 화면 중앙 레이캐스트로 IInteractable 을 찾고 [E] 로 상호작용.
    /// 매 프레임이 아니라 refreshInterval 마다 검사해 비용을 줄인다.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext ctx;

        [Header("검사")]
        [SerializeField, Min(0.5f)] private float interactDistance = 2.6f;
        [SerializeField] private LayerMask interactMask = ~0;
        [SerializeField, Range(0.02f, 0.5f)] private float refreshInterval = 0.15f;

        private PlayerInputHandler input;
        private IInteractable current;
        private string lastPrompt;
        private float nextRefresh;

        private void Awake()
        {
            if (ctx == null) ctx = GetComponent<PlayerContext>();
            input = ctx.Input;
        }

        private void OnEnable() => input.InteractPressed += HandleInteract;
        private void OnDisable() => input.InteractPressed -= HandleInteract;

        private void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + refreshInterval;
            RefreshTarget();
        }

        private void RefreshTarget()
        {
            current = ctx.CanAct ? FindTarget() : null;
            string prompt = current != null ? current.GetPrompt(ctx) : null;

            if (prompt != lastPrompt)
            {
                lastPrompt = prompt;
                GameEvents.RaiseInteractPrompt(prompt);
            }
        }

        private IInteractable FindTarget()
        {
            var cam = ctx.Camera;
            if (cam == null) return null;

            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (Physics.Raycast(ray, out var hit, interactDistance, interactMask, QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<IInteractable>();
            return null;
        }

        private void HandleInteract()
        {
            if (!ctx.CanAct) return;

            var target = FindTarget(); // 누른 순간 기준으로 다시 확인
            target?.Interact(ctx);
            RefreshTarget();
        }

        private void OnDrawGizmosSelected()
        {
            var cam = ctx != null ? ctx.Camera : GetComponentInChildren<Camera>();
            if (cam == null) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawRay(cam.transform.position, cam.transform.forward * interactDistance);
        }
    }
}
