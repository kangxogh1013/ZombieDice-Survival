using System.Text;
using TMPro;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// [J] 수첩. 기록된 뉴스/단서를 보여준다. 위/아래 화살표 또는 휠로 넘기기.
    /// </summary>
    public class JournalUI : MonoBehaviour
    {
        [SerializeField] private PlayerContext player;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField, Range(3, 20)] private int notesPerPage = 8;

        private readonly StringBuilder sb = new StringBuilder(1024);
        private PlayerInputHandler input;
        private Journal journal;
        private int firstIndex;
        private bool open;

        private void Awake()
        {
            input = player.Input;
            journal = player.Journal;
            if (panel != null) panel.SetActive(false);
        }

        private void OnEnable()
        {
            input.JournalToggled += Toggle;
            input.NavigatePressed += Navigate;
            if (journal != null) journal.Changed += Redraw;
        }

        private void OnDisable()
        {
            input.JournalToggled -= Toggle;
            input.NavigatePressed -= Navigate;
            if (journal != null) journal.Changed -= Redraw;
        }

        private void Toggle()
        {
            if (Time.timeScale <= 0f && !open) return;

            open = !open;
            panel.SetActive(open);
            if (open)
            {
                player.PushUIBlock();
                // 최신 기록이 보이도록 마지막 페이지부터
                firstIndex = Mathf.Max(0, journal.Notes.Count - notesPerPage);
                Redraw();
            }
            else player.PopUIBlock();
        }

        private void Navigate(int delta)
        {
            if (!open) return;
            int max = Mathf.Max(0, journal.Notes.Count - notesPerPage);
            firstIndex = Mathf.Clamp(firstIndex + delta, 0, max);
            Redraw();
        }

        private void Redraw()
        {
            if (!open || bodyText == null) return;

            var notes = journal.Notes;
            sb.Clear();
            sb.Append("<b>수첩</b>   (").Append(notes.Count).Append("개 기록)\n\n");
            if (notes.Count == 0) sb.Append("아직 기록이 없다. 뉴스를 끝까지 보거나 라디오, 무전기, 신문을 찾아보자.\n");

            int end = Mathf.Min(notes.Count, firstIndex + notesPerPage);
            for (int i = firstIndex; i < end; i++) sb.Append("- ").Append(notes[i]).Append("\n\n");

            sb.Append("<size=75%>[위/아래, 휠] 넘기기   [J] 닫기</size>");
            bodyText.SetText(sb);
        }
    }
}
