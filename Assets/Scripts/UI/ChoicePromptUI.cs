using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ZombieDice
{
    /// <summary>
    /// 선택지 패널 (조우, 절단, 상점, 제작, 스탯 분배, 시작 선택).
    /// 숫자키 1~8 선택, 선택지가 8개를 넘으면 9 = 다음 페이지. 0/Esc 로 닫기 (allowCancel 일 때).
    /// pauseGame 요청이면 열려 있는 동안 timeScale = 0.
    /// </summary>
    public class ChoicePromptUI : MonoBehaviour
    {
        private const int PageSize = 8;

        [SerializeField] private PlayerContext player;
        [SerializeField] private GameSession session;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text optionsText;

        private readonly Queue<ChoiceRequest> pending = new Queue<ChoiceRequest>();
        private readonly StringBuilder sb = new StringBuilder(256);
        private ChoiceRequest current;
        private int page;
        private bool pausedByMe;

        public bool IsOpen => current != null;

        private bool Paged => current.options.Count > 9;
        private int PageCount => Mathf.Max(1, Mathf.CeilToInt(current.options.Count / (float)PageSize));

        private void Awake()
        {
            if (panel != null) panel.SetActive(false);
        }

        private void OnEnable() => GameEvents.ChoiceRequested += HandleRequest;
        private void OnDisable() => GameEvents.ChoiceRequested -= HandleRequest;

        private void HandleRequest(ChoiceRequest req)
        {
            if (req == null || (req.options.Count == 0 && !req.allowCancel)) return;
            if (current != null) pending.Enqueue(req);
            else Show(req);
        }

        private void Show(ChoiceRequest req)
        {
            current = req;
            page = 0;
            panel.SetActive(true);
            titleText.text = req.title;
            bodyText.text = req.body;
            DrawOptions();

            if (req.pauseGame && Time.timeScale > 0f)
            {
                Time.timeScale = 0f;
                pausedByMe = true;
            }
            if (player != null) player.PushUIBlock();
        }

        private void DrawOptions()
        {
            sb.Clear();
            int start = Paged ? page * PageSize : 0;
            int count = Paged ? Mathf.Min(PageSize, current.options.Count - start) : current.options.Count;

            for (int i = 0; i < count; i++)
                sb.Append(i + 1).Append(". ").Append(current.options[start + i].label).Append('\n');
            if (Paged) sb.Append("9. 다음 목록 (").Append(page + 1).Append('/').Append(PageCount).Append(")\n");
            if (current.allowCancel) sb.Append("0. 닫기");
            optionsText.SetText(sb);
        }

        private void Update()
        {
            if (current == null) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            int start = Paged ? page * PageSize : 0;
            int count = Paged ? Mathf.Min(PageSize, current.options.Count - start) : current.options.Count;

            for (int i = 0; i < count && i < 9; i++)
            {
                if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame)
                {
                    Select(start + i);
                    return;
                }
            }

            if (Paged && (kb.digit9Key.wasPressedThisFrame || kb.numpad9Key.wasPressedThisFrame))
            {
                page = (page + 1) % PageCount;
                DrawOptions();
                return;
            }

            if (current.allowCancel && (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
            {
                var cancel = current.onCancel;
                Close();
                cancel?.Invoke();
                ShowNext();
            }
        }

        private void Select(int index)
        {
            var option = current.options[index];
            Close();                    // 먼저 닫아야 콜백에서 새 선택지를 열 수 있다 (상점 재오픈 등)
            option.onSelected?.Invoke();
            ShowNext();
        }

        private void ShowNext()
        {
            if (current == null && pending.Count > 0) Show(pending.Dequeue());
        }

        private void Close()
        {
            current = null;
            panel.SetActive(false);

            if (pausedByMe)
            {
                pausedByMe = false;
                if (session == null || !session.IsOver) Time.timeScale = 1f;
            }
            if (player != null) player.PopUIBlock();
        }
    }
}
