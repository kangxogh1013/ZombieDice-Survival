using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    // 게임 종료 사유
    public enum GameEndReason { Escaped, Died, Infected }

    // 결과창에 표시할 통계와 등급
    public struct GameResult
    {
        public GameEndReason reason;
        public float clearTime;        // 실제 경과 시간(초)
        public string gameTimeText;    // 게임 내 시각 (예: 2일차 06:12)
        public int zombieKills;
        public int humanKills;
        public int itemsLooted;
        public int level;

        // 등급 (탈출 시에만)
        public bool hasVaccine;
        public int carriedValue;
        public int windowIndex;        // 몇 번째 대피소 개방 시간에 탈출했는지 (0 = 첫 개방)
        public float timeScore;        // 각 0~100
        public float itemScore;
        public float vaccineScore;
        public float killScore;
        public float totalScore;       // 가중 합계 0~100
        public string grade;           // S, A, B, C, D (사망 시 "-")
    }

    // 선택지 하나 (번호 키로 선택)
    public class ChoiceOption
    {
        public string label;
        public Action onSelected;

        public ChoiceOption(string label, Action onSelected)
        {
            this.label = label;
            this.onSelected = onSelected;
        }
    }

    // 선택지 패널 요청 (조우, 절단, 상점, 제작, 스탯 분배 등)
    public class ChoiceRequest
    {
        public string title;
        public string body;
        public readonly List<ChoiceOption> options = new List<ChoiceOption>();
        public bool pauseGame = true;   // 선택하는 동안 시간 정지
        public bool allowCancel;        // 0 / Esc 로 닫기 허용
        public Action onCancel;
    }

    /// <summary>
    /// 시스템 간 느슨한 결합용 이벤트 허브.
    /// 발행자는 Raise 메서드만, 구독자는 OnEnable/OnDisable 에서 +=, -= 만 사용한다.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<DiceResult> DiceRolled;
        public static event Action<string> MessagePosted;
        public static event Action<Vector3, float> NoiseEmitted;
        public static event Action<EnemyData, bool> EnemyKilled;   // (데이터, 플레이어가 처치했는지)
        public static event Action<ItemData, int> ItemLooted;
        public static event Action<int> ThreatLevelChanged;
        public static event Action<bool> NightChanged;             // true = 밤 시작
        public static event Action<ChoiceRequest> ChoiceRequested;
        public static event Action<GameEndReason> GameEndRequested;
        public static event Action<GameResult> GameEnded;
        public static event Action<string> InteractPromptChanged;
        public static event Action<string> SubtitleChanged;
        public static event Action<string> ObjectiveChanged;

        // Enter Play Mode Options(도메인 리로드 끔) 사용 시 이전 구독이 남지 않도록 초기화
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            DiceRolled = null;
            MessagePosted = null;
            NoiseEmitted = null;
            EnemyKilled = null;
            ItemLooted = null;
            ThreatLevelChanged = null;
            NightChanged = null;
            ChoiceRequested = null;
            GameEndRequested = null;
            GameEnded = null;
            InteractPromptChanged = null;
            SubtitleChanged = null;
            ObjectiveChanged = null;
        }

        public static void RaiseDiceRolled(DiceResult r) => DiceRolled?.Invoke(r);
        public static void RaiseNoise(Vector3 pos, float radius) => NoiseEmitted?.Invoke(pos, radius);
        public static void RaiseEnemyKilled(EnemyData data, bool byPlayer) => EnemyKilled?.Invoke(data, byPlayer);
        public static void RaiseItemLooted(ItemData item, int count) => ItemLooted?.Invoke(item, count);
        public static void RaiseThreatLevelChanged(int level) => ThreatLevelChanged?.Invoke(level);
        public static void RaiseNightChanged(bool isNight) => NightChanged?.Invoke(isNight);
        public static void RequestChoice(ChoiceRequest request) => ChoiceRequested?.Invoke(request);
        public static void RequestGameEnd(GameEndReason reason) => GameEndRequested?.Invoke(reason);
        public static void RaiseGameEnded(GameResult result) => GameEnded?.Invoke(result);
        public static void RaiseInteractPrompt(string prompt) => InteractPromptChanged?.Invoke(prompt);
        public static void RaiseSubtitle(string text) => SubtitleChanged?.Invoke(text);
        public static void RaiseObjective(string text) => ObjectiveChanged?.Invoke(text);

        public static void Message(string text) => MessagePosted?.Invoke(text);
    }
}
