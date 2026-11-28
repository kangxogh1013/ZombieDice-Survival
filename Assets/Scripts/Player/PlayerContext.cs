using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 플레이어 컴포넌트 참조 모음. 싱글톤 대신 이 컴포넌트를 넘겨 받아 사용한다.
    /// 프로퍼티는 지연 초기화라 컴포넌트 Awake 순서에 영향받지 않는다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerContext : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private GameSession session;

        private PlayerInputHandler input;
        private PlayerMotor motor;
        private PlayerStats stats;
        private PlayerConditions conditions;
        private Inventory inventory;
        private PlayerCombat combat;
        private PlayerProgression progression;
        private PlayerViewEffects viewEffects;
        private Journal journal;

        private int uiBlockCount; // 인벤토리, 지도, 선택지 패널이 열려 있는 수

        public Camera Camera => playerCamera != null ? playerCamera : (playerCamera = GetComponentInChildren<Camera>());
        public GameSession Session => session;
        public PlayerInputHandler Input => input != null ? input : (input = GetComponent<PlayerInputHandler>());
        public PlayerMotor Motor => motor != null ? motor : (motor = GetComponent<PlayerMotor>());
        public PlayerStats Stats => stats != null ? stats : (stats = GetComponent<PlayerStats>());
        public PlayerConditions Conditions => conditions != null ? conditions : (conditions = GetComponent<PlayerConditions>());
        public Inventory Inventory => inventory != null ? inventory : (inventory = GetComponent<Inventory>());
        public PlayerCombat Combat => combat != null ? combat : (combat = GetComponent<PlayerCombat>());
        public PlayerProgression Progression => progression != null ? progression : (progression = GetComponent<PlayerProgression>());
        public PlayerViewEffects ViewEffects => viewEffects != null ? viewEffects : (viewEffects = GetComponent<PlayerViewEffects>());
        public Journal Journal => journal != null ? journal : (journal = GetComponent<Journal>());
        public GameClock Clock => session != null ? session.Clock : null;

        // UI 가 열려 있으면 시점/공격/상호작용 입력을 막는다
        public bool IsUIBlocking => uiBlockCount > 0;
        public bool CanAct => !IsUIBlocking && Time.timeScale > 0f && !Stats.IsDead;

        public void PushUIBlock() => uiBlockCount++;
        public void PopUIBlock() => uiBlockCount = Mathf.Max(0, uiBlockCount - 1);
    }
}
