using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 라디오 / 무전기 / 신문. [E] 로 확인하면 자막이 나오고 수첩에 기록된다.
    /// - vaccineHintId: 백신 연구소 단서 (2개 이상 모으면 추정 구역 표시)
    /// - revealMarkers: 지도에 공개할 마커 (예: 무전기 -> 대피소 위치)
    /// </summary>
    public class HintSource : MonoBehaviour, IInteractable, ISaveable
    {
        [SerializeField] private string sourceName = "라디오";
        [SerializeField] private string actionVerb = "듣기";
        [SerializeField, TextArea(2, 6)] private string content;
        [SerializeField, TextArea] private string journalNote;
        [SerializeField, Min(1f)] private float subtitleDuration = 7f;

        [Header("단서")]
        [SerializeField] private VaccineQuest quest;
        [SerializeField] private string vaccineHintId;
        [SerializeField] private List<MapMarker> revealMarkers = new List<MapMarker>();
        [SerializeField] private string revealMessage;

        private bool used;
        private Coroutine subtitleRoutine;

        public string GetPrompt(PlayerContext ctx) =>
            used ? $"[E] {sourceName} 다시 {actionVerb}" : $"[E] {sourceName} {actionVerb}";

        public void Interact(PlayerContext ctx)
        {
            if (subtitleRoutine != null) StopCoroutine(subtitleRoutine);
            subtitleRoutine = StartCoroutine(SubtitleRoutine());

            if (used) return;
            used = true;

            if (ctx.Journal != null) ctx.Journal.AddNote($"[{sourceName}] {(string.IsNullOrEmpty(journalNote) ? content : journalNote)}");
            if (quest != null) quest.AddHint(vaccineHintId);

            bool revealed = false;
            foreach (var m in revealMarkers)
            {
                if (m == null || m.Visible) continue;
                m.SetVisible(true);
                revealed = true;
            }
            if (revealed && !string.IsNullOrEmpty(revealMessage)) GameEvents.Message(revealMessage);
        }

        private IEnumerator SubtitleRoutine()
        {
            if (sourceName.Contains("라디오") || sourceName.Contains("무전기")) Fx.Play(SoundId.RadioStatic, transform.position, 0.8f);
            else Fx.Play(SoundId.Pickup, transform.position, 0.6f);
            GameEvents.RaiseSubtitle($"[{sourceName}] {content}");
            yield return new WaitForSeconds(subtitleDuration);
            GameEvents.RaiseSubtitle(null);
            subtitleRoutine = null;
        }

        #region 저장

        [System.Serializable]
        private class State { public bool used; }

        public string SaveKey => SaveId.KeyFor(this);
        public string CaptureState() => JsonUtility.ToJson(new State { used = used });
        public void RestoreState(string json) => used = JsonUtility.FromJson<State>(json).used;

        #endregion
    }
}
