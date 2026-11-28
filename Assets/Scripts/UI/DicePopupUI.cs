using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 주사위 판정 팝업. 숫자가 굴러가다 멈추고 보정 내역과 성공/실패 표시.
    /// 1 = 자동 실패, 6 = 자동 성공은 따로 강조. 큐에 쌓아 순서대로 보여준다 (unscaled).
    /// </summary>
    public class DicePopupUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private TMP_Text faceText;
        [SerializeField] private TMP_Text resultText;
        [SerializeField, Range(0.1f, 2f)] private float rollAnimTime = 0.6f;
        [SerializeField, Range(0.3f, 5f)] private float showTime = 1.8f;
        [SerializeField] private Color successColor = new Color(0.4f, 1f, 0.45f);
        [SerializeField] private Color failColor = new Color(1f, 0.35f, 0.3f);
        [SerializeField] private Color valueColor = new Color(1f, 0.9f, 0.5f);

        private readonly Queue<DiceResult> queue = new Queue<DiceResult>();
        private Coroutine routine;

        private void Awake()
        {
            if (panel != null) panel.alpha = 0f;
        }

        private void OnEnable() => GameEvents.DiceRolled += Enqueue;

        private void OnDisable()
        {
            GameEvents.DiceRolled -= Enqueue;
            routine = null;
        }

        private void Enqueue(DiceResult r)
        {
            queue.Enqueue(r);
            if (routine == null && isActiveAndEnabled) routine = StartCoroutine(ShowRoutine());
        }

        private IEnumerator ShowRoutine()
        {
            while (queue.Count > 0)
            {
                var r = queue.Dequeue();
                panel.alpha = 1f;

                // 굴러가는 연출
                resultText.text = r.reason;
                resultText.color = Color.white;
                float end = Time.unscaledTime + rollAnimTime;
                while (Time.unscaledTime < end)
                {
                    faceText.text = Random.Range(1, 7).ToString();
                    yield return WaitUnscaled(0.05f);
                }

                faceText.text = r.roll.ToString();
                resultText.text = Describe(r);
                resultText.color = r.isValueRoll ? valueColor : r.success ? successColor : failColor;

                yield return WaitUnscaled(queue.Count > 0 ? showTime * 0.6f : showTime);
            }

            panel.alpha = 0f;
            routine = null;
        }

        private static string Describe(DiceResult r)
        {
            if (r.isValueRoll) return $"{r.reason}\n결과 {r.roll}";

            string mod = r.modifier == 0 ? "" : (r.modifier > 0 ? $" +{r.modifier}" : $" {r.modifier}");
            string head = $"{r.reason}\n{r.roll}{mod} = {r.total}  (필요 {r.threshold} 이상)";

            string verdict;
            if (r.natural && r.roll == 6) verdict = "6 - 무조건 성공";
            else if (r.natural && r.roll == 1) verdict = "1 - 무조건 실패";
            else verdict = r.success ? "성공" : "실패";

            string mods = string.IsNullOrEmpty(r.modifierText) ? "" : $"\n<size=75%>{r.modifierText}</size>";
            return $"{head}  {verdict}{mods}";
        }

        private static IEnumerator WaitUnscaled(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end) yield return null;
        }
    }
}
