using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 수첩 [J]. 끝까지 본 뉴스, 라디오/무전기/신문 힌트, 연구 수첩 내용이 자동 기록된다.
    /// </summary>
    public class Journal : MonoBehaviour
    {
        private readonly List<string> notes = new List<string>();
        private readonly HashSet<string> noteSet = new HashSet<string>();

        public IReadOnlyList<string> Notes => notes;
        public event Action Changed;

        /// <summary>같은 내용은 한 번만 기록. 새로 기록했으면 true</summary>
        public bool AddNote(string text, bool announce = true)
        {
            if (string.IsNullOrEmpty(text) || !noteSet.Add(text)) return false;

            notes.Add(text);
            Changed?.Invoke();
            if (announce) GameEvents.Message("수첩에 기록했다 [J]");
            return true;
        }

        public void Restore(List<string> saved)
        {
            notes.Clear();
            noteSet.Clear();
            if (saved != null)
                foreach (var n in saved)
                    if (!string.IsNullOrEmpty(n) && noteSet.Add(n)) notes.Add(n);
            Changed?.Invoke();
        }
    }
}
